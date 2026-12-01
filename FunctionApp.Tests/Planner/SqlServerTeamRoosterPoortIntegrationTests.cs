using AwesomeAssertions;
using FunctionApp.Tests.Feedback;
using Microsoft.Extensions.Logging.Abstractions;
using System.Text.Json;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using SportlinkFunction.Planner;
using Xunit;

namespace FunctionApp.Tests.Planner;

/// <summary>
/// De SQL Server-poort van het teamrooster (#2032) tegen een echte database, op een wegwerpclub
/// (<see cref="TeamRoosterSqlOmgeving"/>): team opzoeken, seizoenen, wedstrijden in elke status, dekkingsjobs,
/// kalender, clubinstellingen, snipperdag, programmahorizon, de veldcontrole met en zonder uitgesloten
/// oefenwedstrijd (AC-11, AC-12) en één doorlopende <see cref="TeamRoosterOrkestratie.HaalOpAsync"/>.
/// </summary>
public class SqlServerTeamRoosterPoortIntegrationTests
{
    private static SqlServerTeamRoosterPoort Poort() =>
        new(TeamRoosterSqlOmgeving.ConnectionString, TeamRoosterSqlOmgeving.Club, NullLogger.Instance);

    private static readonly DateOnly SeizoenVan = new(2026, 7, 1);
    private static readonly DateOnly SeizoenTot = new(2027, 6, 30);

    // ── Team zoeken ──

    [SqlServerFact]
    public async Task KalenderRegio_GeldtVoorEenTeamEnSeizoen_EnIsTeWissen()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        const string Seizoen = "2026/2027";
        var id = db.TeamId1;
        var anderId = db.TeamId2;
        Task<bool> Zet(string? regio) => SportlinkFunction.Admin.AdminTeamKenmerkenRepository.ZetRegioAsync(
            TeamRoosterSqlOmgeving.Club, TeamRoosterSqlOmgeving.ConnectionString, id, Seizoen, regio);

