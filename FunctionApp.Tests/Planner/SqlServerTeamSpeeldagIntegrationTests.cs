using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using SportlinkFunction.Admin;
using SportlinkFunction.Planner;
using System.Text.Json;
using Xunit;

namespace FunctionApp.Tests.Planner;

/// <summary>
/// Speeldag van een team tegenover de clubspeeldag op de SQL Server-tier (#2045), tegenhanger van de Postgres-tests:
/// de teamkeuze van het teamrooster en de poort voor het e-mailantwoord. Draait alleen met
/// <c>SQLSERVER_TEST_CONNECTION_STRING</c> (zie <see cref="TeamRoosterSqlOmgeving"/>); de wegwerpclub speelt op zaterdag.
/// </summary>
public class SqlServerTeamSpeeldagIntegrationTests
{
    private static string Cs => TeamRoosterSqlOmgeving.ConnectionString;
    private const string Club = TeamRoosterSqlOmgeving.Club;
    private static int _teller = 98500;

    private static Task HisTeamAsync(TeamRoosterSqlOmgeving db, string naam, string? speeldag, string soort = "regulier")
        => db.ExecAsync(@"
            INSERT INTO his.teams (bk_teams, teamnaam, competitiesoort, speeldag, ClubCode)
            VALUES (@bk, @naam, @soort, @speeldag, @club)",
            ("@bk", $"zts2045-{Interlocked.Increment(ref _teller)}"), ("@naam", naam), ("@soort", soort), ("@speeldag", speeldag));

    private static async Task<List<string>> KeuzeNamenAsync(bool voorTeamrooster)
    {
        var lijst = await AdminTeamsRepository.GetKeuzelijstAsync(Club, Cs, voorTeamrooster);
        return lijst.Select(t => JsonSerializer.SerializeToElement(t).GetProperty("teamnaam").GetString()!).ToList();
    }

    [SqlServerFact]
    public async Task Teamkeuze_VerbergtAlleenTeamsMetEenAndereSpeeldag_EnAndereLijstenBlijvenGelijk()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, "Vrijdag");
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team2, "zaterdag");

        (await KeuzeNamenAsync(true)).Should().Equal(TeamRoosterSqlOmgeving.Team2);
        (await KeuzeNamenAsync(false)).Should().HaveCount(2, "zonder de opt-in blijft de lijst ongewijzigd");

        await db.ExecAsync("UPDATE his.teams SET speeldag = 'Week' WHERE ClubCode = @club AND teamnaam = @naam", ("@naam", TeamRoosterSqlOmgeving.Team2));
        (await KeuzeNamenAsync(true)).Should().BeEmpty("Week telt als een andere dag");

        await db.ExecAsync("UPDATE his.teams SET speeldag = NULL WHERE ClubCode = @club");
        (await KeuzeNamenAsync(true)).Should().HaveCount(2, "een lege speeldag verbergt een team niet");
    }

    [SqlServerFact]
    public async Task Poort_GeeftDeSpeeldagenVanDeReguliereCompetitie()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, "Vrijdag");
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, "Zondag", soort: "beker");
        var poort = new SqlServerTeamRoosterPoort(Cs, Club, NullLogger.Instance);

        var speeldagen = await poort.HaalTeamSpeeldagenOpAsync(new(db.TeamId1, TeamRoosterSqlOmgeving.Team1, "JO11", null));

        speeldagen.Should().Equal("Vrijdag");
        TeamSpeeldag.IsAndereDag(speeldagen.ToList(), DayOfWeek.Saturday).Should().BeTrue();
        (await poort.HaalTeamSpeeldagenOpAsync(new(db.TeamId2, TeamRoosterSqlOmgeving.Team2, "JO12", null))).Should().BeEmpty();
    }
}
