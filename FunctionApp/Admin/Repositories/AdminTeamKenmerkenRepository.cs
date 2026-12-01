using Microsoft.Data.SqlClient;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Admin;

/// <summary>
/// Teamkenmerken van het teamrooster (#2032): de KNVB-categorie (<c>dbo.Teams.Categorie</c>) en de vlag "snipperdag
/// gebruikt" per team en seizoen (<c>dbo.TeamSnipperdag</c>). Alle query's zijn gescoped op ClubCode.
/// </summary>
internal static partial class AdminTeamKenmerkenRepository
{
    /// <summary>Alle actieve teams met hun kenmerken; <paramref name="seizoen"/> null = geen snipperdagvlag bekend (alles false).</summary>
    internal static async Task<List<TeamKenmerkDto>> GetKenmerkenAsync(
        string clubCode, string cs, string? seizoen, int? teamId = null)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        return await GetKenmerkenAsync(conn, null, clubCode, seizoen, teamId);
    }

    internal static async Task<List<TeamKenmerkDto>> GetKenmerkenAsync(SqlConnection conn,
        SqlTransaction? tx, string clubCode, string? seizoen, int? teamId = null)
    {
        using var cmd = new SqlCommand("""
            SELECT t.TeamId, t.Teamnaam, t.LeeftijdsCategorie, COALESCE(v.HandmatigeCategorie, t.Categorie),
                   ISNULL(s.Gebruikt, 0), k.Regio, v.CategorieKeuze, v.RegioKeuze, a.KnvbStandaardRegio,
                   (SELECT f.DeelnameSleutel, f.Versie, f.PouleCode, f.Competitie, f.Klasse, f.Poule, f.Fase, f.Reeks,
                           f.Categorie, f.CategorieBron, f.OrganiserendDistrict, f.KalenderRegio, f.RegioBron, f.Definitief,
                           f.EersteDuel, f.LaatsteDuel, f.Wedstrijdcode,
                           TODATETIMEOFFSET(f.GeldigVanafUtc, '+00:00') AS GeldigVanafUtc,
                           TODATETIMEOFFSET(f.GeldigTotUtc, '+00:00') AS GeldigTotUtc,
                           CAST(CASE WHEN f.GeldigTotUtc IS NULL THEN 0 ELSE 1 END AS bit) AS Vervangen
                      FROM dbo.TeamFaseIndeling f
                     WHERE f.ClubCode=t.ClubCode AND f.TeamId=t.TeamId AND f.Seizoen=@seizoen
                     ORDER BY f.Fase DESC, f.DeelnameSleutel, f.Versie DESC FOR JSON PATH),
                   CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.TeamFaseIndeling WHERE ClubCode=@clubCode) THEN 1 ELSE 0 END AS bit)
              FROM dbo.Teams t
              LEFT JOIN dbo.TeamFaseKeuze v ON v.ClubCode=t.ClubCode AND v.TeamId=t.TeamId AND v.Seizoen=@seizoen
              LEFT JOIN dbo.TeamKalenderRegio k ON k.ClubCode=t.ClubCode AND k.TeamId=t.TeamId AND k.Seizoen=@seizoen
              LEFT JOIN dbo.TeamSnipperdag s ON s.ClubCode=t.ClubCode AND s.TeamId=t.TeamId AND s.Seizoen=@seizoen
              LEFT JOIN dbo.AppSettings a ON a.ClubCode=t.ClubCode
             WHERE t.ClubCode=@clubCode AND (@teamId IS NULL AND t.IsActief=1 OR t.TeamId=@teamId)
             ORDER BY t.Teamnaam
            """, conn, tx);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = (object?)seizoen ?? DBNull.Value;
        cmd.Parameters.Add("@teamId", System.Data.SqlDbType.Int).Value = (object?)teamId ?? DBNull.Value;
        using var reader = await cmd.ExecuteReaderAsync();
        var lijst = new List<TeamKenmerkDto>();
        string? Tekst(int i) => reader.IsDBNull(i) ? null : reader.GetString(i);
        while (await reader.ReadAsync())
        {
            var team = new TeamKenmerkDto
            {
                TeamId = reader.GetInt32(0), Teamnaam = reader.GetString(1), LeeftijdsCategorie = Tekst(2),
                Categorie = Tekst(3)?.Trim(), SnipperdagGebruikt = reader.GetBoolean(4), KalenderRegio = Tekst(5),
                CategorieKeuze = Tekst(6), RegioKeuze = Tekst(7), Historie = TeamFaseKenmerken.LeesHistorie(Tekst(9))
            };
            TeamFaseKenmerkbeleid.BepaalActueel(team, Tekst(8), reader.GetBoolean(10));
            lijst.Add(team);
        }
        return lijst;
    }

    /// <summary>Zet de categorie ("A", "B" of null); false = het team bestaat niet bij deze club.</summary>
    internal static async Task<bool> ZetCategorieAsync(string clubCode, string cs, int teamId, string? categorie)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(@"
            UPDATE [dbo].[Teams] SET [Categorie] = @categorie, [mta_modified] = GETUTCDATE()
            WHERE [TeamId] = @teamId AND [ClubCode] = @clubCode", conn);
        cmd.Parameters.AddWithValue("@categorie", (object?)categorie ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    internal static Task<bool> ZetRegioAsync(string clubCode, string cs, int teamId, string seizoen, string? regio)
        => ZetFaseKeuzeAsync(clubCode, cs, teamId, seizoen, new TeamFaseKeuzeAanvraag
        {
            RegioKeuze = regio is null ? "clubstandaard" : "handmatig",
            KalenderRegio = regio
        });

    /// <summary>Legt de snipperdagvlag vast (upsert); false = het team bestaat niet bij deze club. Slaat geen gebruikersnaam op.</summary>
    internal static async Task<bool> ZetSnipperdagAsync(string clubCode, string cs, int teamId, string seizoen, bool gebruikt)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(@"
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            IF NOT EXISTS (SELECT 1 FROM [dbo].[Teams] WHERE [TeamId] = @teamId AND [ClubCode] = @clubCode)
            BEGIN
                ROLLBACK TRANSACTION;
                SELECT 0;
                RETURN;
            END
            UPDATE [dbo].[TeamSnipperdag] WITH (UPDLOCK, HOLDLOCK)
               SET [Gebruikt] = @gebruikt, [GewijzigdOp] = SYSUTCDATETIME()
             WHERE [ClubCode] = @clubCode AND [TeamId] = @teamId AND [Seizoen] = @seizoen;
            IF @@ROWCOUNT = 0
                INSERT INTO [dbo].[TeamSnipperdag] ([ClubCode], [TeamId], [Seizoen], [Gebruikt], [GewijzigdOp])
                VALUES (@clubCode, @teamId, @seizoen, @gebruikt, SYSUTCDATETIME());
            COMMIT TRANSACTION;
            SELECT 1;", conn);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = seizoen;
        cmd.Parameters.AddWithValue("@gebruikt", gebruikt);
        return await cmd.ExecuteScalarAsync() is 1;
    }
}