        (await Zet("Oost")).Should().BeTrue();
        (await Zet("Oost")).Should().BeTrue();
        (await Poort().HaalTeamRegioOpAsync(id, Seizoen)).Should().Be("Oost");
        (await SportlinkFunction.Admin.AdminTeamKenmerkenRepository.ZetRegioAsync(
            "ALLSTARS", TeamRoosterSqlOmgeving.ConnectionString, id, Seizoen, null)).Should().BeFalse();
        var andereClub = new SqlServerTeamRoosterPoort(TeamRoosterSqlOmgeving.ConnectionString, "ALLSTARS", NullLogger.Instance);
        (await andereClub.HaalTeamRegioOpAsync(id, Seizoen)).Should().BeNull();
        (await Poort().HaalTeamRegioOpAsync(id, Seizoen)).Should().Be("Oost");
        (await Poort().HaalTeamRegioOpAsync(anderId, Seizoen)).Should().BeNull();
        (await Poort().HaalTeamRegioOpAsync(id, "2101/2102")).Should().BeNull();
        (await Zet(null)).Should().BeTrue();
        (await Zet(null)).Should().BeTrue();
        (await Poort().HaalTeamRegioOpAsync(id, Seizoen)).Should().BeNull();
    }

    [SqlServerFact]
    public async Task ZoekTeam_OpId_GeeftTeamMetLeeftijdEnHandmatigeCategorie()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();

        (await Poort().ZoekTeamAsync(db.TeamId1, null)).Should().Be(
            new RoosterTeam(db.TeamId1, TeamRoosterSqlOmgeving.Team1, "JO11", null));
        (await Poort().ZoekTeamAsync(db.TeamId2, null))!.HandmatigeCategorie.Should().Be("A");
    }

    [SqlServerFact]
    public async Task ZoekTeam_OpNaamKnvbNotatieEnAlias_VindtHetzelfdeTeam()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync(@"
            INSERT INTO dbo.TeamAliassen (ClubCode, RuweTekst, RuweTekstGenormaliseerd, TeamId, Bron, Status)
            VALUES (@club, N'Gele Pupillen', N'GELE PUPILLEN', @id, N'CoordinatorCorrectie', N'validated')", ("@id", db.TeamId1));

        foreach (var naam in new[] { TeamRoosterSqlOmgeving.Team1, TeamRoosterSqlOmgeving.Club + " O11-1", "Gele Pupillen" })
            (await Poort().ZoekTeamAsync(null, naam))!.TeamId.Should().Be(db.TeamId1, naam);
    }

    [SqlServerFact]
    public async Task ZoekTeam_OnbekendOfInactief_GeeftNull()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync("UPDATE dbo.Teams SET IsActief = 0 WHERE TeamId = @id", ("@id", db.TeamId2));

        (await Poort().ZoekTeamAsync(null, "Onbekend team")).Should().BeNull();
        (await Poort().ZoekTeamAsync(db.TeamId2, null)).Should().BeNull("een inactief team telt niet mee");
        (await Poort().ZoekTeamAsync(null, null)).Should().BeNull();
        (await Poort().ZoekTeamAsync(-1, null)).Should().BeNull();
    }

    // ── Seizoenen ──

    [SqlServerFact]
    public async Task Seizoenen_HebbenDeNaamJjjjSlashJjjj()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();

        (await Poort().HaalSeizoenenOpAsync()).Should().Equal(
            new SeizoenPeriode("2026/2027", SeizoenVan, SeizoenTot),
            new SeizoenPeriode("2027/2028", new DateOnly(2027, 7, 1), new DateOnly(2028, 6, 30)));
    }

    // ── Wedstrijden ──

    [SqlServerFact]
    public async Task Wedstrijden_ElkeStatusThuisEnUit_PlusZelfGeplandeOefenwedstrijd()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var team = (await Poort().ZoekTeamAsync(db.TeamId1, null))!;

        var wedstrijden = await Poort().HaalWedstrijdenOpAsync(team, SeizoenVan, SeizoenTot);

        wedstrijden.Select(w => w.Wedstrijdcode).Should().Equal(20321L, 20322L, 20323L, 20324L, null);
        var thuis = wedstrijden[0];
        thuis.Should().Be(new RoosterWedstrijd(
            20321, new DateOnly(2026, 10, 3), new TimeOnly(10, 0), ThuisUit.Thuis, "Tegenstander A",
            WedstrijdSoort.Competitie, WedstrijdStatus.Gepland, "Onder 11 (2e fase)", "1e klasse", "01",
            "Veld 1 A", TeamRoosterSqlOmgeving.Accommodatie, "ZROOSTER2032 JO11-1 - Tegenstander A", false));
        var afgelastUit = wedstrijden[1];
        afgelastUit.ThuisUit.Should().Be(ThuisUit.Uit);
        afgelastUit.Status.Should().Be(WedstrijdStatus.Afgelast, "een afgelaste wedstrijd blijft in de lijst");
        afgelastUit.Tegenstander.Should().Be("Tegenstander B");
        wedstrijden[2].Soort.Should().Be(WedstrijdSoort.Beker);
        wedstrijden[2].Status.Should().Be(WedstrijdStatus.Gespeeld);
        wedstrijden[3].Soort.Should().Be(WedstrijdSoort.Oefenwedstrijd);

        var zelfGepland = wedstrijden[4];
        zelfGepland.ZelfGepland.Should().BeTrue();
        zelfGepland.Soort.Should().Be(WedstrijdSoort.Oefenwedstrijd);
        zelfGepland.ThuisUit.Should().Be(ThuisUit.Thuis);
        zelfGepland.Datum.Should().Be(new DateOnly(2026, 10, 31));
        zelfGepland.Aanvang.Should().Be(new TimeOnly(15, 0));
        zelfGepland.Tegenstander.Should().Be("Vriendenteam");
        zelfGepland.Veld.Should().Be("Veld 2");
        wedstrijden.Should().NotContain(w => w.Wedstrijdcode == 20327, "een zacht verwijderde rij telt niet");
        wedstrijden.Should().NotContain(w => w.Tegenstander.Contains("Geannuleerd") || w.Tegenstander.Contains("Vervallen"));
    }

    [SqlServerFact]
    public async Task Wedstrijden_DatumbereikIsInclusiefEnBeperktTotHetSeizoen()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var team = (await Poort().ZoekTeamAsync(db.TeamId1, null))!;

        (await Poort().HaalWedstrijdenOpAsync(team, new DateOnly(2026, 10, 10), new DateOnly(2026, 10, 24)))
            .Select(w => w.Wedstrijdcode).Should().Equal(20322L, 20323L, 20324L);
        (await Poort().HaalWedstrijdenOpAsync(team, new DateOnly(2027, 7, 1), new DateOnly(2028, 6, 30)))
            .Select(w => w.Wedstrijdcode).Should().Equal(20325L);
    }

    // ── Dekking, kalender, instellingen, snipperdag, horizon ──

    [SqlServerFact]
    public async Task DekkingJobs_AlleenAfgerondeJobsSindsHetMoment_MetVertaaldBereik()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        var start = new DateTimeOffset(2026, 11, 30, 5, 0, 0, TimeSpan.Zero);
        await db.ExecAsync(@"
            INSERT INTO dbo.SyncJobs (Id, ClubCode, Status, WeekOffsetFrom, WeekOffsetTo, StartedAt, CompletedAt) VALUES
                (NEWID(), @club, N'succeeded', -1, 2, '2026-11-30T05:00:00', '2026-11-30T05:30:00'),
                (NEWID(), @club, N'partial',   -1, 2, '2026-11-30T06:00:00', '2026-11-30T06:10:00'),
                (NEWID(), @club, N'succeeded', -1, 2, '2026-10-01T05:00:00', '2026-10-01T05:30:00'),
                (NEWID(), @club, N'running',   -1, 2, '2026-11-30T07:00:00', NULL)");

        var jobs = await Poort().HaalDekkingJobsOpAsync(new DateTimeOffset(2026, 11, 16, 0, 0, 0, TimeSpan.Zero));

        jobs.Should().HaveCount(2, "de oude en de nog lopende job tellen niet");
        jobs.Should().Contain(DekkingJobVertaling.Van(start, start.AddMinutes(30), -1, 2, "succeeded"));
        jobs.Should().Contain(DekkingJobVertaling.Van(start.AddHours(1), start.AddHours(1).AddMinutes(10), -1, 2, "partial"));
        jobs.Count(j => j.Geslaagd).Should().Be(1);
    }

    [SqlServerFact]
    public async Task Kalender_MetVersieEnDagen_ZonderVersieNull()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync(@"
            INSERT INTO dbo.KnvbKalenderVersie (Seizoen, Regio, Spoor, Status, Startdatum, Bronversie, GecontroleerdOp) VALUES
                ('2026/2027', 'West', 'ztest-spoor', 'gecontroleerd', '2026-08-29', 'testbron', '2026-09-01'),
                ('2026/2027', 'West', 'ztest-concept', 'concept', NULL, NULL, NULL),
                ('2026/2027', 'West', 'ztest-start', 'alleen-startdatum', '2026-08-29', NULL, NULL);
            INSERT INTO dbo.KnvbKalenderSpoorDag (Seizoen, Regio, Spoor, Datum, DagType, Fase) VALUES
                ('2026/2027', 'West', 'ztest-spoor', '2026-09-05', 'Competitie', 1),
                ('2026/2027', 'West', 'ztest-spoor', '2026-09-12', 'InhaalOfBeker', NULL),
                ('2026/2027', 'West', 'ztest-spoor', '2026-09-19', 'NC', NULL),
                ('2026/2027', 'West', 'ztest-spoor', '2026-09-26', 'Vrij', NULL),
                ('2026/2027', 'West', 'ztest-spoor', '2026-10-03', 'Beker', NULL),
                ('2026/2027', 'West', 'ztest-spoor', '2026-10-10', 'Inhaal', 2)");

        var kalender = await Poort().HaalKalenderOpAsync("2026/2027", "West", "ztest-spoor");

        kalender.Should().NotBeNull();
        kalender!.Status.Should().Be(KalenderStatus.Gecontroleerd);
        kalender.Startdatum.Should().Be(new DateOnly(2026, 8, 29));
        kalender.Bronversie.Should().Be("testbron");
        kalender.Dagen.Should().Equal(
            new SpoorDag(new DateOnly(2026, 9, 5), KalenderDagtype.Competitie, 1),
            new SpoorDag(new DateOnly(2026, 9, 12), KalenderDagtype.InhaalOfBeker, null),
            new SpoorDag(new DateOnly(2026, 9, 19), KalenderDagtype.Nacompetitie, null),
            new SpoorDag(new DateOnly(2026, 9, 26), KalenderDagtype.Vrij, null),
            new SpoorDag(new DateOnly(2026, 10, 3), KalenderDagtype.Beker, null),
            new SpoorDag(new DateOnly(2026, 10, 10), KalenderDagtype.Inhaal, 2));
        (await Poort().HaalKalenderOpAsync("2026/2027", "West", "ztest-concept"))!.Status.Should().Be(KalenderStatus.Concept);
        (await Poort().HaalKalenderOpAsync("2026/2027", "West", "ztest-start"))!.Status.Should().Be(KalenderStatus.AlleenStartdatum);
        (await Poort().HaalKalenderOpAsync("2026/2027", "West", "ztest-bestaat-niet")).Should().BeNull();
        (await Poort().HaalKalenderOpAsync("2026/2027", "Oost", "ztest-spoor")).Should().BeNull();
    }

    [SqlServerFact]
    public async Task ClubInstellingen_LezenSpeeldagDoordeweeksEnRegio()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);

        (await Poort().HaalClubInstellingenOpAsync()).Should().Be(new RoosterClubInstellingen(DayOfWeek.Saturday, false, "West"));

        await db.ExecAsync("UPDATE dbo.AppSettings SET Speeldag = 'zondag', DoordeweeksToegestaan = 1, KnvbStandaardRegio = NULL WHERE ClubCode = @club");
        (await Poort().HaalClubInstellingenOpAsync()).Should().Be(new RoosterClubInstellingen(DayOfWeek.Sunday, true, null));
    }

    [SqlServerFact]
    public async Task Snipperdag_StandaardNietGebruiktEnPerSeizoen()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        (await Poort().IsSnipperdagGebruiktAsync(db.TeamId1, "2026/2027")).Should().BeFalse();

        await db.ExecAsync("INSERT INTO dbo.TeamSnipperdag (ClubCode, TeamId, Seizoen, Gebruikt) VALUES (@club, @id, '2026/2027', 1)", ("@id", db.TeamId1));

        (await Poort().IsSnipperdagGebruiktAsync(db.TeamId1, "2026/2027")).Should().BeTrue();
        (await Poort().IsSnipperdagGebruiktAsync(db.TeamId1, "2027/2028")).Should().BeFalse("de vlag geldt per seizoen");
        (await Poort().IsSnipperdagGebruiktAsync(db.TeamId2, "2026/2027")).Should().BeFalse("de vlag geldt per team");
    }

    [SqlServerFact]
    public async Task Horizon_LaatsteThuiswedstrijdZonderOefenAfgelastOfUit()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();

        // 2027-08-15 is de laatste reguliere thuiswedstrijd; daarna staan alleen een oefenwedstrijd,
        // een afgelaste thuiswedstrijd en een uitwedstrijd bij een andere accommodatie.
        (await Poort().HaalClubProgrammaHorizonAsync()).Should().Be(new DateOnly(2027, 8, 15));

        await db.ExecAsync("DELETE FROM his.matches WHERE ClubCode = @club");
        (await Poort().HaalClubProgrammaHorizonAsync()).Should().BeNull("zonder thuiswedstrijd is er geen horizon");
    }

    // ── Veldcontrole: bestaande check, met en zonder uitgesloten oefenwedstrijd ──

    private static readonly DateOnly VeldDag = new(2099, 3, 7);

    private static VeldControleVraag Vraag(RoosterWedstrijd? uitsluiten) =>
        new(VeldDag, TeamRoosterSqlOmgeving.Team1, "JO11", new TimeOnly(10, 0), null, uitsluiten);

    private static RoosterWedstrijd Oefen(long? code, string veld = "Veld 1", string tegenstander = "Vriendenteam") =>
        new(code, VeldDag, new TimeOnly(10, 0), ThuisUit.Thuis, tegenstander, WedstrijdSoort.Oefenwedstrijd,
            WedstrijdStatus.Gepland, null, null, null, veld, null,
            $"{TeamRoosterSqlOmgeving.Team1} - {tegenstander}", code is null);

    private static async Task ZetVeldDagAsync(TeamRoosterSqlOmgeving db, bool metCodeOefenwedstrijd, bool tweedeBoeking)
    {
        await db.ExecAsync(@"
            INSERT INTO dbo.VeldBeschikbaarheid (VeldNummer, DagVanWeek, BeschikbaarVanaf, BeschikbaarTot, GebruikZonsondergang, ClubCode)
            VALUES (@v1, 6, '09:00', '11:00', 0, @club)", ("@v1", TeamRoosterSqlOmgeving.Veld1));
        if (metCodeOefenwedstrijd)
            await db.WedstrijdAsync(20990, "2099-03-07", "10:00", TeamRoosterSqlOmgeving.Team1, "Vriendenteam",
                TeamRoosterSqlOmgeving.Team1, "Oefenwedstrijd", "Te spelen", "Veld 1 A");
        else
            await db.ExecAsync(@"
                INSERT INTO planner.GeplandeWedstrijden (Datum, AanvangsTijd, EindTijd, VeldNummer, LeeftijdsCategorie, TeamNaam, Tegenstander, WedstrijdDuurMinuten, Status, IsVervallen, ClubCode)
                VALUES ('2099-03-07', '10:00', '11:00', @v1, N'JO11', @team1, N'Vriendenteam', 60, N'Bevestigd', 0, @club)",
                ("@v1", TeamRoosterSqlOmgeving.Veld1), ("@team1", TeamRoosterSqlOmgeving.Team1));
        if (tweedeBoeking)
            await db.WedstrijdAsync(20991, "2099-03-07", "10:00", TeamRoosterSqlOmgeving.Team2, "Andere tegenstander",
                TeamRoosterSqlOmgeving.Team2, "regulier", "Te spelen", "Veld 1 A", competitie: "Onder 12 (2e fase)");
    }

    [SqlServerFact]
    public async Task Veldcheck_ZonderUitsluiting_EigenOefenwedstrijdIsTeamconflict_EnAntwoordIsOngewijzigd()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await ZetVeldDagAsync(db, metCodeOefenwedstrijd: true, tweedeBoeking: false);

        var viaPoort = await Poort().ControleerVeldAsync(Vraag(null));
        var rechtstreeks = await AvailabilityService.CheckAvailabilityAsync(
            new CheckAvailabilityRequest
            {
                Datum = "2099-03-07", AanvangsTijd = "10:00", LeeftijdsCategorie = "JO11", TeamNaam = TeamRoosterSqlOmgeving.Team1
            }, NullLogger.Instance, TeamRoosterSqlOmgeving.Club);

        viaPoort.HeeftTeamConflict.Should().BeTrue("zonder uitsluiting telt de oefenwedstrijd als wedstrijd van het team");
        JsonSerializer.Serialize<object>(viaPoort).Should().Be(JsonSerializer.Serialize<object>(rechtstreeks), "AC-12: standaardgedrag ongewijzigd");
    }

    [SqlServerFact]
    public async Task Veldcheck_OefenwedstrijdMetCode_WordtUitgeslotenUitTeamconflictEnBezetting()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await ZetVeldDagAsync(db, metCodeOefenwedstrijd: true, tweedeBoeking: false);

        var antwoord = await Poort().ControleerVeldAsync(Vraag(Oefen(20990)));

        antwoord.HeeftTeamConflict.Should().BeFalse();
        antwoord.Beschikbaar.Should().BeTrue("zonder de oefenwedstrijd is veld 1 om 10:00 vrij");
        antwoord.Toewijzing!.VeldNaam.Should().Be("Veld 1");
        antwoord.Toewijzing.AanvangsTijd.Should().Be("10:00");
    }

    [SqlServerFact]
    public async Task Veldcheck_ZelfGeplandeOefenwedstrijd_WordtOpVeldTijdEnTegenstanderUitgesloten()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await ZetVeldDagAsync(db, metCodeOefenwedstrijd: false, tweedeBoeking: false);

        (await Poort().ControleerVeldAsync(Vraag(null))).HeeftTeamConflict.Should().BeTrue();
        var antwoord = await Poort().ControleerVeldAsync(Vraag(Oefen(null)));

        antwoord.HeeftTeamConflict.Should().BeFalse();
        antwoord.Beschikbaar.Should().BeTrue();
        antwoord.Toewijzing!.AanvangsTijd.Should().Be("10:00");
    }

    [SqlServerFact]
    public async Task Veldcheck_UitsluitingOpAndereTegenstander_SluitNietsUit()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await ZetVeldDagAsync(db, metCodeOefenwedstrijd: false, tweedeBoeking: false);

        var antwoord = await Poort().ControleerVeldAsync(Vraag(Oefen(null, tegenstander: "Een ander team")));

        antwoord.HeeftTeamConflict.Should().BeTrue("de sleutel (veld, tijd, tegenstander) wijst een andere wedstrijd aan");
    }

    [SqlServerFact]
    public async Task Veldcheck_TweedeBoekingOpHetzelfdeVeld_TeltNogSteedsMee()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        await ZetVeldDagAsync(db, metCodeOefenwedstrijd: true, tweedeBoeking: true);

        var antwoord = await Poort().ControleerVeldAsync(Vraag(Oefen(20990)));

        antwoord.HeeftTeamConflict.Should().BeFalse("de oefenwedstrijd zelf is uitgesloten");
        antwoord.Beschikbaar.Should().BeFalse("de tweede boeking houdt veld 1 om 10:00 bezet");
        antwoord.Toewijzing.Should().BeNull();
    }

    // ── Eén doorlopende aanroep ──

    [SqlServerFact]
    public async Task HaalOp_MetEchtePoort_BouwtHetRoosterVoorHetTeam()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync();
        await db.ExecAsync(@"
            INSERT INTO dbo.TeamSnipperdag (ClubCode, TeamId, Seizoen, Gebruikt) VALUES (@club, @id, '2026/2027', 1)", ("@id", db.TeamId1));

        var uitkomst = await TeamRoosterOrkestratie.HaalOpAsync(
            Poort(), new TeamRoosterVraag(db.TeamId1, null, 20322, VeldAantal: 1),
            new DateOnly(2026, 10, 1), new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero));

        uitkomst.Soort.Should().Be(TeamRoosterUitkomstSoort.Gevonden);
        var resultaat = uitkomst.Resultaat!;
        resultaat.Team.Should().Be(TeamRoosterSqlOmgeving.Team1);
        resultaat.TeamId.Should().Be(db.TeamId1);
        resultaat.Seizoen.Naam.Should().Be("2026/2027");
        resultaat.GekozenWedstrijd!.Wedstrijdcode.Should().Be(20322);
        resultaat.Situatie.Should().Be(Situatie.Inhalen, "de gekozen wedstrijd is afgelast");
        resultaat.Snipperdag.Should().NotBeNull();
        resultaat.Snipperdag!.Gebruikt.Should().BeTrue();
        resultaat.Dagen.Should().Contain(d => d.Datum == new DateOnly(2026, 10, 3) && d.Status == DagStatus.Bezet
            && d.Wedstrijden.Any(w => w.Wedstrijdcode == 20321));
        resultaat.AfgelastZonderNieuweDatum.Should().Contain(w => w.Wedstrijdcode == 20322);

        var response = TeamRoosterResponseMapping.Van(resultaat);
        response.Team.Should().Be(TeamRoosterSqlOmgeving.Team1);
        response.Speeldag.Should().Be("zaterdag");
        response.Categorie.Should().Be("B");
        response.CategorieIsStandaard.Should().BeTrue();

        (await TeamRoosterOrkestratie.HaalOpAsync(Poort(), new TeamRoosterVraag(null, "Onbekend team"),
            new DateOnly(2026, 10, 1), DateTimeOffset.UnixEpoch)).Soort.Should().Be(TeamRoosterUitkomstSoort.TeamNietGevonden);
    }
}
