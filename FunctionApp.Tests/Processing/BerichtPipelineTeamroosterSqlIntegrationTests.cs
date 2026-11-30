using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using FunctionApp.Tests.Planner;
using Microsoft.Extensions.Logging.Abstractions;
using Newtonsoft.Json.Linq;
using Planner.Shared.Email;
using Planner.Shared.TeamResolution;
using SportlinkFunction.Email;
using SportlinkFunction.Processing;
using Xunit;

namespace FunctionApp.Tests.Processing;

/// <summary>
/// AC-26 (#2032) van binnenkomend bericht tot gegenereerd antwoord op de SQL Server-tier, gelijk aan de Postgres-test:
/// <see cref="BerichtPipeline.VerwerkMetPlannerAsync"/> en <see cref="BerichtPipeline.BouwTemplateAntwoord"/> samen met het echte
/// teamrooster. De klok van het herplanpad staat vast op 30 november 2026, het seizoen is 2026/2027 met een eigen gecontroleerde
/// kalender voor een eigen regio. Een afgelaste thuiswedstrijd krijgt voorstellen met veld, een uitwedstrijd datums zonder veld en
/// twee wedstrijden op één dag leiden tot een vraag om verduidelijking.
/// </summary>
public class BerichtPipelineTeamroosterSqlIntegrationTests
{
    private const string Regio = "ZtestSql2032";
    private static readonly string Team = TeamRoosterSqlOmgeving.Club + " JO13-1";
    private static readonly DateTimeOffset Nu = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static readonly ClubAppSettingsSnapshot Instellingen = new(
        PlannerAfzenderNaam: "Testclub", CoordinatorNaam: null, CoordinatorFunctie: null, EmailVoetnoot: null,
        HerplanDeadlineDagen: 8, KnvbPdfBijlageIngeschakeld: false, KnvbStandaardRegio: Regio);

