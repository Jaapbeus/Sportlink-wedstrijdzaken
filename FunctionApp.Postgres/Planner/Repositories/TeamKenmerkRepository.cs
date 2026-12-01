using Npgsql;
using NpgsqlTypes;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner.Repositories;

/// <summary>
/// Postgres-query's voor de clubinstellingen van het teamrooster en de teamkenmerken (#2032): speeldag,
/// doordeweekse dagen, KNVB-regio, categorie A/B per team en de snipperdagvlag per team en seizoen. Er wordt niet
/// bewaard wie een vlag zette (AVG). Elke schrijfactie is gescoped op <c>clubcode</c>.
/// </summary>
internal static partial class TeamKenmerkRepository
{
    /// <summary>Speeldag, doordeweekse dagen en KNVB-regio van de club; zonder rij de kolomdefaults (zaterdag, uit, geen regio).</summary>
    internal static async Task<RoosterClubInstellingen> HaalClubInstellingenOpAsync(string connectionString, string clubCode)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var rijen = await TeamRoosterRepository.LeesAsync(conn,
            "SELECT speeldag, doordeweekstoegestaan, knvbstandaardregio FROM public.appsettings WHERE clubcode = @clubcode LIMIT 1",
            p => p.AddWithValue("clubcode", clubCode),
            r => new RoosterClubInstellingen(
                SpeeldagInstelling.NaarDag(r.GetString(0)) ?? DayOfWeek.Saturday, r.GetBoolean(1),
                r.IsDBNull(2) ? null : r.GetString(2)));
        return rijen.FirstOrDefault() ?? new RoosterClubInstellingen(DayOfWeek.Saturday, false, null);
    }

    internal static async Task<bool> IsSnipperdagGebruiktAsync(string connectionString, string clubCode, int teamId, string seizoen)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var rijen = await TeamRoosterRepository.LeesAsync(conn,
            "SELECT gebruikt FROM public.teamsnipperdag WHERE clubcode = @clubcode AND teamid = @teamid AND seizoen = @seizoen",
            p => BindTeamSeizoen(p, clubCode, teamId, seizoen),
            r => r.GetBoolean(0));
        return rijen.FirstOrDefault();
    }

    /// <summary>Alle actieve teams met hun categorie en de snipperdagvlag van het gegeven seizoen ("" = geen seizoen: nooit gebruikt).</summary>
    internal static async Task<List<TeamKenmerkDto>> HaalKenmerkenOpAsync(
        string connectionString, string clubCode, string seizoen, int? teamId = null)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        return await HaalKenmerkenOpAsync(conn, null, clubCode, seizoen, teamId);
    }

    internal static async Task<List<TeamKenmerkDto>> HaalKenmerkenOpAsync(NpgsqlConnection conn,
        NpgsqlTransaction? tx, string clubCode, string seizoen, int? teamId = null)
    {
        return await TeamRoosterRepository.LeesAsync(conn, """
            SELECT t.teamid, t.teamnaam, t.leeftijdscategorie, COALESCE(v.handmatigecategorie, t.categorie),
                   COALESCE(s.gebruikt, false), k.regio, v.categoriekeuze, v.regiokeuze, a.knvbstandaardregio,
                   (SELECT json_agg(h ORDER BY h.fase DESC NULLS LAST, h.deelnamesleutel, h.versie DESC)::text
                      FROM (SELECT f.deelnamesleutel, f.versie, f.poulecode, f.competitie, f.klasse, f.poule,
                                   f.fase, f.reeks, f.categorie, f.categoriebron, f.organiserenddistrict, f.kalenderregio,
                                   f.regiobron, f.definitief, f.eersteduel, f.laatsteduel, f.wedstrijdcode,
                                   f.geldigvanafutc, f.geldigtotutc, f.geldigtotutc IS NOT NULL AS vervangen
                              FROM public.teamfaseindeling f
                             WHERE f.clubcode=t.clubcode AND f.teamid=t.teamid AND f.seizoen=@seizoen) h),
                   EXISTS (SELECT 1 FROM public.teamfaseindeling WHERE clubcode=@clubcode)
              FROM public.teams t
              LEFT JOIN public.teamfasekeuze v ON v.clubcode=t.clubcode AND v.teamid=t.teamid AND v.seizoen=@seizoen
              LEFT JOIN public.teamkalenderregio k ON k.clubcode=t.clubcode AND k.teamid=t.teamid AND k.seizoen=@seizoen
              LEFT JOIN public.teamsnipperdag s ON s.clubcode=t.clubcode AND s.teamid=t.teamid AND s.seizoen=@seizoen
              LEFT JOIN public.appsettings a ON a.clubcode=t.clubcode
             WHERE t.clubcode=@clubcode AND (@teamid IS NULL AND t.isactief OR t.teamid=@teamid)
             ORDER BY t.teamnaam
            """,
            p =>
            {
                p.AddWithValue("clubcode", clubCode);
                p.AddWithValue("seizoen", seizoen);
                p.AddWithValue("teamid", NpgsqlDbType.Integer, (object?)teamId ?? DBNull.Value);
            }, r =>
            {
                string? Tekst(int i) => r.IsDBNull(i) ? null : r.GetString(i);
                var team = new TeamKenmerkDto
                {
                    TeamId = r.GetInt32(0), Teamnaam = r.GetString(1), LeeftijdsCategorie = Tekst(2),
                    Categorie = Tekst(3)?.Trim(), SnipperdagGebruikt = r.GetBoolean(4), KalenderRegio = Tekst(5),
                    CategorieKeuze = Tekst(6), RegioKeuze = Tekst(7), Historie = TeamFaseKenmerken.LeesHistorie(Tekst(9))
                };
                TeamFaseKenmerkbeleid.BepaalActueel(team, Tekst(8), r.GetBoolean(10));
                return team;
            }, tx);
    }

    /// <summary>Zet de categorie ("A", "B" of null = niet ingesteld); false als het team niet bij deze club hoort.</summary>
    internal static async Task<bool> ZetCategorieAsync(string connectionString, string clubCode, int teamId, string? categorie)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(
            "UPDATE public.teams SET categorie = @categorie, mta_modified = NOW() WHERE clubcode = @clubcode AND teamid = @teamid", conn);
        cmd.Parameters.Add(new NpgsqlParameter("categorie", NpgsqlDbType.Varchar) { Value = (object?)categorie ?? DBNull.Value });
        cmd.Parameters.AddWithValue("clubcode", clubCode);
        cmd.Parameters.AddWithValue("teamid", teamId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    /// <summary>Zet of wijzigt de snipperdagvlag van het team in het seizoen (upsert); false als het team niet bij deze club hoort.</summary>
    internal static async Task<bool> ZetSnipperdagAsync(string connectionString, string clubCode, int teamId, string seizoen, bool gebruikt)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"
            INSERT INTO public.teamsnipperdag (clubcode, teamid, seizoen, gebruikt, gewijzigdop)
            SELECT t.clubcode, t.teamid, @seizoen, @gebruikt, NOW()
              FROM public.teams t
             WHERE t.clubcode = @clubcode AND t.teamid = @teamid
            ON CONFLICT (clubcode, teamid, seizoen)
            DO UPDATE SET gebruikt = EXCLUDED.gebruikt, gewijzigdop = EXCLUDED.gewijzigdop", conn);
        BindTeamSeizoen(cmd.Parameters, clubCode, teamId, seizoen);
        cmd.Parameters.AddWithValue("gebruikt", gebruikt);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    internal static async Task<string?> HaalTeamRegioOpAsync(string connectionString, string clubCode, int teamId, string seizoen)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(@"SELECT regio FROM public.teamkalenderregio
            WHERE clubcode=@clubcode AND teamid=@teamid AND seizoen=@seizoen", conn);
        BindTeamSeizoen(cmd.Parameters, clubCode, teamId, seizoen);
        return await cmd.ExecuteScalarAsync() as string;
    }

    internal static Task<bool> ZetRegioAsync(string connectionString, string clubCode, int teamId, string seizoen, string? regio)
        => ZetFaseKeuzeAsync(connectionString, clubCode, teamId, seizoen, new TeamFaseKeuzeAanvraag
        {
            RegioKeuze = regio is null ? "clubstandaard" : "handmatig",
            KalenderRegio = regio
        });

    private static void BindTeamSeizoen(NpgsqlParameterCollection p, string clubCode, int teamId, string seizoen)
    {
        p.AddWithValue("clubcode", clubCode);
        p.AddWithValue("teamid", teamId);
        p.AddWithValue("seizoen", seizoen);
    }
}
