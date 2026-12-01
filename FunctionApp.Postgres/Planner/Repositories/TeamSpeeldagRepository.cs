using Npgsql;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner.Repositories;

/// <summary>
/// Postgres-query's voor de speeldag van een team (#2045): de teamrijen van Sportlink (<c>his.teams</c>) en de teamkeuze
/// van het teamrooster zonder teams met een andere speeldag dan de club. De keuzes staan in <see cref="TeamSpeeldag"/>.
/// SQL Server-tegenhanger: <c>SportlinkFunction.Planner.TeamSpeeldagRepository</c>.
/// </summary>
internal static class TeamSpeeldagRepository
{
    /// <summary>Alle teamrijen van de club met naam, soort, poulecode en speeldag (<c>his.teams</c>).</summary>
    internal static Task<List<HisTeamRij>> LeesHisTeamRijenAsync(NpgsqlConnection conn, string clubCode)
        => TeamRoosterRepository.LeesAsync(conn, $@"
            SELECT t.teamnaam, t.competitiesoort, t.poulecode, t.speeldag
              FROM his.teams t
             WHERE {PostgresClubScope.HisFilter("t")}",
            p =>
            {
                p.AddWithValue("clubcode", clubCode);
                p.AddWithValue("primaireclubcode", PostgresClubScope.Primary);
            },
            r => new HisTeamRij(Tekst(r, 0), Tekst(r, 1), r.IsDBNull(2) ? null : r.GetInt64(2), Tekst(r, 3)));

    /// <summary>De speeldagteksten van de reguliere competitie van het team; leeg = onbekend.</summary>
    internal static async Task<IReadOnlyList<string>> HaalSpeeldagenOpAsync(string connectionString, string clubCode, RoosterTeam team)
    {
        await using var conn = new NpgsqlConnection(connectionString);
        await conn.OpenAsync();
        var schrijfwijzen = await PlannerMatchRepository.SchrijfwijzenVanTeamAsync(conn, clubCode, team.TeamId);
        return TeamSpeeldag.Speeldagen(await LeesHisTeamRijenAsync(conn, clubCode), schrijfwijzen);
    }

    /// <summary>De teamkeuze zoals <c>GetKeuzelijstAsync</c>, zonder de teams met een andere speeldag dan de club.</summary>
    internal static async Task<List<object>> GetKeuzelijstVoorTeamroosterAsync(string clubCode, string cs)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        var teams = await TeamRoosterRepository.LeesAsync(conn, @"
            SELECT teamid, teamnaam, leeftijdscategorie FROM public.teams
             WHERE clubcode = @cc AND isactief = TRUE ORDER BY teamnaam",
            p => p.AddWithValue("cc", clubCode),
            r => (TeamId: r.GetInt32(0), Teamnaam: r.GetString(1), Leeftijd: Tekst(r, 2)));
        var aliassen = await TeamRoosterRepository.LeesAsync(conn, @"
            SELECT teamid, ruwetekst FROM public.teamaliassen WHERE clubcode = @cc AND status = 'validated'",
            p => p.AddWithValue("cc", clubCode),
            r => (TeamId: r.GetInt32(0), Alias: r.GetString(1)));
        var verborgen = TeamSpeeldag.TeamIdsMetAndereDag(
            teams.Select(t => (t.TeamId, t.Teamnaam)), aliassen, await LeesHisTeamRijenAsync(conn, clubCode),
            (await TeamKenmerkRepository.HaalClubInstellingenOpAsync(cs, clubCode)).Speeldag);
        return teams.Where(t => !verborgen.Contains(t.TeamId))
            .Select(t => (object)new { teamId = t.TeamId, teamnaam = t.Teamnaam, leeftijdsCategorie = t.Leeftijd }).ToList();
    }

    private static string? Tekst(NpgsqlDataReader r, int kolom) => r.IsDBNull(kolom) ? null : r.GetString(kolom);
}
