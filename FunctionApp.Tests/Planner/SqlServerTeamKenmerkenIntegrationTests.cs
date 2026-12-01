using System.Text;
using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using SportlinkFunction;
using SportlinkFunction.Admin;
using SportlinkFunction.Planner;
using Xunit;

namespace FunctionApp.Tests.Planner;

/// <summary>
/// Teamkenmerken, teamrooster-endpoint en clubinstellingen van #2032 op de SQL Server-tier, tegen een echte database
/// (<see cref="TeamRoosterSqlOmgeving"/>). De endpoints draaien met de lokale ontwikkelbypass (rolcontrole uit; de
/// rolcontrole zelf staat in <c>EndpointAutorisatieTests</c>), zodat de echte query's en vertalingen doorlopen.
/// Het seizoen van "vandaag" volgt de echte klok; daarom krijgt de wegwerpclub een seizoen van 1900 tot en met 2099
/// dat vandaag altijd omvat, en een later seizoen dat het oude gedrag (laatste einddatum) zou verraden.
/// </summary>
public class SqlServerTeamKenmerkenIntegrationTests
{
    private const string BreedSeizoen = "1900/2099";

    private static async Task<TeamRoosterSqlOmgeving> OpenMetBreedSeizoenAsync()
    {
        var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync(@"
            INSERT INTO dbo.ClubSeason (ClubCode, Name, DateFrom, DateUntil) VALUES
                (@club, N'ZTEST-BRD', '1900-07-01', '2099-12-31'), (@club, N'ZTEST-LAT', '2100-01-01', '2100-12-31')");
        return db;
    }

    // ── Repository ──

    [SqlServerFact]
    public async Task Teamfase_LeestBronEnBewaartBeideKeuzesOnafhankelijkPerSeizoen()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        const string Seizoen = "2026/2027";
        var teamId = db.TeamId2; // Heeft al een globale categorie A.
        var cs = TeamRoosterSqlOmgeving.ConnectionString;
        const string club = TeamRoosterSqlOmgeving.Club;
        Task<bool> Zet(TeamFaseKeuzeAanvraag keuze) =>
            AdminTeamKenmerkenRepository.ZetFaseKeuzeAsync(club, cs, teamId, Seizoen, keuze);
        async Task<TeamKenmerkDto?> Lees(string seizoen) =>
            (await AdminTeamKenmerkenRepository.GetKenmerkenAsync(club, cs, seizoen, teamId)).SingleOrDefault();
        (await Lees(Seizoen))!.RegioBron.Should().Be("clubstandaard", "de bestaande clubkalender geldt vóór de eerste fase-import");
        await db.ExecAsync("""
            INSERT INTO dbo.TeamFaseIndeling
                (ClubCode,TeamId,Seizoen,DeelnameSleutel,Versie,TeamCode,PouleCode,Competitie,Klasse,Fase,Categorie,
                 CategorieBron,KalenderRegio,RegioBron,Definitief,EersteDuel,GeldigVanafUtc,Signatuur)
            VALUES (@club,@id,@seizoen,@fase,1,5,11,'Onder 13 (2e fase)','1e klasse',2,'B',
                    'sportlink','Oost','sportlink',1,'2026-09-10','2026-09-01T04:00:00','test')
            """, ("@id", teamId), ("@seizoen", Seizoen), ("@fase", new string('A', 64)));

        var ander = (await AdminTeamKenmerkenRepository.GetKenmerkenAsync(club, cs, Seizoen, db.TeamId1)).Single();
        ander.EffectieveRegio.Should().Be("West");
        ander.RegioBron.Should().Be("clubstandaard");
        ander.TeControleren.Should().BeTrue();
        (await Lees("2100/2101"))!.EffectieveRegio.Should().Be("West");
        var oud = (await Lees(Seizoen))!;
        oud.EffectieveCategorie.Should().Be("A");
        oud.EffectieveRegio.Should().Be("Oost");
        oud.ActieveIndeling!.Klasse.Should().Be("1e klasse");
        oud.Historie.Should().ContainSingle().Which.Categorie.Should().Be("B");
        oud.ActieveIndeling!.GeldigVanafUtc.Offset.Should().Be(TimeSpan.Zero);
        // Een oude, reeds passende waarde mag pas na bevestiging de volgende fase volgen.
        Task ZetOudeWaarde(string waarde) => db.ExecAsync("UPDATE dbo.Teams SET Categorie=@cat WHERE TeamId=@id AND ClubCode=@club", ("@cat", waarde), ("@id", teamId));
        Task<int?> Volg(TeamFaseOvernameAanvraag aanvraag) =>
            AdminTeamFaseOvernameFunction.NeemOverAsync(cs, club, aanvraag);
        await ZetOudeWaarde("B");
        var voorstel = TeamFaseOvername.Voorstel((await Lees(Seizoen))!)!;
        var aanvraag = new TeamFaseOvernameAanvraag(Seizoen, [voorstel]);
        (await Volg(aanvraag with { Teams = [voorstel, voorstel with { TeamId = int.MaxValue }] })).Should().BeNull();
        (await Lees(Seizoen))!.CategorieKeuze.Should().BeNull();
        (await Volg(aanvraag)).Should().Be(1);
        (await Volg(aanvraag)).Should().Be(0);
        (await Lees(Seizoen))!.CategorieKeuze.Should().Be("sportlink");
        await ZetOudeWaarde("A");
        (await Zet(new() { CategorieKeuze = "sportlink", RegioKeuze = "handmatig", KalenderRegio = "West" })).Should().BeTrue();
        var gewijzigd = (await Lees(Seizoen))!;
        gewijzigd.EffectieveCategorie.Should().Be("B");
        gewijzigd.CategorieBron.Should().Be("sportlink");
        gewijzigd.EffectieveRegio.Should().Be("West");
        (await Zet(new() { RegioKeuze = "sportlink" })).Should().BeTrue();
        (await Lees(Seizoen))!.EffectieveRegio.Should().Be("Oost");
        (await Zet(new() { CategorieKeuze = "handmatig", Categorie = "B" })).Should().BeTrue();
        (await Lees(Seizoen))!.CategorieBron.Should().Be("handmatig");
        (await Lees("2100/2101"))!.EffectieveCategorie.Should().Be("A");
    }

