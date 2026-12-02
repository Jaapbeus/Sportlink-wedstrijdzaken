using Npgsql;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner.Repositories;

internal static partial class TeamRoosterRepository
{
    internal static async Task<List<KalenderBronRij>> LeesKalenderGridDagenAsync(string cs, string seizoen)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        return await LeesAsync(conn, """
            SELECT v.regio, v.spoor, v.status, v.startdatum, d.datum, d.dagtype, d.fase
            FROM public.knvbkalenderversie v
            LEFT JOIN public.knvbkalenderspoordag d USING (seizoen, regio, spoor)
            WHERE v.seizoen = @seizoen
            ORDER BY v.regio, v.spoor, d.datum
            """, p => p.AddWithValue("seizoen", seizoen),
            r => new KalenderBronRij(r.GetString(0), r.GetString(1), r.GetString(2),
                Datum(r, 3), Datum(r, 4), Tekst(r, 5), r.IsDBNull(6) ? null : r.GetInt16(6)));
    }

    internal static async Task<List<KalenderTeamPoule>> LeesKalenderGridPoulesAsync(string cs, string clubCode)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        var namen = await LeesAsync(conn, """
            SELECT teamid, teamnaam FROM public.teams WHERE clubcode = @clubcode AND isactief
            UNION ALL
            SELECT a.teamid, a.ruwetekst FROM public.teamaliassen a
            JOIN public.teams t ON t.clubcode = a.clubcode AND t.teamid = a.teamid
            WHERE a.clubcode = @clubcode AND a.status = 'validated' AND t.isactief
            """, p => p.AddWithValue("clubcode", clubCode), r => (r.GetInt32(0), r.GetString(1)));
        if (namen.Count == 0) return [];
        // his.teams ontstaat bij de eerste Sportlink-sync. De KNVB-bronnen bestaan al bij installatie.
        await using var bestaat = new NpgsqlCommand("SELECT to_regclass('his.teams') IS NOT NULL", conn);
        if (await bestaat.ExecuteScalarAsync() is not true) return [];
        var poules = await LeesAsync(conn, $"""
            SELECT t.teamnaam, t.poulecode, t.competitiesoort, t.competitienaam, t.klasse, s.speelschema
            FROM his.teams t
            LEFT JOIN public.poulespeelschema s ON s.clubcode = @clubcode AND s.poulecode = t.poulecode
            WHERE {PostgresClubScope.HisFilter("t")}
            """, p =>
            {
                p.AddWithValue("clubcode", clubCode);
                p.AddWithValue("primaireclubcode", PostgresClubScope.Primary);
            }, r => (Tekst(r, 0), r.IsDBNull(1) ? (long?)null : r.GetInt64(1), Tekst(r, 2),
                Tekst(r, 3), Tekst(r, 4), r.IsDBNull(5) ? (int?)null : r.GetInt16(5)));
        return KalenderGrid.KoppelPoules(namen, poules);
    }

    private static DateOnly? Datum(NpgsqlDataReader r, int index) => r.IsDBNull(index) ? null : r.GetFieldValue<DateOnly>(index);
}
