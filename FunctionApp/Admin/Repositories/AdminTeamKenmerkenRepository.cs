using Microsoft.Data.SqlClient;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Admin;

/// <summary>
/// Teamkenmerken van het teamrooster (#2032): de KNVB-categorie (<c>dbo.Teams.Categorie</c>) en de vlag "snipperdag
/// gebruikt" per team en seizoen (<c>dbo.TeamSnipperdag</c>). Alle query's zijn gescoped op ClubCode.
/// </summary>
internal static class AdminTeamKenmerkenRepository
{
    /// <summary>Alle actieve teams met hun kenmerken; <paramref name="seizoen"/> null = geen snipperdagvlag bekend (alles false).</summary>
    internal static async Task<List<TeamKenmerkDto>> GetKenmerkenAsync(string clubCode, string cs, string? seizoen)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(@"
            SELECT t.[TeamId], t.[Teamnaam], t.[LeeftijdsCategorie], t.[Categorie], ISNULL(s.[Gebruikt], 0), k.[Regio]
            FROM [dbo].[Teams] t
            LEFT JOIN dbo.TeamKalenderRegio k ON k.ClubCode=t.ClubCode AND k.TeamId=t.TeamId AND k.Seizoen=@seizoen
            LEFT JOIN [dbo].[TeamSnipperdag] s
                   ON s.[ClubCode] = t.[ClubCode] AND s.[TeamId] = t.[TeamId] AND s.[Seizoen] = @seizoen
            WHERE t.[ClubCode] = @clubCode AND t.[IsActief] = 1
            ORDER BY t.[Teamnaam]", conn);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = (object?)seizoen ?? DBNull.Value;
        using var reader = await cmd.ExecuteReaderAsync();
        var lijst = new List<TeamKenmerkDto>();
        while (await reader.ReadAsync())
            lijst.Add(new TeamKenmerkDto
            {
                TeamId = reader.GetInt32(0),
                Teamnaam = reader.GetString(1),
                LeeftijdsCategorie = reader.IsDBNull(2) ? null : reader.GetString(2),
                Categorie = reader.IsDBNull(3) ? null : reader.GetString(3),
                KalenderRegio = reader.IsDBNull(5) ? null : reader.GetString(5),
                SnipperdagGebruikt = reader.GetBoolean(4),
            });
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

    internal static async Task<bool> ZetRegioAsync(string clubCode, string cs, int teamId, string seizoen, string? regio)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var cmd = new SqlCommand(@"
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            IF NOT EXISTS (SELECT 1 FROM dbo.Teams WITH (UPDLOCK, HOLDLOCK) WHERE TeamId=@teamId AND ClubCode=@clubCode)
            BEGIN
                ROLLBACK TRANSACTION;
                SELECT 0;
                RETURN;
            END
            IF @regio IS NULL
                DELETE FROM dbo.TeamKalenderRegio WHERE ClubCode=@clubCode AND TeamId=@teamId AND Seizoen=@seizoen;
            ELSE
            BEGIN
                UPDATE dbo.TeamKalenderRegio WITH (UPDLOCK, HOLDLOCK) SET Regio=@regio
                    WHERE ClubCode=@clubCode AND TeamId=@teamId AND Seizoen=@seizoen;
                IF @@ROWCOUNT = 0
                    INSERT INTO dbo.TeamKalenderRegio (ClubCode, TeamId, Seizoen, Regio)
                    VALUES (@clubCode, @teamId, @seizoen, @regio);
            END
            COMMIT TRANSACTION;
            SELECT 1;", conn);
        cmd.Parameters.AddWithValue("@clubCode", clubCode);
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = seizoen;
        cmd.Parameters.Add("@regio", System.Data.SqlDbType.VarChar, 20).Value = (object?)regio ?? DBNull.Value;
        return await cmd.ExecuteScalarAsync() is 1;
    }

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
