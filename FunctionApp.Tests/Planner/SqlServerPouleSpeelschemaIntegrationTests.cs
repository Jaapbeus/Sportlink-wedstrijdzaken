using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Sync;
using SportlinkFunction;
using SportlinkFunction.Planner;
using Xunit;

namespace FunctionApp.Tests.Planner;

/// <summary>
/// Speelschema per poule op de SQL Server-tier (#2045), tegenhanger van de Postgres-tests: opslag per club en poulecode,
/// opzoeken voor het team via de reguliere poule en de sync-stap met een vervangen HTTP-aanroep. Alleen verzonnen
/// teams en poulecodes (9xxx); draait alleen met <c>SQLSERVER_TEST_CONNECTION_STRING</c> (zie <see cref="TeamRoosterSqlOmgeving"/>).
/// </summary>
public class SqlServerPouleSpeelschemaIntegrationTests
{
    private static string Cs => TeamRoosterSqlOmgeving.ConnectionString;
    private const string Club = TeamRoosterSqlOmgeving.Club;
    private static int _teller = 98000;

    private static SqlServerTeamRoosterPoort Poort() => new(Cs, Club, NullLogger.Instance);

    private static Task HisTeamAsync(
        TeamRoosterSqlOmgeving db, string naam, long poulecode, string? soort = "regulier", string? leeftijd = "Senioren",
        string? competitie = "Mannen Zaterdag Standaard", string? klasse = "3e klasse")
        => db.ExecAsync(@"
            INSERT INTO his.teams (bk_teams, teamnaam, poulecode, competitiesoort, leeftijdscategorie, competitienaam, klasse, ClubCode)
            VALUES (@bk, @naam, @poule, @soort, @leeftijd, @competitie, @klasse, @club)",
            ("@bk", $"zps2045-{Interlocked.Increment(ref _teller)}"), ("@naam", naam), ("@poule", poulecode), ("@soort", soort),
            ("@leeftijd", leeftijd), ("@competitie", competitie), ("@klasse", klasse));

