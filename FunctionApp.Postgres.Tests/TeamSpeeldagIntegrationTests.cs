using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Admin;
using FunctionApp.Postgres.Planner;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Text.Json;
using Planner.Shared.Teamrooster;
using Xunit;
using static FunctionApp.Postgres.Tests.TeamRoosterTestData;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Speeldag van een team tegenover de clubspeeldag op de Postgres-tier (#2045): de teamkeuze van het teamrooster en de
/// poort voor het e-mailantwoord, met gelijke, andere ("Vrijdag", "Week") en lege speeldag. Alleen verzonnen teams.
/// </summary>
public class TeamSpeeldagIntegrationTests : IDisposable
{
    private const string Club = "tc-teamspeeldag";
    private static int _teller = 9850;

    public void Dispose() => RuimOp(Club);

    private static async Task<int> TeamMetSpeeldagAsync(NpgsqlConnection conn, string naam, string? speeldag, string soort = "regulier")
    {
        var id = await TeamAsync(conn, Club, naam, "Senioren");
        await ExecAsync(conn, "DELETE FROM his.teams WHERE clubcode = @club AND teamnaam = @naam", ("club", Club), ("naam", naam));
        var code = Interlocked.Increment(ref _teller);
        await ExecAsync(conn, "DELETE FROM his.teams WHERE teamcode = @code", ("code", code));
        await ExecAsync(conn, @"
            INSERT INTO his.teams (teamcode, lokaleteamcode, poulecode, teamnaam, competitiesoort, speeldag, clubcode, mta_inserted, mta_modified)
            VALUES (@code, @code, @code, @naam, @soort, @speeldag, @club, NOW(), NOW())",
            ("code", code), ("naam", naam), ("soort", soort), ("speeldag", (object?)speeldag ?? DBNull.Value), ("club", Club));
        return id;
    }

    private static async Task<List<string>> KeuzeNamenAsync(bool voorTeamrooster)
    {
        var lijst = await AdminTeamsRepository.GetKeuzelijstAsync(Club, ConnectionString, voorTeamrooster);
        return lijst.Select(t => JsonSerializer.SerializeToElement(t).GetProperty("teamnaam").GetString()!).ToList();
    }

    [PostgresFact]
    public async Task Teamkeuze_VerbergtAlleenTeamsMetEenAndereSpeeldag_EnAndereLijstenBlijvenGelijk()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 1", "Zaterdag");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 2", "zaterdag");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 35+1", "Vrijdag");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 3", "Week");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 4", null);
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 5", "");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 6", "Vrijdag", soort: "beker");
        await TeamAsync(conn, Club, "tc-teamspeeldag 7", "Senioren");
        await ExecAsync(conn, "DELETE FROM his.teams WHERE clubcode = @club AND teamnaam = 'tc-teamspeeldag 7'", ("club", Club));

        (await KeuzeNamenAsync(true)).Should().Equal(
            "tc-teamspeeldag 1", "tc-teamspeeldag 2", "tc-teamspeeldag 4", "tc-teamspeeldag 5", "tc-teamspeeldag 6", "tc-teamspeeldag 7");
        (await KeuzeNamenAsync(false)).Should().HaveCount(8, "zonder de opt-in blijft de lijst ongewijzigd");
    }

    [PostgresFact]
    public async Task Teamkeuze_ClubOpZondag_VerbergtHetZaterdagteam()
    {
        await using var conn = await OpenSchoonAsync(Club, speeldag: "zondag");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 1", "Zaterdag");
        await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 2", "Zondag");

        (await KeuzeNamenAsync(true)).Should().Equal("tc-teamspeeldag 2");
    }

    [PostgresFact]
    public async Task Poort_GeeftDeSpeeldagenVanDeReguliereCompetitie()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var vrijdag = await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 35+1", "Vrijdag");
        var leeg = await TeamMetSpeeldagAsync(conn, "tc-teamspeeldag 4", null);
        var poort = new PostgresTeamRoosterPoort(ConnectionString, Club, NullLogger.Instance);

        var speeldagen = await poort.HaalTeamSpeeldagenOpAsync(new(vrijdag, "tc-teamspeeldag 35+1", "Senioren", null));

        speeldagen.Should().Equal("Vrijdag");
        TeamSpeeldag.IsAndereDag(speeldagen.ToList(), DayOfWeek.Saturday).Should().BeTrue();
        (await poort.HaalTeamSpeeldagenOpAsync(new(leeg, "tc-teamspeeldag 4", "Senioren", null))).Should().BeEmpty();
    }
}
