using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Admin;
using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Npgsql;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static FunctionApp.Postgres.Tests.TeamRoosterTestData;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Gedrag van <see cref="PostgresTeamRoosterPoort"/> tegen een echte Postgres (#2032): team opzoeken, seizoenen,
/// wedstrijden (elke status, thuis en uit, zelf geplande oefenwedstrijden), dekkingsjobs, programmahorizon,
/// KNVB-kalender, clubinstellingen en de snipperdagvlag. Zie <see cref="PostgresSyncFixtureIntegrationTests"/>
/// voor de lokale containeropzet. Datums zijn vast (2099), nooit relatief aan vandaag.
/// </summary>
public class TeamRoosterPoortIntegrationTests : IDisposable
{
    private const string Club = "tc-roosterpoort";
    private const string Andere = "tc-roosterander";
    private const string Team = "tc-roosterpoort JO13-1";

    public void Dispose() => RuimOp(Club, Andere);

    private static PostgresTeamRoosterPoort Poort(string club = Club)
        => new(ConnectionString, club, NullLogger.Instance);

    [PostgresFact]
    public async Task Teamfase_LeestBronEnBewaartBeideKeuzesOnafhankelijkPerSeizoen()
    {
        await using var conn = await OpenSchoonAsync(Club, regio: "West");
        var teamId = await TeamAsync(conn, Club, Team, "JO13", "A");
        Task<bool> Zet(TeamFaseKeuzeAanvraag keuze) =>
            TeamKenmerkRepository.ZetFaseKeuzeAsync(ConnectionString, Club, teamId, Seizoen, keuze);
        Task<TeamKenmerkDto?> Lees(string seizoen) => Poort().HaalTeamKenmerkOpAsync(teamId, seizoen);
        (await Lees(Seizoen))!.EffectieveRegio.Should().Be("West", "de bestaande clubkalender geldt vóór de eerste fase-import");
        await ExecAsync(conn, """
            INSERT INTO public.teamfaseindeling
                (clubcode,teamid,seizoen,deelnamesleutel,versie,teamcode,poulecode,competitie,klasse,fase,categorie,
                 categoriebron,kalenderregio,regiobron,definitief,eersteduel,geldigvanafutc,signatuur)
            VALUES (@club,@id,@seizoen,@fase,1,5,11,'Onder 13 (2e fase)','1e klasse',2,'B',
                    'sportlink','Oost','sportlink',true,'2098-09-10','2098-09-01T04:00:00Z','test')
            """, ("club", Club), ("id", teamId), ("seizoen", Seizoen), ("fase", new string('A', 64)));

        var anderId = await TeamAsync(conn, Club, "ALLSTARS 8");
        var ander = (await Poort().HaalTeamKenmerkOpAsync(anderId, Seizoen))!;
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
        Task ZetOudeWaarde(string waarde) => ExecAsync(conn, "UPDATE public.teams SET categorie=@cat WHERE teamid=@id AND clubcode=@club", ("cat", waarde), ("id", teamId), ("club", Club));
        Task<int?> Volg(TeamFaseOvernameAanvraag aanvraag) =>
            AdminTeamFaseOvernameFunction.NeemOverAsync(ConnectionString, Club, aanvraag);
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

    [PostgresFact]
    public async Task KalenderRegio_GeldtVoorEenTeamEnSeizoen_EnIsTeWissen()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var id = await TeamAsync(conn, Club, Team);
        var anderId = await TeamAsync(conn, Club, "ALLSTARS 7");
        Task<bool> Zet(string? regio) => TeamKenmerkRepository.ZetRegioAsync(ConnectionString, Club, id, Seizoen, regio);
        (await TeamKenmerkRepository.ZetRegioAsync(ConnectionString, Andere, id, Seizoen, "Oost")).Should().BeFalse();

        (await Zet("Oost")).Should().BeTrue();
        (await Zet("Oost")).Should().BeTrue();
        (await Poort().HaalTeamRegioOpAsync(id, Seizoen)).Should().Be("Oost");
        (await Poort().HaalTeamRegioOpAsync(anderId, Seizoen)).Should().BeNull();
        (await Poort().HaalTeamRegioOpAsync(id, "2101/2102")).Should().BeNull();
        (await Zet(null)).Should().BeTrue();
        (await Zet(null)).Should().BeTrue();
        (await Poort().HaalTeamRegioOpAsync(id, Seizoen)).Should().BeNull();
    }

    [PostgresFact]
    public async Task ZoekTeam_OpIdOpNaamEnOpGevalideerdeAlias_VindtHetTeamMetHandmatigeCategorie()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var id = await TeamAsync(conn, Club, Team, "JO13", "A");
        await ExecAsync(conn, @"
            INSERT INTO public.teamaliassen (clubcode, teamid, ruwetekst, ruwetekstgenormaliseerd, bron, status)
            VALUES (@club, @id, 'Pupillen Eerste', 'PUPILLEN EERSTE', 'test', 'validated')", ("club", Club), ("id", id));

        var opId = await Poort().ZoekTeamAsync(id, null);
        var opNaam = await Poort().ZoekTeamAsync(null, Team.ToLowerInvariant());
        var opAlias = await Poort().ZoekTeamAsync(null, "Pupillen Eerste");

        opId.Should().Be(new RoosterTeam(id, Team, "JO13", "A"));
        opNaam.Should().Be(opId, "de teamnaam is hoofdletterongevoelig");
        opAlias.Should().Be(opId, "een gevalideerde alias wijst naar hetzelfde team");
    }

    [PostgresFact]
    public async Task ZoekTeam_OnbekendInactiefOfVanEenAndereClub_GeeftNull()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var inactief = await TeamAsync(conn, Club, "tc-roosterpoort JO13-2");
        await ExecAsync(conn, "UPDATE public.teams SET isactief = FALSE WHERE teamid = @id", ("id", inactief));
        await OpenSchoonAsync(Andere);
        var vreemd = await TeamAsync(conn, Andere, "tc-roosterander JO13-1");

        (await Poort().ZoekTeamAsync(null, "Bestaat niet")).Should().BeNull();
        (await Poort().ZoekTeamAsync(inactief, null)).Should().BeNull("een inactief team telt niet");
        (await Poort().ZoekTeamAsync(vreemd, null)).Should().BeNull("een team van een andere club is niet te lezen");
    }

    [PostgresFact]
    public async Task HaalSeizoenenOp_GeeftAlleenDeSeizoenenVanDeClub()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await OpenSchoonAsync(Andere);

        var seizoenen = await Poort().HaalSeizoenenOpAsync();

        seizoenen.Should().Equal(new SeizoenPeriode(Seizoen, SeizoenVan, SeizoenTot));
    }

    [PostgresFact]
    public async Task HaalWedstrijdenOp_GeeftElkeStatusThuisEnUitVertaaldEnGesorteerd()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await VeldAsync(conn, Club, 7711, "Veld 1");
        var id = await TeamAsync(conn, Club, Team);
        await WedstrijdAsync(conn, Club, 9810101, Za1, "10:00", Team, "Tegenstander A", thuis: true);
        await WedstrijdAsync(conn, Club, 9810102, Za2, "12:30", Team, "Tegenstander B", thuis: false, soort: "beker", status: "Uitgespeeld");
        await WedstrijdAsync(conn, Club, 9810103, Za3, "11:00", Team, "Tegenstander C", thuis: true, status: "Afgelast");
        await WedstrijdAsync(conn, Club, 9810104, Za4, "11:00", Team, "Tegenstander D", thuis: true, status: "Gestaakt");
        await WedstrijdAsync(conn, Club, 9810105, Za5, "09:30", Team, "Tegenstander E", thuis: true, soort: "Oefenwedstrijd", competitie: null);
        // Een ander team telt niet mee.
        await TeamAsync(conn, Club, "tc-roosterpoort JO13-9");
        await WedstrijdAsync(conn, Club, 9810106, Za1, "10:00", "tc-roosterpoort JO13-9", "Tegenstander Z", thuis: true);
        var team = (await Poort().ZoekTeamAsync(id, null))!;

        var wedstrijden = await Poort().HaalWedstrijdenOpAsync(team, Za1, Za5);

        wedstrijden.Select(w => w.Wedstrijdcode).Should().Equal(9810101L, 9810102L, 9810103L, 9810104L, 9810105L);
        wedstrijden[0].Should().Be(new RoosterWedstrijd(
            9810101, Za1, new TimeOnly(10, 0), ThuisUit.Thuis, "Tegenstander A", WedstrijdSoort.Competitie, WedstrijdStatus.Gepland,
            "Onder 13 (2e fase)", "1e klasse", "Poule 1", "veld 1", Accommodatie, $"{Team} - Tegenstander A", false));
        wedstrijden[1].Should().Match<RoosterWedstrijd>(w => w.ThuisUit == ThuisUit.Uit && w.Tegenstander == "Tegenstander B"
            && w.Soort == WedstrijdSoort.Beker && w.Status == WedstrijdStatus.Gespeeld);
        wedstrijden[2].Status.Should().Be(WedstrijdStatus.Afgelast, "een afgelaste wedstrijd blijft zichtbaar (nog geen nieuwe datum)");
        wedstrijden[3].Status.Should().Be(WedstrijdStatus.Gestaakt);
        wedstrijden[4].Soort.Should().Be(WedstrijdSoort.Oefenwedstrijd);
    }

    [PostgresFact]
    public async Task HaalWedstrijdenOp_BegrenstOpDeDatumsBeideInclusief()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var id = await TeamAsync(conn, Club, Team);
        await WedstrijdAsync(conn, Club, 9810111, Za1, "10:00", Team, "A", thuis: true);
        await WedstrijdAsync(conn, Club, 9810112, Za2, "10:00", Team, "B", thuis: true);
        await WedstrijdAsync(conn, Club, 9810113, Za3, "10:00", Team, "C", thuis: true);
        var team = (await Poort().ZoekTeamAsync(id, null))!;

        var wedstrijden = await Poort().HaalWedstrijdenOpAsync(team, Za1, Za2);

        wedstrijden.Select(w => w.Wedstrijdcode).Should().Equal(9810111L, 9810112L);
    }

    [PostgresFact]
    public async Task HaalWedstrijdenOp_VoegtZelfGeplandeOefenwedstrijdenToeZonderVervallenOfGeannuleerde()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await VeldAsync(conn, Club, 7712, "Veld 2");
        var id = await TeamAsync(conn, Club, Team);
        await ExecAsync(conn, @"
            INSERT INTO planner.geplandewedstrijden (datum, aanvangstijd, eindtijd, veldnummer, teamnaam, tegenstander, status, isvervallen, clubcode)
            VALUES (@d1, '10:00', '11:00', 7712, @team, 'Vriendenclub', 'Bevestigd', false, @club),
                   (@d2, '10:00', '11:00', 7712, @team, 'Vervallen', 'Te bevestigen', true, @club),
                   (@d3, '10:00', '11:00', 7712, @team, 'Geannuleerd', 'Geannuleerd', false, @club)",
            ("d1", Za1), ("d2", Za2), ("d3", Za3), ("team", Team), ("club", Club));
        var team = (await Poort().ZoekTeamAsync(id, null))!;

        var wedstrijden = await Poort().HaalWedstrijdenOpAsync(team, Za1, Za5);

        var gepland = wedstrijden.Should().ContainSingle().Which;
        gepland.Should().Be(new RoosterWedstrijd(
            null, Za1, new TimeOnly(10, 0), ThuisUit.Thuis, "Vriendenclub", WedstrijdSoort.Oefenwedstrijd, WedstrijdStatus.Gepland,
            null, null, null, "Veld 2", null, $"{Team} - Vriendenclub", true));
    }

    [PostgresFact]
    public async Task HaalDekkingJobsOp_GeeftAlleenAfgerondeJobsVanDeClubVanafHetMoment()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var start = new DateTimeOffset(2099, 1, 5, 6, 0, 0, TimeSpan.Zero);
        await ExecAsync(conn, @"
            INSERT INTO public.syncjobs (id, clubcode, status, weekoffsetfrom, weekoffsetto, createdat, startedat, completedat) VALUES
              (@j1, @club, 'succeeded', -1, 2, @start, @start, @start + interval '10 minutes'),
              (@j2, @club, 'failed',    -1, 2, @start, @start, @start + interval '20 minutes'),
              (@j3, @club, 'running',   -1, 2, @start, @start, NULL),
              (@j4, @club, 'succeeded', -1, 2, @oud,   @oud,   @oud + interval '10 minutes'),
              (@j5, @andere, 'succeeded', -1, 2, @start, @start, @start + interval '30 minutes')",
            ("j1", Guid.NewGuid()), ("j2", Guid.NewGuid()), ("j3", Guid.NewGuid()), ("j4", Guid.NewGuid()), ("j5", Guid.NewGuid()),
            ("club", Club), ("andere", Andere), ("start", start), ("oud", start.AddDays(-30)));

        try
        {
            var jobs = await Poort().HaalDekkingJobsOpAsync(start.AddDays(-1));

            jobs.Should().HaveCount(2);
            jobs[0].Should().Be(DekkingJobVertaling.Van(start, start.AddMinutes(10), -1, 2, "succeeded"));
            jobs[0].Geslaagd.Should().BeTrue();
            jobs[1].Geslaagd.Should().BeFalse("alleen de status succeeded telt als geslaagd");
            jobs[1].AfgerondOpUtc.Should().Be(start.AddMinutes(20));
        }
        finally
        {
            await ExecAsync(conn, "DELETE FROM public.syncjobs WHERE clubcode = @andere", ("andere", Andere));
        }
    }

    [PostgresFact]
    public async Task HaalClubProgrammaHorizon_IsDeLaatsteThuiswedstrijdVanCompetitieOfBeker()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await TeamAsync(conn, Club, Team);
        await WedstrijdAsync(conn, Club, 9810121, Za1, "10:00", Team, "A", thuis: true);
        await WedstrijdAsync(conn, Club, 9810122, Za2, "10:00", Team, "B", thuis: true, soort: "beker");
        await WedstrijdAsync(conn, Club, 9810123, Za3, "10:00", Team, "C", thuis: true, status: "Afgelast");
        await WedstrijdAsync(conn, Club, 9810124, Za4, "10:00", Team, "D", thuis: false);
        await WedstrijdAsync(conn, Club, 9810125, Za5, "10:00", Team, "E", thuis: true, soort: "Oefenwedstrijd");

        (await Poort().HaalClubProgrammaHorizonAsync()).Should().Be(Za2,
            "afgelaste, uit- en oefenwedstrijden bepalen de horizon niet");
    }

    [PostgresFact]
    public async Task HaalClubProgrammaHorizon_ZonderThuiswedstrijdOfAccommodatie_GeeftNull()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await TeamAsync(conn, Club, Team);
        (await Poort().HaalClubProgrammaHorizonAsync()).Should().BeNull("er is nog geen thuiswedstrijd");

        await WedstrijdAsync(conn, Club, 9810131, Za1, "10:00", Team, "A", thuis: true);
        await ExecAsync(conn, "UPDATE public.appsettings SET accommodatie = '' WHERE clubcode = @club", ("club", Club));
        (await Poort().HaalClubProgrammaHorizonAsync()).Should().BeNull("zonder accommodatie is 'thuis' niet te bepalen: nooit raden");
    }

    [PostgresFact]
    public async Task HaalKalenderOp_GeeftVersieEnDagenEnNullZonderVersie()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await ExecAsync(conn, "DELETE FROM public.knvbkalenderspoordag WHERE seizoen = @s; DELETE FROM public.knvbkalenderversie WHERE seizoen = @s", ("s", Seizoen));
        await ExecAsync(conn, @"
            INSERT INTO public.knvbkalenderversie (seizoen, regio, spoor, status, startdatum, bronversie, gecontroleerdop)
            VALUES (@s, 'Testregio', 'pupillen', 'concept', @start, 'testbron 1', NULL),
                   (@s, 'Testregio', 'junioren-b', 'gecontroleerd', NULL, NULL, @start),
                   (@s, 'Testregio', 'meiden', 'alleen-startdatum', @start, NULL, NULL);
            INSERT INTO public.knvbkalenderspoordag (seizoen, regio, spoor, datum, dagtype, fase) VALUES
                   (@s, 'Testregio', 'pupillen', @d1, 'Competitie', 1),
                   (@s, 'Testregio', 'pupillen', @d2, 'InhaalOfBeker', NULL),
                   (@s, 'Testregio', 'pupillen', @d3, 'NC', NULL),
                   (@s, 'Testregio', 'junioren-b', @d1, 'Vrij', NULL)",
            ("s", Seizoen), ("start", Za1), ("d1", Za1), ("d2", Za2), ("d3", Za3));
        try
        {
            var concept = await Poort().HaalKalenderOpAsync(Seizoen, "Testregio", "pupillen");
            var gecontroleerd = await Poort().HaalKalenderOpAsync(Seizoen, "Testregio", "junioren-b");
            var alleenStart = await Poort().HaalKalenderOpAsync(Seizoen, "Testregio", "meiden");

            concept.Should().NotBeNull();
            concept!.Status.Should().Be(KalenderStatus.Concept);
            concept.Startdatum.Should().Be(Za1);
            concept.Bronversie.Should().Be("testbron 1");
            concept.Dagen.Should().Equal(
                new SpoorDag(Za1, KalenderDagtype.Competitie, 1),
                new SpoorDag(Za2, KalenderDagtype.InhaalOfBeker, null),
                new SpoorDag(Za3, KalenderDagtype.Nacompetitie, null));
            gecontroleerd!.Status.Should().Be(KalenderStatus.Gecontroleerd);
            gecontroleerd.Dagen.Should().ContainSingle().Which.Dagtype.Should().Be(KalenderDagtype.Vrij);
            alleenStart!.Status.Should().Be(KalenderStatus.AlleenStartdatum);
            (await Poort().HaalKalenderOpAsync(Seizoen, "Testregio", "senioren-a")).Should().BeNull("geen versierij = kalender ontbreekt");
            (await Poort().HaalKalenderOpAsync(Seizoen, "Andere regio", "pupillen")).Should().BeNull();
        }
        finally
        {
            await ExecAsync(conn, "DELETE FROM public.knvbkalenderspoordag WHERE seizoen = @s; DELETE FROM public.knvbkalenderversie WHERE seizoen = @s", ("s", Seizoen));
        }
    }

    [PostgresFact]
    public async Task HaalClubInstellingenOp_LeestSpeeldagDoordeweeksEnRegioUitDeClubrij()
    {
        await using var conn = await OpenSchoonAsync(Club, speeldag: "zondag", regio: "West");
        await ExecAsync(conn, "UPDATE public.appsettings SET doordeweekstoegestaan = TRUE WHERE clubcode = @club", ("club", Club));

        (await Poort().HaalClubInstellingenOpAsync()).Should().Be(new RoosterClubInstellingen(DayOfWeek.Sunday, true, "West"));

        await OpenSchoonAsync(Andere);
        (await Poort(Andere).HaalClubInstellingenOpAsync()).Should().Be(
            new RoosterClubInstellingen(DayOfWeek.Saturday, false, null), "de kolomdefaults: zaterdag, geen doordeweekse dagen, geen regio");
    }

    [PostgresFact]
    public async Task ClubinstellingenSpeeldagEnDoordeweeks_WordenViaDeBestaandeInstellingenPutOpgeslagen()
    {
        await using var conn = await OpenSchoonAsync(Club);

        await AdminSettingsFunction.ApplyChangesAsync(conn,
            new Dictionary<string, string?> { ["Speeldag"] = "zondag", ["DoordeweeksToegestaan"] = "1" }, "test", Club, new DateOnly(2099, 1, 1));

        (await Poort().HaalClubInstellingenOpAsync()).Should().Be(new RoosterClubInstellingen(DayOfWeek.Sunday, true, null));
        var act = () => AdminSettingsFunction.ApplyChangesAsync(conn,
            new Dictionary<string, string?> { ["Speeldag"] = "maandag" }, "test", Club, new DateOnly(2099, 1, 1));
        await act.Should().ThrowAsync<PostgresException>("de kolom heeft een check-constraint; de API valideert eerder");
    }

    [PostgresFact]
    public async Task TeamSchedule_SeizoenEindeIsHetEindeVanHetSeizoenWaarinVandaagValt()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await TeamAsync(conn, Club, Team);
        // Een seizoen dat vandaag omvat (tot ver in de toekomst) en een later seizoen: de oude regel pakte het laatste einde.
        await ExecAsync(conn, "DELETE FROM public.clubseason WHERE clubcode = @club", ("club", Club));
        await ExecAsync(conn, @"
            INSERT INTO public.clubseason (clubcode, name, datefrom, dateuntil)
            VALUES (@club, '2000-2100', '2000-07-01', '2100-06-30'), (@club, '2100-2101', '2100-07-01', '2101-06-30')", ("club", Club));

        var rooster = await TeamScheduleService.GetTeamScheduleAsync(ConnectionString, Team, Club);

        rooster!.SeizoenEinde.Should().Be("2100-06-30");
    }

    [PostgresFact]
    public async Task InstellingenGet_GeeftSpeeldagEnDoordeweeksToegestaanTerug()
    {
        await using var conn = await OpenSchoonAsync(Club, speeldag: "zondag");
        await ExecAsync(conn, "UPDATE public.appsettings SET doordeweekstoegestaan = TRUE WHERE clubcode = @club", ("club", Club));
        var azure = Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME");
        var bypass = Environment.GetEnvironmentVariable("LOCAL_AUTH_BYPASS");
        try
        {
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", null);
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", "true");
            var context = new DefaultHttpContext();
            context.Request.Headers["X-Club-Code"] = Club;
            var functie = new Mock<FunctionContext>();
            functie.Setup(c => c.InstanceServices).Returns(new ServiceCollection().AddLogging().BuildServiceProvider());

            var antwoord = await AdminSettingsFunction.Get(context.Request, functie.Object);

            var waarden = antwoord.Should().BeOfType<OkObjectResult>().Which.Value
                .Should().BeAssignableTo<IDictionary<string, object?>>().Which;
            waarden["Speeldag"].Should().Be("zondag");
            waarden["DoordeweeksToegestaan"].Should().Be(true);
        }
        finally
        {
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", azure);
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", bypass);
        }
    }

    [PostgresFact]
    public async Task Snipperdag_IsStandaardNietGebruiktEnWordtPerTeamEnSeizoenOpgeslagen()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var id = await TeamAsync(conn, Club, Team);
        var ander = await TeamAsync(conn, Club, "tc-roosterpoort JO13-2");

        (await Poort().IsSnipperdagGebruiktAsync(id, Seizoen)).Should().BeFalse();

        (await TeamKenmerkRepositoryZet(id, Seizoen, true)).Should().BeTrue();
        (await Poort().IsSnipperdagGebruiktAsync(id, Seizoen)).Should().BeTrue();
        (await Poort().IsSnipperdagGebruiktAsync(id, "2097/2098")).Should().BeFalse("de vlag geldt per seizoen");
        (await Poort().IsSnipperdagGebruiktAsync(ander, Seizoen)).Should().BeFalse("de vlag geldt per team");

        (await TeamKenmerkRepositoryZet(id, Seizoen, false)).Should().BeTrue("een tweede keer wijzigt dezelfde rij (upsert)");
        (await Poort().IsSnipperdagGebruiktAsync(id, Seizoen)).Should().BeFalse();
        (await ScalarAsync<long>(conn, "SELECT COUNT(*) FROM public.teamsnipperdag WHERE clubcode = @club", ("club", Club))).Should().Be(1);
    }

    [PostgresFact]
    public async Task Snipperdag_VoorEenTeamVanEenAndereClub_WordtNietOpgeslagen()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await OpenSchoonAsync(Andere);
        var vreemd = await TeamAsync(conn, Andere, "tc-roosterander JO13-1");

        (await TeamKenmerkRepositoryZet(vreemd, Seizoen, true)).Should().BeFalse();
        (await ScalarAsync<long>(conn, "SELECT COUNT(*) FROM public.teamsnipperdag WHERE teamid = @id", ("id", vreemd))).Should().Be(0);
    }

    [PostgresFact]
    public async Task Kenmerken_ToonCategorieEnSnipperdagvlagEnDeCategorieIsInTeStellen()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var a = await TeamAsync(conn, Club, "tc-roosterpoort JO13-1", "JO13", "A");
        var b = await TeamAsync(conn, Club, "tc-roosterpoort JO13-2");
        await TeamKenmerkRepositoryZet(b, Seizoen, true);

        var kenmerken = await TeamKenmerkRepository.HaalKenmerkenOpAsync(ConnectionString, Club, Seizoen);

        kenmerken.Select(k => (k.TeamId, k.Categorie, k.SnipperdagGebruikt)).Should().Equal((a, "A", false), (b, null, true));
        kenmerken[0].LeeftijdsCategorie.Should().Be("JO13");

        (await TeamKenmerkRepository.ZetCategorieAsync(ConnectionString, Club, b, "B")).Should().BeTrue();
        (await TeamKenmerkRepository.ZetCategorieAsync(ConnectionString, Club, a, null)).Should().BeTrue("leeg = niet ingesteld");
        (await TeamKenmerkRepository.ZetCategorieAsync(ConnectionString, Club, 0, "A")).Should().BeFalse("onbekend team");
        var daarna = await TeamKenmerkRepository.HaalKenmerkenOpAsync(ConnectionString, Club, "");
        // Zonder seizoen is geen snipperdag gebruikt.
        daarna.Select(k => (k.TeamId, k.Categorie, k.SnipperdagGebruikt)).Should().Equal((a, null, false), (b, "B", false));
        (await Poort().ZoekTeamAsync(b, null))!.HandmatigeCategorie.Should().Be("B");
    }

    [PostgresFact]
    public async Task SnipperdagPut_MetSeizoen_SchrijftNaarDatSeizoenEnWeigertOngeldigOfOnbekend()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var id = await TeamAsync(conn, Club, Team);
        await ExecAsync(conn, @"
            INSERT INTO public.clubseason (clubcode, name, datefrom, dateuntil)
            VALUES (@club, '2099-2100', '2099-07-01', '2100-06-30')", ("club", Club));
        var azure = Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME");
        var bypass = Environment.GetEnvironmentVariable("LOCAL_AUTH_BYPASS");
        try
        {
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", null);
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", "true");

            (await PutSnipperdagAsync(id, """{"gebruikt":true,"seizoen":"2099/2100"}""")).Should().Be(200);
            (await PutSnipperdagAsync(id, """{"gebruikt":true,"seizoen":"2050/2051"}""")).Should().Be(400, "een seizoen dat de club niet kent");
            (await PutSnipperdagAsync(id, """{"gebruikt":true,"seizoen":"2099-2100"}""")).Should().Be(400, "alleen de vorm jjjj/jjjj");
            (await PutSnipperdagAsync(id, """{"gebruikt":true,"seizoen":""}""")).Should().Be(200, "leeg = het seizoen waarin vandaag valt (of het eerstvolgende)");
            (await PutSnipperdagAsync(0, """{"gebruikt":true,"seizoen":"2099/2100"}""")).Should().Be(404);
        }
        finally
        {
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", azure);
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", bypass);
        }

        (await Poort().IsSnipperdagGebruiktAsync(id, "2099/2100")).Should().BeTrue("het gevraagde seizoen is geschreven");
        (await Poort().IsSnipperdagGebruiktAsync(id, Seizoen)).Should().BeTrue("leeg koos het eerstvolgende seizoen");
        (await ScalarAsync<long>(conn, "SELECT COUNT(*) FROM public.teamsnipperdag WHERE clubcode = @club", ("club", Club))).Should().Be(2);
    }

    private static async Task<int?> PutSnipperdagAsync(int teamId, string json)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Club-Code"] = Club;
        context.Request.Body = new MemoryStream(bytes);
        context.Request.ContentLength = bytes.Length;
        context.Request.ContentType = "application/json";
        var functie = new Mock<FunctionContext>();
        functie.Setup(c => c.InstanceServices).Returns(new ServiceCollection().AddLogging().BuildServiceProvider());

        var antwoord = await AdminTeamKenmerkenFunction.PutSnipperdag(context.Request, teamId, functie.Object);

        return (antwoord as ObjectResult)?.StatusCode;
    }

    private static Task<bool> TeamKenmerkRepositoryZet(int teamId, string seizoen, bool gebruikt)
        => TeamKenmerkRepository.ZetSnipperdagAsync(ConnectionString, Club, teamId, seizoen, gebruikt);
}
