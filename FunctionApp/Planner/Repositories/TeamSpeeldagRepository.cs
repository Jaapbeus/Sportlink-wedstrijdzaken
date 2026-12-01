using Microsoft.Data.SqlClient;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Planner;

/// <summary>
/// SQL Server-query's voor de speeldag van een team (#2045): de teamrijen van Sportlink (<c>his.teams</c>) en de teamkeuze
/// van het teamrooster zonder teams met een andere speeldag dan de club. De keuzes staan in <see cref="TeamSpeeldag"/>.
/// Postgres-tegenhanger: <c>TeamSpeeldagRepository</c> in <c>FunctionApp.Postgres</c>.
/// </summary>
internal static class TeamSpeeldagRepository
{
    /// <summary>Alle teamrijen van de club met naam, soort, poulecode en speeldag (<c>his.teams</c>).</summary>
    internal static async Task<List<HisTeamRij>> LeesHisTeamRijenAsync(SqlConnection conn, string clubCode)
    {
        await using var cmd = new SqlCommand($@"
            SELECT t.[teamnaam], t.[competitiesoort], t.[poulecode], t.[speeldag]
            FROM [his].[teams] t
            WHERE {ClubScope.HisFilter("t")}", conn);
        ClubScope.AddHisParams(cmd, clubCode);
        var rijen = new List<HisTeamRij>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            rijen.Add(new HisTeamRij(Tekst(reader, 0), Tekst(reader, 1), reader.IsDBNull(2) ? null : reader.GetInt64(2), Tekst(reader, 3)));
        return rijen;
    }

    /// <summary>De speeldagteksten van de reguliere competitie van het team; leeg = onbekend.</summary>
    internal static async Task<IReadOnlyList<string>> HaalSpeeldagenOpAsync(string connectionString, string clubCode, RoosterTeam team)
    {
        await using var conn = new SqlConnection(connectionString);
        await conn.OpenAsync();
        var schrijfwijzen = await PlannerMatchRepository.TeamSchrijfwijzenVoorIdAsync(conn, clubCode, team.TeamId);
        return TeamSpeeldag.Speeldagen(await LeesHisTeamRijenAsync(conn, clubCode), schrijfwijzen);
    }

    /// <summary>De teamkeuze zoals <c>GetKeuzelijstAsync</c>, zonder de teams met een andere speeldag dan de club.</summary>
    internal static async Task<List<object>> GetKeuzelijstVoorTeamroosterAsync(string clubCode, string cs, DayOfWeek clubSpeeldag)
    {
        await using var conn = new SqlConnection(cs);
        await conn.OpenAsync();
        var teams = new List<(int TeamId, string Teamnaam, string? Leeftijd)>();
        await using (var cmd = new SqlCommand(@"
            SELECT [TeamId], [Teamnaam], [LeeftijdsCategorie] FROM [dbo].[Teams]
            WHERE [ClubCode] = @Cc AND [IsActief] = 1 ORDER BY [Teamnaam]", conn))
        {
            cmd.Parameters.AddWithValue("@Cc", clubCode);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                teams.Add((r.GetInt32(0), r.GetString(1), Tekst(r, 2)));
        }

        var aliassen = new List<(int TeamId, string Alias)>();
        await using (var cmd = new SqlCommand(
            "SELECT [TeamId], [RuweTekst] FROM [dbo].[TeamAliassen] WHERE [ClubCode] = @Cc AND [Status] = 'validated'", conn))
        {
            cmd.Parameters.AddWithValue("@Cc", clubCode);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                aliassen.Add((r.GetInt32(0), r.GetString(1)));
        }

        var verborgen = TeamSpeeldag.TeamIdsMetAndereDag(
            teams.Select(t => (t.TeamId, t.Teamnaam)), aliassen, await LeesHisTeamRijenAsync(conn, clubCode), clubSpeeldag);
        return teams.Where(t => !verborgen.Contains(t.TeamId))
            .Select(t => (object)new { teamId = t.TeamId, teamnaam = t.Teamnaam, leeftijdsCategorie = t.Leeftijd }).ToList();
    }

    private static string? Tekst(SqlDataReader r, int kolom) => r.IsDBNull(kolom) ? null : r.GetString(kolom);
}