    [SqlServerFact]
    public async Task Kenmerken_ToonActieveTeamsMetCategorieEnSnipperdagVanHetSeizoen()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync("INSERT INTO dbo.TeamSnipperdag (ClubCode, TeamId, Seizoen, Gebruikt) VALUES (@club, @id, '2026/2027', 1)", ("@id", db.TeamId1));
        await db.ExecAsync("UPDATE dbo.Teams SET IsActief = 0 WHERE ClubCode = @club AND TeamId NOT IN (@a, @b)", ("@a", db.TeamId1), ("@b", db.TeamId2));

        var cs = TeamRoosterSqlOmgeving.ConnectionString;
        var metSeizoen = await AdminTeamKenmerkenRepository.GetKenmerkenAsync(TeamRoosterSqlOmgeving.Club, cs, "2026/2027");
        var anderSeizoen = await AdminTeamKenmerkenRepository.GetKenmerkenAsync(TeamRoosterSqlOmgeving.Club, cs, "2027/2028");
        var zonderSeizoen = await AdminTeamKenmerkenRepository.GetKenmerkenAsync(TeamRoosterSqlOmgeving.Club, cs, null);

        metSeizoen.Select(t => (t.TeamId, t.Teamnaam, t.LeeftijdsCategorie, t.Categorie, t.SnipperdagGebruikt)).Should().Equal(
            (db.TeamId1, TeamRoosterSqlOmgeving.Team1, "JO11", (string?)null, true),
            (db.TeamId2, TeamRoosterSqlOmgeving.Team2, "JO12", "A", false));
        anderSeizoen.Should().OnlyContain(t => !t.SnipperdagGebruikt);
        zonderSeizoen.Should().OnlyContain(t => !t.SnipperdagGebruikt);
    }

    [SqlServerFact]
    public async Task ZetCategorie_SchrijftAOfBOfLeegEnWeigertEenOnbekendTeam()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var cs = TeamRoosterSqlOmgeving.ConnectionString;

        (await AdminTeamKenmerkenRepository.ZetCategorieAsync(TeamRoosterSqlOmgeving.Club, cs, db.TeamId1, "B")).Should().BeTrue();
        (await db.ScalarAsync("SELECT Categorie FROM dbo.Teams WHERE TeamId = @id", ("@id", db.TeamId1))).Should().Be("B");
        (await AdminTeamKenmerkenRepository.ZetCategorieAsync(TeamRoosterSqlOmgeving.Club, cs, db.TeamId2, null)).Should().BeTrue();
        (await db.ScalarAsync("SELECT Categorie FROM dbo.Teams WHERE TeamId = @id", ("@id", db.TeamId2))).Should().Be(DBNull.Value);
        (await AdminTeamKenmerkenRepository.ZetCategorieAsync(TeamRoosterSqlOmgeving.Club, cs, -5, "A")).Should().BeFalse();
        (await AdminTeamKenmerkenRepository.ZetCategorieAsync("ANDERECLUB", cs, db.TeamId1, "A")).Should().BeFalse("een team van een andere club is niet te wijzigen");
        (await db.ScalarAsync("SELECT Categorie FROM dbo.Teams WHERE TeamId = @id", ("@id", db.TeamId1))).Should().Be("B");
    }

    [SqlServerFact]
    public async Task ZetSnipperdag_IsEenUpsertPerTeamEnSeizoenZonderGebruikersnaam()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var cs = TeamRoosterSqlOmgeving.ConnectionString;

        (await AdminTeamKenmerkenRepository.ZetSnipperdagAsync(TeamRoosterSqlOmgeving.Club, cs, db.TeamId1, "2026/2027", true)).Should().BeTrue();
        (await Gebruikt(db, db.TeamId1, "2026/2027")).Should().Be(true);
        var eerste = (DateTime)(await db.ScalarAsync("SELECT GewijzigdOp FROM dbo.TeamSnipperdag WHERE TeamId = @id", ("@id", db.TeamId1)))!;
        await Task.Delay(20);

        (await AdminTeamKenmerkenRepository.ZetSnipperdagAsync(TeamRoosterSqlOmgeving.Club, cs, db.TeamId1, "2026/2027", false)).Should().BeTrue();
        (await Gebruikt(db, db.TeamId1, "2026/2027")).Should().Be(false);
        (await db.ScalarAsync("SELECT COUNT(*) FROM dbo.TeamSnipperdag WHERE TeamId = @id", ("@id", db.TeamId1))).Should().Be(1, "een tweede schrijfactie werkt bij");
        ((DateTime)(await db.ScalarAsync("SELECT GewijzigdOp FROM dbo.TeamSnipperdag WHERE TeamId = @id", ("@id", db.TeamId1)))!).Should().BeAfter(eerste);

        await AdminTeamKenmerkenRepository.ZetSnipperdagAsync(TeamRoosterSqlOmgeving.Club, cs, db.TeamId1, "2027/2028", true);
        (await Gebruikt(db, db.TeamId1, "2026/2027")).Should().Be(false, "de vlag geldt per seizoen");
        (await AdminTeamKenmerkenRepository.ZetSnipperdagAsync(TeamRoosterSqlOmgeving.Club, cs, -5, "2026/2027", true)).Should().BeFalse();
        (await db.ScalarAsync("SELECT COUNT(*) FROM dbo.TeamSnipperdag WHERE TeamId = -5")).Should().Be(0);
    }

    private static Task<object?> Gebruikt(TeamRoosterSqlOmgeving db, int teamId, string seizoen) =>
        db.ScalarAsync("SELECT Gebruikt FROM dbo.TeamSnipperdag WHERE TeamId = @id AND Seizoen = @s", ("@id", teamId), ("@s", seizoen));

    // ── Endpoints (lokale bypass) ──

    [SqlServerFact]
    public async Task KalenderGridEndpoint_ToontWestEnOostVoorDeGekozenSeizoenen()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await MetBypassAsync(async () =>
        {
            async Task<KalenderGridDto> Lees(string seizoen)
            {
                var response = await AdminTeamKenmerkenFunction.KalenderGrid(
                    Verzoek(query: "?seizoen=" + Uri.EscapeDataString(seizoen)), Context());
                return response.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<KalenderGridDto>().Which;
            }

            var huidig = await Lees("2026/2027");
            var datum = new DateOnly(2026, 12, 19);
            var kolommen = huidig.Kolommen.Where(k => k.Spoor == "senioren-b-schema12").ToList();
            kolommen.Single(k => k.Regio == "West").Dagen.Single(d => d.Datum == datum).Dagtype.Should().Be("Vrij");
            kolommen.Single(k => k.Regio == "Oost").Dagen.Single(d => d.Datum == datum).Dagtype.Should().Be("InhaalOfBeker");

            var later = await Lees("2027/2028");
            var start = later.Kolommen.Single(k => k.Regio == "West" && k.Spoor == "pupillen");
            start.Status.Should().Be("alleen-startdatum");
            start.Startdatum.Should().Be(new DateOnly(2027, 9, 4));
            start.Dagen.Should().BeEmpty();
        });
    }

    [SqlServerFact]
    public async Task Endpoint_KenmerkenGet_EnCategorieEnSnipperdagPut_WerkenOpHetSeizoenVanVandaag()
    {
        await using var db = await OpenMetBreedSeizoenAsync();
        await MetBypassAsync(async () =>
        {
            var lijst = Waarde<List<TeamKenmerkDto>>(await AdminTeamKenmerkenFunction.Get(Verzoek(), Context()));
            lijst.Select(t => t.TeamId).Should().Contain([db.TeamId1, db.TeamId2]);

            StatusVan(await AdminTeamKenmerkenFunction.CategoriePut(Verzoek("""{"categorie":"B"}"""), db.TeamId1, Context())).Should().Be(200);
            StatusVan(await AdminTeamKenmerkenFunction.CategoriePut(Verzoek("""{"categorie":null}"""), db.TeamId2, Context())).Should().Be(200);
            StatusVan(await AdminTeamKenmerkenFunction.CategoriePut(Verzoek("""{"categorie":"C"}"""), db.TeamId1, Context())).Should().Be(400);
            StatusVan(await AdminTeamKenmerkenFunction.CategoriePut(Verzoek("""{"categorie":"b"}"""), db.TeamId1, Context())).Should().Be(400);
            StatusVan(await AdminTeamKenmerkenFunction.CategoriePut(Verzoek("""{"categorie":"A"}"""), -5, Context())).Should().Be(404);

            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(Verzoek("""{"gebruikt":true}"""), db.TeamId1, Context())).Should().Be(200);
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(Verzoek("""{}"""), db.TeamId1, Context())).Should().Be(400);
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(Verzoek("""{"gebruikt":true}"""), -5, Context())).Should().Be(404);

            var daarna = Waarde<List<TeamKenmerkDto>>(await AdminTeamKenmerkenFunction.Get(Verzoek(), Context()));
            var team1 = daarna.Single(t => t.TeamId == db.TeamId1);
            team1.Categorie.Should().Be("B");
            team1.SnipperdagGebruikt.Should().BeTrue();
            daarna.Single(t => t.TeamId == db.TeamId2).Categorie.Should().BeNull();
        });
        (await db.ScalarAsync("SELECT Seizoen FROM dbo.TeamSnipperdag WHERE TeamId = @id", ("@id", db.TeamId1))).Should().Be(BreedSeizoen);
    }

    [SqlServerFact]
    public async Task Endpoint_SnipperdagPut_ZonderSeizoen_Geeft404()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync("DELETE FROM dbo.ClubSeason WHERE ClubCode = @club");
        await MetBypassAsync(async () =>
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(Verzoek("""{"gebruikt":true}"""), db.TeamId1, Context())).Should().Be(404));
    }

    [SqlServerFact]
    public async Task Endpoint_SnipperdagPut_MetSeizoen_SchrijftNaarDatSeizoenEnWeigertOngeldigOfOnbekend()
    {
        await using var db = await OpenMetBreedSeizoenAsync();
        await MetBypassAsync(async () =>
        {
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(
                Verzoek("""{"gebruikt":true,"seizoen":"2100/2100"}"""), db.TeamId1, Context())).Should().Be(200);
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(
                Verzoek("""{"gebruikt":true,"seizoen":"2050/2051"}"""), db.TeamId1, Context())).Should().Be(400, "een seizoen dat de club niet kent");
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(
                Verzoek("""{"gebruikt":true,"seizoen":"2026-2027"}"""), db.TeamId1, Context())).Should().Be(400, "alleen de vorm jjjj/jjjj");
            StatusVan(await AdminTeamKenmerkenFunction.SnipperdagPut(
                Verzoek("""{"gebruikt":true,"seizoen":""}"""), db.TeamId1, Context())).Should().Be(200, "leeg = het seizoen van vandaag");
        });
        (await Gebruikt(db, db.TeamId1, "2100/2100")).Should().Be(true);
        (await Gebruikt(db, db.TeamId1, BreedSeizoen)).Should().Be(true);
        (await Gebruikt(db, db.TeamId1, "2050/2051")).Should().BeNull("een onbekend seizoen wordt nooit geschreven");
    }

    [SqlServerFact]
    public async Task Endpoint_Keuzelijst_GeeftActieveTeams()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await MetBypassAsync(async () =>
        {
            var antwoord = await AdminTeamsFunction.Keuzelijst(Verzoek(), Context());
            antwoord.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeAssignableTo<System.Collections.IEnumerable>()
                .Which.Cast<object>().Should().HaveCountGreaterThanOrEqualTo(2);
        });
    }

    [SqlServerFact]
    public async Task Endpoint_TeamSchedule_SpeeldagenWeergave_LeestHetRoosterEnFoutenZijnNederlands()
    {
        await using var db = await OpenMetBreedSeizoenAsync();
        await MetBypassAsync(async () =>
        {
            var ok = await PlannerFunction.GetTeamSchedule(
                Verzoek(query: $"?weergave=speeldagen&teamId={db.TeamId1}&veldAantal=99&veldVanaf=2099-01-01"), Context());
            var response = ok.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<TeamRoosterResponse>().Which;
            response.Team.Should().Be(TeamRoosterSqlOmgeving.Team1);
            response.Seizoen.Should().Be(BreedSeizoen);
            response.SeizoenEinde.Should().Be("2099-12-31");

            var opNaam = await PlannerFunction.GetTeamSchedule(
                Verzoek(query: $"?weergave=speeldagen&team={Uri.EscapeDataString(TeamRoosterSqlOmgeving.Team1)}"), Context());
            opNaam.Should().BeOfType<OkObjectResult>();

            StatusVan(await PlannerFunction.GetTeamSchedule(Verzoek(query: "?weergave=speeldagen&teamId=99999999"), Context())).Should().Be(404);
            StatusVan(await PlannerFunction.GetTeamSchedule(Verzoek(query: "?weergave=speeldagen&teamId=-5"), Context())).Should().Be(400);
            StatusVan(await PlannerFunction.GetTeamSchedule(Verzoek(query: "?weergave=speeldagen"), Context())).Should().Be(400);
            StatusVan(await PlannerFunction.GetTeamSchedule(Verzoek(query: $"?weergave=speeldagen&teamId={db.TeamId1}&veldVanaf=morgen"), Context())).Should().Be(400);
        });
    }

    [SqlServerFact]
    public async Task Endpoint_TeamSchedule_ZonderWeergave_BehoudtDeJsonEnGebruiktHetEindeVanHetSeizoenVanVandaag()
    {
        await using var db = await OpenMetBreedSeizoenAsync();
        await MetBypassAsync(async () =>
        {
            var antwoord = await PlannerFunction.GetTeamSchedule(
                Verzoek(query: $"?team={Uri.EscapeDataString(TeamRoosterSqlOmgeving.Team1)}"), Context());

            var schema = antwoord.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<TeamScheduleResponse>().Which;
            schema.Team.Should().Be(TeamRoosterSqlOmgeving.Team1);
            schema.SeizoenEinde.Should().Be("2099-12-31", "het einde van het seizoen waarin vandaag valt, niet het laatste einde (2100-12-31)");
            schema.Zaterdagen.Should().NotBeEmpty();
        });
    }

    // ── Clubinstellingen ──

    [SqlServerFact]
    public async Task Instellingen_GetToontSpeeldagEnDoordeweeks_PutSchrijftEnAuditeert()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await MetBypassAsync(async () =>
        {
            var antwoord = await AdminSettingsFunction.Get(Verzoek(), Context());
            var velden = antwoord.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeAssignableTo<IDictionary<string, object?>>().Which;
            velden["Speeldag"].Should().Be("zaterdag");
            velden["DoordeweeksToegestaan"].Should().Be(false);
        });

        await using var conn = new SqlConnection(TeamRoosterSqlOmgeving.ConnectionString);
        await conn.OpenAsync();
        await AdminSettingsFunction.PasWijzigingenToeAsync(conn,
            new Dictionary<string, string?> { ["Speeldag"] = "zondag", ["DoordeweeksToegestaan"] = "true" },
            TeamRoosterSqlOmgeving.Club, "test", new DateOnly(2026, 11, 10));

        (await db.ScalarAsync("SELECT Speeldag FROM dbo.AppSettings WHERE ClubCode = @club")).Should().Be("zondag");
        (await db.ScalarAsync("SELECT DoordeweeksToegestaan FROM dbo.AppSettings WHERE ClubCode = @club")).Should().Be(true);
        (await db.ScalarAsync("SELECT COUNT(*) FROM dbo.AppSettingsAudit WHERE ClubCode = @club AND Veld IN (N'Speeldag', N'DoordeweeksToegestaan')")).Should().Be(2);

        await MetBypassAsync(async () =>
        {
            var velden = (await AdminSettingsFunction.Get(Verzoek(), Context())).Should().BeOfType<OkObjectResult>().Which.Value
                .Should().BeAssignableTo<IDictionary<string, object?>>().Which;
            velden["Speeldag"].Should().Be("zondag");
            velden["DoordeweeksToegestaan"].Should().Be(true);
        });
    }

    [SqlServerFact]
    public async Task Instellingen_Speeldag_AlleenZaterdagOfZondagInDeDatabase()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await using var conn = new SqlConnection(TeamRoosterSqlOmgeving.ConnectionString);
        await conn.OpenAsync();

        var ongeldig = () => AdminSettingsFunction.PasWijzigingenToeAsync(conn,
            new Dictionary<string, string?> { ["Speeldag"] = "maandag" }, TeamRoosterSqlOmgeving.Club, "test", new DateOnly(2026, 11, 10));

        await ongeldig.Should().ThrowAsync<SqlException>("de check-constraint weigert een andere dag");
        (await db.ScalarAsync("SELECT Speeldag FROM dbo.AppSettings WHERE ClubCode = @club")).Should().Be("zaterdag");
    }

    // ── Hulp ──

    private static T Waarde<T>(IActionResult resultaat) where T : class =>
        resultaat.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeAssignableTo<T>().Which;

    private static int? StatusVan(IActionResult resultaat) => resultaat switch
    {
        ObjectResult o => o.StatusCode,
        StatusCodeResult s => s.StatusCode,
        _ => null,
    };

    private static HttpRequest Verzoek(string? body = null, string? query = null)
    {
        var context = new DefaultHttpContext();
        var bytes = Encoding.UTF8.GetBytes(body ?? "");
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;
        if (body is not null) context.Request.ContentType = "application/json";
        if (query is not null) context.Request.QueryString = new QueryString(query);
        return context.Request;
    }

    private static FunctionContext Context()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var context = new Mock<FunctionContext>();
        context.Setup(c => c.InstanceServices).Returns(services.BuildServiceProvider());
        return context.Object;
    }

    private static async Task MetBypassAsync(Func<Task> test)
    {
        var schakelaar = Environment.GetEnvironmentVariable("LOCAL_AUTH_BYPASS");
        var azure = Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME");
        try
        {
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", "true");
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", null);
            AdminEndpoint.PoortGepasseerdVoorTests = null;
            await test();
        }
        finally
        {
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", schakelaar);
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", azure);
        }
    }
}
