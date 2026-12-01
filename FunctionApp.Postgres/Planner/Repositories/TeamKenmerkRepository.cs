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
internal static class TeamKenmerkRepository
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
    internal static async Task<List<TeamKenmerkDto>> HaalKenmerkenOpAsync(string connectionString, string clubCode, string seizoen)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        return await TeamRoosterRepository.LeesAsync(conn, @"
            SELECT t.teamid, t.teamnaam, t.leeftijdscategorie, t.categorie, COALESCE(s.gebruikt, FALSE), k.regio
              FROM public.teams t
              LEFT JOIN public.teamkalenderregio k ON k.clubcode=t.clubcode AND k.teamid=t.teamid AND k.seizoen=@seizoen
              LEFT JOIN public.teamsnipperdag s
                     ON s.clubcode = t.clubcode AND s.teamid = t.teamid AND s.seizoen = @seizoen
             WHERE t.clubcode = @clubcode AND t.isactief = TRUE
             ORDER BY t.teamnaam",
            p => { p.AddWithValue("clubcode", clubCode); p.AddWithValue("seizoen", seizoen); },
            r => new TeamKenmerkDto
            {
                TeamId = r.GetInt32(0),
                Teamnaam = r.GetString(1),
                LeeftijdsCategorie = r.IsDBNull(2) ? null : r.GetString(2),
                Categorie = r.IsDBNull(3) ? null : r.GetString(3).Trim(),
                KalenderRegio = r.IsDBNull(5) ? null : r.GetString(5),
                SnipperdagGebruikt = r.GetBoolean(4),
            });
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

    internal static async Task<bool> ZetRegioAsync(string connectionString, string clubCode, int teamId, string seizoen, string? regio)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        const string wis = @"WITH team AS (SELECT teamid FROM public.teams WHERE teamid=@teamid AND clubcode=@clubcode),
            gewist AS (DELETE FROM public.teamkalenderregio WHERE clubcode=@clubcode AND teamid IN (SELECT teamid FROM team)
            AND seizoen=@seizoen) SELECT EXISTS(SELECT 1 FROM team)";
        const string bewaar = @"WITH gewijzigd AS (
            INSERT INTO public.teamkalenderregio (clubcode,teamid,seizoen,regio)
            SELECT clubcode,teamid,@seizoen,@regio FROM public.teams WHERE teamid=@teamid AND clubcode=@clubcode
            ON CONFLICT (clubcode,teamid,seizoen) DO UPDATE SET regio=EXCLUDED.regio RETURNING teamid)
            SELECT EXISTS(SELECT 1 FROM gewijzigd)";
        await using var cmd = new NpgsqlCommand(regio is null ? wis : bewaar, conn);
        BindTeamSeizoen(cmd.Parameters, clubCode, teamId, seizoen);
        if (regio is not null) cmd.Parameters.AddWithValue("regio", regio);
        return await cmd.ExecuteScalarAsync() is true;
    }

    private static void BindTeamSeizoen(NpgsqlParameterCollection p, string clubCode, int teamId, string seizoen)
    {
        p.AddWithValue("clubcode", clubCode);
        p.AddWithValue("teamid", teamId);
        p.AddWithValue("seizoen", seizoen);
    }
}