    [SqlServerFact]
    public async Task KalenderGrid_KoppeltDeActievePouleViaEenGevalideerdeAlias()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync("""
            INSERT INTO dbo.TeamAliassen (ClubCode, TeamId, RuweTekst, RuweTekstGenormaliseerd, Bron, Status)
            VALUES (@club, @team, N'Kalender 6', N'KALENDER 6', N'Sync', N'validated'),
                   (@club, @team, N'Kalender 2', N'KALENDER 2', N'Sync', N'pending')
            """, ("@team", db.TeamId1));
        await HisTeamAsync(db, "Kalender 6", 9921);
        await HisTeamAsync(db, "Kalender 2", 9922);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9923);
        await db.ExecAsync("UPDATE his.teams SET mta_deleted = GETUTCDATE() WHERE ClubCode = @club AND poulecode = 9923");
        await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, 9921, new PouleSamenvatting(11, 12));

        var rijen = await Poort().LeesKalenderGridPoulesAsync();

        var poule = rijen.Should().ContainSingle().Which;
        poule.TeamId.Should().Be(db.TeamId1);
        poule.Poulecode.Should().Be(9921L);
        poule.Speelschema.Should().Be(12);
    }

    [SqlServerFact]
    public async Task Speelschema_VanDeReguliereRijVanHetTeam_WordtTerugGegeven()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var team = new RoosterTeam(db.TeamId1, TeamRoosterSqlOmgeving.Team1, "Senioren", null);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9901);
        await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, 9901, new PouleSamenvatting(11, 12));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().Be(12);
    }

    [SqlServerFact]
    public async Task Speelschema_NogNietOpgehaaldOfZonderBekendSchema_GeeftNull()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var team = new RoosterTeam(db.TeamId1, TeamRoosterSqlOmgeving.Team1, "Senioren", null);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9902);

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("nog niet opgehaald");

        await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, 9902, new PouleSamenvatting(8, 8));
        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("een poule van 8 heeft geen schemaspoor");
    }

    [SqlServerFact]
    public async Task Speelschema_TeamInNieuwePoule_ErftNooitDeOudeWaarde()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var team = new RoosterTeam(db.TeamId1, TeamRoosterSqlOmgeving.Team1, "Senioren", null);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9903);
        await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, 9903, new PouleSamenvatting(14, 14));
        (await Poort().HaalSpeelschemaOpAsync(team)).Should().Be(14);

        await db.ExecAsync("UPDATE his.teams SET poulecode = 9904 WHERE ClubCode = @club AND teamnaam = @naam", ("@naam", TeamRoosterSqlOmgeving.Team1));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("poule 9904 is nog niet opgehaald");
    }

    [SqlServerFact]
    public async Task Speelschema_MeerdereReguliereRijenOfBeker_KiestNietsOfNegeertBeker()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var team = new RoosterTeam(db.TeamId1, TeamRoosterSqlOmgeving.Team1, "Senioren", null);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9905);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9906);
        await HisTeamAsync(db, TeamRoosterSqlOmgeving.Team1, 9907, soort: "beker");
        foreach (var poule in new long[] { 9905, 9906, 9907 })
            await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, poule, new PouleSamenvatting(12, 12));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("twee reguliere poules: nooit raden");

        await db.ExecAsync("DELETE FROM his.teams WHERE ClubCode = @club AND poulecode = 9906");
        (await Poort().HaalSpeelschemaOpAsync(team)).Should().Be(12, "de bekerrij telt niet mee");
    }

    [SqlServerFact]
    public async Task Bewaar_BestaandePoule_WerktBijEnWistHetSchemaBijEenLegeRespons()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, 9909, new PouleSamenvatting(12, 12));
        await PouleSpeelschemaRepository.BewaarAsync(Cs, Club, 9909, new PouleSamenvatting(0, null));

        Convert.ToInt32(await db.ScalarAsync(
            "SELECT COUNT(*) FROM dbo.PouleSpeelschema WHERE ClubCode = @club AND PouleCode = 9909 AND Speelschema IS NULL AND AantalTeams = 0"))
            .Should().Be(1);
        Convert.ToDateTime(await db.ScalarAsync("SELECT OpgehaaldOp FROM dbo.PouleSpeelschema WHERE ClubCode = @club AND PouleCode = 9909"))
            .Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5), "OpgehaaldOp is UTC");
    }

    [SqlServerFact]
    public async Task SyncStap_HaaltAlleenSeniorenpoulesOp_EnEenMislukteAanroepBreektNietAf()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await HisTeamAsync(db, "ZROOSTER2032 1", 9911);
        await HisTeamAsync(db, "ZROOSTER2032 2", 9912);
        await HisTeamAsync(db, "ZROOSTER2032 3", 9913);
        await HisTeamAsync(db, "ZROOSTER2032 JO19-1", 9914, leeftijd: "JO19", competitie: "Onder 19", klasse: "Hoofdklasse");
        await HisTeamAsync(db, "ZROOSTER2032 1", 9915, soort: "beker");
        var gevraagd = new List<long>();

        var uitkomst = await SportlinkSyncPipeline.HaalPouleSpeelschemasOpAsync(
            Cs, "https://data.invalid", "clientId=test", Club, new HerhaalBudget(), NullLogger.Instance,
            code =>
            {
                gevraagd.Add(code);
                return code == 9912 ? throw new HttpRequestException("storing") : Task.FromResult(
                    code == 9911 ? "[{\"speelnummer\":\"11\"},{\"speelnummer\":\"12\"}]" : "[{\"speelnummer\":14}]");
            });

        gevraagd.Should().Equal(9911, 9912, 9913);
        uitkomst.Should().Be(new PouleSyncUitkomst(2, 1));
        Convert.ToInt32(await db.ScalarAsync("SELECT COUNT(*) FROM dbo.PouleSpeelschema WHERE ClubCode = @club")).Should().Be(2);
        Convert.ToInt32(await db.ScalarAsync("SELECT Speelschema FROM dbo.PouleSpeelschema WHERE ClubCode = @club AND PouleCode = 9911")).Should().Be(12);
        Convert.ToInt32(await db.ScalarAsync("SELECT Speelschema FROM dbo.PouleSpeelschema WHERE ClubCode = @club AND PouleCode = 9913")).Should().Be(14);
    }
}