    /// <summary>Opstelling: team JO13-1, veld op zaterdag, gecontroleerde kalender, dekkende syncjob en de programmagrenzen.</summary>
    private static async Task<TeamRoosterSqlOmgeving> OpenAsync()
    {
        var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        try
        {
            await db.ExecAsync(@"
                UPDATE dbo.AppSettings SET KnvbStandaardRegio = @regio WHERE ClubCode = @club;
                INSERT INTO dbo.Speeltijden (Leeftijd, Veldafmeting, WedstrijdTotaal, WedstrijdHelft, WedstrijdRust, ClubCode) VALUES (N'JO13', 1, 60, 25, 10, @club);
                INSERT INTO his.teams (bk_teams, teamnaam, leeftijdscategorie, ClubCode) VALUES (N'ztr2032-3', @team, N'Onder 13', @club);
                INSERT INTO dbo.Teams (ClubCode, Teamnaam, TeamnaamGenormaliseerd, LeeftijdsCategorie) VALUES (@club, @team, N'JO13-1', N'JO13');
                INSERT INTO dbo.VeldBeschikbaarheid (VeldNummer, DagVanWeek, BeschikbaarVanaf, BeschikbaarTot, GebruikZonsondergang, ClubCode)
                    VALUES (@v1, 6, '08:00', '20:00', 0, @club);
                INSERT INTO dbo.SyncJobs (Id, ClubCode, Status, WeekOffsetFrom, WeekOffsetTo, StartedAt, CompletedAt)
                    VALUES (NEWID(), @club, N'succeeded', 0, 12, '2026-11-30T06:00:00', '2026-11-30T07:00:00')",
                ("@regio", Regio), ("@team", Team), ("@v1", TeamRoosterSqlOmgeving.Veld1));
            foreach (var spoor in new[] { "junioren-a", "junioren-b" })
                await db.ExecAsync(@"
                    INSERT INTO dbo.KnvbKalenderVersie (Seizoen, Regio, Spoor, Status, Startdatum, Bronversie, GecontroleerdOp)
                    VALUES ('2026/2027', @regio, @spoor, 'gecontroleerd', '2026-09-19', 'test', '2026-11-01');
                    WITH d AS (SELECT CAST('2026-09-19' AS date) AS datum UNION ALL SELECT DATEADD(day, 7, datum) FROM d WHERE datum < '2027-03-06')
                    INSERT INTO dbo.KnvbKalenderSpoorDag (Seizoen, Regio, Spoor, Datum, DagType, Fase)
                    SELECT '2026/2027', @regio, @spoor, datum,
                           CASE WHEN datum BETWEEN '2026-12-19' AND '2027-01-09' THEN 'Vrij' WHEN datum >= '2027-02-27' THEN 'Inhaal' ELSE 'Competitie' END, NULL
                    FROM d OPTION (MAXRECURSION 100)", ("@regio", Regio), ("@spoor", spoor));
            await Wedstrijd(db, 9840010, "2027-03-13", "13:00", "Tegenstander Z", Team, "regulier", "Te spelen", thuis: false);
            await db.WedstrijdAsync(9840011, "2027-03-06", "10:00", TeamRoosterSqlOmgeving.Team1, "Tegenstander Y", TeamRoosterSqlOmgeving.Team1,
                "regulier", "Te spelen", "Veld 1 A");
            return db;
        }
        catch
        {
            await db.DisposeAsync();
            throw;
        }
    }

    private static Task Wedstrijd(
        TeamRoosterSqlOmgeving db, long code, string datum, string tijd, string tegenstander, string team, string soort, string status, bool thuis)
        => db.WedstrijdAsync(code, datum, tijd, thuis ? team : tegenstander, thuis ? tegenstander : team, team, soort, status,
            thuis ? "Veld 1 A" : null, thuis ? TeamRoosterSqlOmgeving.Accommodatie : "Elders", competitie: "Onder 13");

    private static async Task<(JObject Json, string Body)> VerwerkAsync(string datum)
    {
        var oud = BerichtPipeline.HerplanKlok;
        BerichtPipeline.HerplanKlok = () => Nu;
        try
        {
            var classificatie = new BerichtClassificatie
            {
                Type = VerzoekType.HerplanVerzoek, TeamNaam = Team, Datum = datum, NamensWie = NamensWie.Tegenstander,
            };
            var bericht = new InkomendBericht
            {
                MessageId = "msg-roos", Afzender = "tegenstander@allstars-fc.test", AfzenderNaam = "Jan de Vries",
                Onderwerp = "Verzoek tot verzetten", Body = "Kunnen we de wedstrijd verzetten?",
            };
            var json = await BerichtPipeline.VerwerkMetPlannerAsync(
                classificatie, bericht, NullLogger.Instance, new Herkend(), TeamRoosterSqlOmgeving.Club, Instellingen);
            var (_, body) = await BerichtPipeline.BouwTemplateAntwoord(
                classificatie, json, bericht, NullLogger.Instance, Instellingen, TeamRoosterSqlOmgeving.Club);
            return (JObject.Parse(json), body);
        }
        finally
        {
            BerichtPipeline.HerplanKlok = oud;
        }
    }

    private static async Task OpruimenRegioAsync(TeamRoosterSqlOmgeving db)
        => await db.ExecAsync("DELETE FROM dbo.KnvbKalenderSpoorDag WHERE Regio = @regio; DELETE FROM dbo.KnvbKalenderVersie WHERE Regio = @regio",
            ("@regio", Regio));

    [SqlServerFact]
    public async Task Ac26_AfgelasteThuiswedstrijd_KrijgtVoorstellenMetVeld()
    {
        await using var db = await OpenAsync();
        try
        {
            await Wedstrijd(db, 9840001, "2026-12-05", "10:00", "Tegenstander A", Team, "regulier", "Afgelast", thuis: true);

            var (json, body) = await VerwerkAsync("2026-12-05");

            json.Value<bool?>("roosterVoorstellen").Should().BeTrue(json.ToString());
            var voorstellen = json["voorstellen"]!.ToList();
            voorstellen.Should().HaveCount(3, "hoogstens drie data, in rastervolgorde");
            voorstellen.Should().OnlyContain(v => v["VeldNaam"]!.ToString().StartsWith("Veld 1") && !v["ThuisclubBevestigt"]!.Value<bool>());
            voorstellen.Select(v => v["Datum"]!.ToString()).Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
            body.Should().Contain("zaterdag 12 december 2026").And.Contain("de tegenstander moet hier nog mee akkoord gaan");
        }
        finally { await OpruimenRegioAsync(db); }
    }

    [SqlServerFact]
    public async Task Ac26_Uitwedstrijd_KrijgtDatumsZonderVeld()
    {
        await using var db = await OpenAsync();
        try
        {
            await Wedstrijd(db, 9840002, "2026-12-12", "13:00", "Tegenstander B", Team, "regulier", "Te spelen", thuis: false);

            var (json, body) = await VerwerkAsync("2026-12-12");

            json.Value<bool?>("roosterVoorstellen").Should().BeTrue(json.ToString());
            json["voorstellen"]!.Should().OnlyContain(v => v["VeldNaam"]!.Type == JTokenType.Null && v["ThuisclubBevestigt"]!.Value<bool>());
            body.Should().Contain("de thuisclub bevestigt veld en tijd");
        }
        finally { await OpruimenRegioAsync(db); }
    }

    [SqlServerFact]
    public async Task Ac26_TweeWedstrijdenOpEenDag_VraagtOmVerduidelijking()
    {
        await using var db = await OpenAsync();
        try
        {
            await Wedstrijd(db, 9840003, "2027-02-13", "10:00", "Tegenstander C", Team, "regulier", "Te spelen", thuis: true);
            await Wedstrijd(db, 9840004, "2027-02-13", "14:00", "Tegenstander D", Team, "beker", "Te spelen", thuis: false);

            var (json, body) = await VerwerkAsync("2027-02-13");

            json.Value<bool?>("wedstrijdVerduidelijking").Should().BeTrue(json.ToString());
            json["kandidaten"]!.Select(k => k["Tegenstander"]!.ToString()).Should().BeEquivalentTo("Tegenstander C", "Tegenstander D");
            body.Should().Contain("Tegenstander C").And.Contain("Tegenstander D");
        }
        finally { await OpruimenRegioAsync(db); }
    }

    [SqlServerFact]
    public async Task GeenWedstrijdOpDatum_GeeftNietGevonden()
    {
        await using var db = await OpenAsync();
        try
        {
            var (json, _) = await VerwerkAsync("2027-02-20");

            json.Value<bool?>("gevonden").Should().BeFalse();
        }
        finally { await OpruimenRegioAsync(db); }
    }

    private sealed class Herkend : ITeamResolver
    {
        public Task<TeamResolutionResult> ResolveAsync(TeamResolutionRequest request)
            => Task.FromResult(new TeamResolutionResult(
                1, request.RuweTeamTekst, 1.0, Array.Empty<TeamCandidate>(), ResolutionBron.ExacteMatch));
    }
}
