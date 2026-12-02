using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Orkestratie van het teamrooster (#2032) met een poort die alle aanroepen onthoudt; vaste datums.</summary>
public class TeamRoosterOrkestratieTests
{
    private static readonly DateOnly Jan23 = D("2027-01-23");
    private static readonly DateOnly Jan30 = D("2027-01-30");

    private static FakeTeamRoosterPoort Poort() => new() { Wedstrijden = Programma() };

    private static Task<TeamRoosterUitkomst> Haal(FakeTeamRoosterPoort poort, TeamRoosterVraag? vraag = null) =>
        TeamRoosterOrkestratie.HaalOpAsync(poort, vraag ?? Vraag(), Vandaag, Nu);

    private static RoosterDag Dag(TeamRoosterUitkomst u, DateOnly d) => u.Resultaat!.Dagen.Single(x => x.Datum == d);

    [Fact]
    public async Task Ac09_BezetteDagVeroorzaaktNooitEenVeldcheck()
    {
        var poort = Poort();

        var u = await Haal(poort, Vraag(aantal: 12));

        var bezet = u.Resultaat!.Dagen.Where(d => d.Status == DagStatus.Bezet).Select(d => d.Datum).ToList();
        bezet.Should().Contain([D("2026-12-12"), D("2027-01-16")]);
        poort.VeldVragen.Should().NotBeEmpty();
        poort.VeldVragen.Select(v => v.Datum).Should().NotIntersectWith(bezet);
        poort.VeldVragen.Select(v => Dag(u, v.Datum).Status).Should().OnlyContain(s => s == DagStatus.Vrij);
    }

    [Fact]
    public async Task Ac10_GebruikelijkeTijdVolMaarLaterSlot_WordtVoorstelbareRijMetLatereTijd()
    {
        var poort = Poort();
        poort.Veld = _ => FakeAntwoord.LaterSlot("12:30");

        var u = await Haal(poort, Vraag(vanaf: Jan23, aantal: 1));

        var dag = Dag(u, Jan23);
        dag.Voorstelbaar.Should().BeTrue();
        dag.Veld!.Oordeel.Should().Be(VeldOordeel.Slot);
        dag.Veld.Slot!.Aanvang.Should().Be(new TimeOnly(12, 30));
        dag.Veld.Slot.AfwijkendVanGebruikelijk.Should().BeTrue();
        poort.VeldVragen.Single().GewensteAanvang.Should().Be(new TimeOnly(10, 0), "de aanvang van de gekozen wedstrijd");
    }

    [Fact]
    public async Task Ac11_RijMetOefenwedstrijd_GeeftDeOefenwedstrijdDoorAlsUitsluiting()
    {
        var poort = Poort();
        var oefen = Wedstrijd(Jan23, 200, WedstrijdSoort.Oefenwedstrijd);
        poort.Wedstrijden.Add(oefen);

        var u = await Haal(poort, Vraag(vanaf: Jan23, aantal: 1));

        poort.VeldVragen.Single().UitTeSluitenOefenwedstrijd.Should().Be(oefen);
        var dag = Dag(u, Jan23);
        dag.Oefenwedstrijd.Should().NotBeNull();
        dag.Veld!.MogelijkAlsOefenwedstrijdWijkt.Should().BeTrue();
        dag.Voorstelbaar.Should().BeTrue();
    }

    [Fact]
    public async Task Ac11_RijZonderOefenwedstrijd_SluitNietsUit()
    {
        var poort = Poort();

        var u = await Haal(poort, Vraag(vanaf: Jan23, aantal: 1));

        poort.VeldVragen.Single().UitTeSluitenOefenwedstrijd.Should().BeNull();
        Dag(u, Jan23).Veld!.MogelijkAlsOefenwedstrijdWijkt.Should().BeFalse();
    }

    [Fact]
    public async Task Ac13_DatumZonderGeslaagdeJob_IsNietGedektNietVoorstelbaarEnKrijgtGeenVeldcheck()
    {
        var poort = Poort();
        poort.Jobs = [new DekkingJob(Seizoen.Van, D("2027-01-22"), true, Nu.AddHours(-2)), new DekkingJob(Jan23, Jan30, false, Nu.AddHours(-1))];

        var u = await Haal(poort, Vraag(vanaf: Jan23, aantal: 4));

        var dag = Dag(u, Jan23);
        dag.Status.Should().Be(DagStatus.ProgrammaOnbekend);
        dag.Voorstelbaar.Should().BeFalse();
        poort.VeldVragen.Select(v => v.Datum).Should().NotContain([Jan23, Jan30]);
    }

    [Fact]
    public async Task Ac13_GedektedagNaDeClubHorizon_IsVoorlopigEnNietVoorstelbaar()
    {
        var poort = Poort();
        poort.Horizon = Jan23;

        var u = await Haal(poort, Vraag(vanaf: Jan23, aantal: 2));

        Dag(u, Jan23).Veld!.Oordeel.Should().Be(VeldOordeel.Slot);
        Dag(u, Jan23).Voorstelbaar.Should().BeTrue("de horizon zelf telt nog mee");
        Dag(u, Jan30).Veld!.Oordeel.Should().Be(VeldOordeel.Voorlopig);
        Dag(u, Jan30).Voorstelbaar.Should().BeFalse();
        poort.HorizonVragen.Should().Be(1);
    }

    [Fact]
    public async Task Ac13_ZonderClubProgramma_IsVeldVoorlopig()
    {
        var poort = Poort();
        poort.Horizon = null;

        var u = await Haal(poort, Vraag(vanaf: Jan23, aantal: 1));

        Dag(u, Jan23).Veld!.Oordeel.Should().Be(VeldOordeel.Voorlopig);
        Dag(u, Jan23).Voorstelbaar.Should().BeFalse();
    }

    [Fact]
    public async Task Ac13_JobOuderDan48Uur_DektNiet()
    {
        var poort = Poort();
        poort.Jobs = [new DekkingJob(Seizoen.Van, Seizoen.TotEnMet, true, Nu.AddHours(-49))];

        var u = await Haal(poort);

        u.Resultaat!.Dagen.Where(d => d.Status == DagStatus.Vrij).Should().BeEmpty();
        poort.VeldVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task Portie_StandaardAchtDatumsInRastervolgorde()
    {
        var poort = Poort();

        var u = await Haal(poort);

        poort.VeldVragen.Should().HaveCount(8);
        poort.VeldVragen.Select(v => v.Datum).Should().BeInAscendingOrder();
        u.Resultaat!.VeldNogTeControleren.Should().NotBeEmpty("de rest komt op verzoek");
    }

    [Fact]
    public async Task Portie_VeldVanafEnAantalBeperkenDeControles()
    {
        var poort = Poort();

        await Haal(poort, Vraag(vanaf: Jan23, aantal: 2));

        poort.VeldVragen.Select(v => v.Datum).Should().Equal(Jan23, Jan30);
    }

    [Theory]
    [InlineData(50, 12)]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    public async Task Portie_AantalWordtBegrensdTot1Tot12(int gevraagd, int verwacht)
    {
        var poort = Poort();

        await Haal(poort, Vraag(aantal: gevraagd));

        poort.VeldVragen.Should().HaveCount(verwacht);
    }

    [Fact]
    public async Task ZonderGekozenWedstrijd_GeenVeldchecks()
    {
        var poort = Poort();

        var u = await Haal(poort, Vraag(code: null));

        poort.VeldVragen.Should().BeEmpty();
        u.Resultaat!.GekozenWedstrijd.Should().BeNull();
    }

    [Fact]
    public async Task UitwedstrijdAlsGekozenWedstrijd_GeenVeldchecks()
    {
        var poort = Poort();
        poort.Wedstrijden[1] = Wedstrijd(Gekozen, GekozenCode, thuisUit: ThuisUit.Uit);

        var u = await Haal(poort);

        poort.VeldVragen.Should().BeEmpty();
        Dag(u, Jan23).Veld!.Oordeel.Should().Be(VeldOordeel.Uitwedstrijd);
    }

    [Fact]
    public async Task DoordeweekseRij_KrijgtGeenAanvangEnDagdeelAvond()
    {
        var poort = Poort();
        poort.Instellingen = new RoosterClubInstellingen(DayOfWeek.Saturday, true, "West");

        var u = await Haal(poort, Vraag(aantal: 12));

        var doordeweeks = poort.VeldVragen.Where(v => v.Datum.DayOfWeek != DayOfWeek.Saturday).ToList();
        poort.VeldVragen.Should().Contain(v => v.Datum.DayOfWeek == DayOfWeek.Saturday && v.GewensteAanvang == new TimeOnly(10, 0) && v.Dagdeel == null);
        doordeweeks.Should().OnlyContain(v => v.GewensteAanvang == null && v.Dagdeel == "avond");
        u.Resultaat!.Dagen.Where(d => d.Doordeweeks).Should().OnlyContain(d => d.Status != DagStatus.Bezet || d.Veld == null);
    }

    [Fact]
    public async Task Ac02_SeizoenVolgtDeGekozenWedstrijdBijTweeSeizoenen()
    {
        var poort = Poort();
        var volgend = new SeizoenPeriode("2027/2028", D("2027-07-01"), D("2028-06-30"));
        poort.Seizoenen = [Seizoen, volgend];
        poort.Wedstrijden.Add(Wedstrijd(D("2027-08-28"), 300));

        var metCode = await Haal(poort, Vraag(code: 300));
        var zonderCode = await Haal(poort, Vraag(code: null));

        metCode.Resultaat!.Seizoen.Should().Be(volgend);
        metCode.Resultaat.GekozenWedstrijd!.Wedstrijdcode.Should().Be(300);
        metCode.Resultaat.Dagen.Should().OnlyContain(d => d.Datum <= volgend.TotEnMet);
        poort.KalenderVragen.Should().Contain(k => k.Seizoen == "2027/2028");
        zonderCode.Resultaat!.Seizoen.Should().Be(Seizoen);
        zonderCode.Resultaat.Dagen.Should().OnlyContain(d => d.Datum <= Seizoen.TotEnMet);
    }

    [Fact]
    public async Task ZonderWedstrijdcode_ValtVandaagTussenTweeSeizoenen_DanHetAankomende()
    {
        var poort = Poort();
        poort.Seizoenen = [Seizoen with { TotEnMet = D("2027-06-20") }, new SeizoenPeriode("2027/2028", D("2027-07-01"), D("2028-06-30"))];

        var u = await TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(code: null), D("2027-06-25"), Nu);

        u.Resultaat!.Seizoen.Naam.Should().Be("2027/2028");
    }

    [Fact]
    public async Task TeamNietGevonden_GeeftApartUitkomstZonderVerdereAanroepen()
    {
        var poort = Poort();
        poort.Team = null;

        var u = await Haal(poort);

        u.Soort.Should().Be(TeamRoosterUitkomstSoort.TeamNietGevonden);
        u.Resultaat.Should().BeNull();
        poort.Aanroepen.Should().Equal(nameof(ITeamRoosterPoort.ZoekTeamAsync));
    }

    [Fact]
    public async Task GeenSeizoen_GeeftApartUitkomst()
    {
        var poort = Poort();
        poort.Seizoenen = [];

        var u = await Haal(poort);

        u.Soort.Should().Be(TeamRoosterUitkomstSoort.GeenSeizoen);
        u.Resultaat.Should().BeNull();
    }

    [Fact]
    public async Task OnbekendeWedstrijdcode_GeeftRoosterMetMeldingEnZonderVeldchecks()
    {
        var poort = Poort();

        var u = await Haal(poort, Vraag(code: 999));

        u.Soort.Should().Be(TeamRoosterUitkomstSoort.Gevonden);
        u.Resultaat!.GekozenWedstrijd.Should().BeNull();
        u.Resultaat.Melding.Should().Contain("niet gevonden");
        poort.VeldVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task JobsWordenOpgevraagdVanafVeertienDagenGeleden()
    {
        var poort = Poort();

        await Haal(poort);

        poort.JobVragen.Should().Equal(Nu.AddDays(-14));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task GeenRegio_GeenKalenderopvraag(string? clubRegio)
    {
        var poort = Poort();
        poort.Instellingen = new RoosterClubInstellingen(DayOfWeek.Saturday, false, clubRegio);

        var u = await Haal(poort);

        poort.KalenderVragen.Should().BeEmpty();
        u.Resultaat!.KalenderStatus.Should().Be(KalenderStatus.Ontbreekt);
        u.Resultaat.Regio.Should().BeNull();
        u.Resultaat.Dagen.Should().OnlyContain(d => !d.Voorstelbaar);
    }

    [Fact]
    public async Task SpoorZonderBepaling_GeenKalenderopvraag()
    {
        var poort = Poort();
        poort.Team = new RoosterTeam(7, "ALLSTARS 1", null, null);
        poort.Wedstrijden = [Wedstrijd(D("2026-12-12"), 1, competitie: "Beloften", klasse: null)];

        await Haal(poort, Vraag(code: null));

        poort.KalenderVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task SnipperdagGebruiktEnSpeeldagKomenUitDePoort()
    {
        var poort = Poort();
        poort.SnipperdagGebruikt = true;
        poort.Instellingen = new RoosterClubInstellingen(DayOfWeek.Sunday, false, "West");

        var u = await Haal(poort, Vraag(code: null));

        u.Resultaat!.Speeldag.Should().Be(DayOfWeek.Sunday);
        u.Resultaat.Dagen.Should().OnlyContain(d => d.Datum.DayOfWeek == DayOfWeek.Sunday);
    }

    [Fact]
    public async Task Categorie_StandaardAlsErGeenMarkeringIs()
    {
        var u = await Haal(Poort());

        u.Resultaat!.Categorie.Should().Be(TeamCategorie.B);
        u.Resultaat.CategorieIsStandaard.Should().BeTrue();
        u.Resultaat.CategorieBron.Should().Be(CategorieBron.Standaard);
        u.Resultaat.Spoor.Should().Be("senioren-b");
    }

    [Fact]
    public async Task Categorie_ACatMarkeringBijLeegVeld_BlijftBStandaardMetHint()
    {
        var poort = Poort();
        poort.Team = new RoosterTeam(7, "ALLSTARS JO19-1", "Onder 19", null);
        poort.Wedstrijden[1] = Wedstrijd(Gekozen, GekozenCode, competitie: "Onder 19 (2e fase A-cat)", klasse: "Hoofdklasse");

        var u = await Haal(poort);

        u.Resultaat!.Categorie.Should().Be(TeamCategorie.B);
        u.Resultaat.CategorieIsStandaard.Should().BeTrue();
        u.Resultaat.CategorieBron.Should().Be(CategorieBron.Standaard);
        u.Resultaat.SportlinkMeldtCategorieA.Should().BeTrue();
        u.Resultaat.Spoor.Should().Be("junioren-b");
        poort.KalenderVragen.Should().Contain(("2026/2027", "West", "junioren-b"));
    }

    [Fact]
    public async Task Categorie_ZonderMarkering_GeenHint()
    {
        var u = await Haal(Poort());

        u.Resultaat!.SportlinkMeldtCategorieA.Should().BeFalse();
    }

    [Fact]
    public async Task Categorie_HandmatigeWaardeWintVanDeMarkering()
    {
        var poort = Poort();
        poort.Team = new RoosterTeam(7, "ALLSTARS JO19-1", "Onder 19", "B");
        poort.Wedstrijden[1] = Wedstrijd(Gekozen, GekozenCode, competitie: "Onder 19 (2e fase A-cat)", klasse: "Hoofdklasse");

        var u = await Haal(poort);

        u.Resultaat!.Categorie.Should().Be(TeamCategorie.B);
        u.Resultaat.CategorieBron.Should().Be(CategorieBron.Handmatig);
        u.Resultaat.CategorieIsStandaard.Should().BeFalse();
        u.Resultaat.SportlinkMeldtCategorieA.Should().BeFalse("een handmatige waarde wint; er is niets te melden");
    }

    [Fact]
    public async Task Categorie_ZonderGekozenWedstrijdTeltDeEerstvolgendeCompetitiewedstrijd()
    {
        var poort = Poort();
        poort.Team = new RoosterTeam(7, "ALLSTARS JO19-1", "Onder 19", null);
        poort.Wedstrijden =
        [
            Wedstrijd(D("2026-11-21"), 1, status: WedstrijdStatus.Gespeeld, competitie: "Onder 19 (1e fase)"),
            Wedstrijd(D("2026-12-12"), 2, competitie: "Onder 19 (2e fase A-cat)"),
        ];

        var u = await Haal(poort, Vraag(code: null));

        u.Resultaat!.CategorieBron.Should().Be(CategorieBron.Standaard);
        u.Resultaat.SportlinkMeldtCategorieA.Should().BeTrue();
    }

    [Fact]
    public async Task Categorie_ZonderToekomstigeWedstrijdTeltDeMeestRecenteCompetitiewedstrijd()
    {
        var poort = Poort();
        poort.Team = new RoosterTeam(7, "ALLSTARS JO19-1", "Onder 19", null);
        poort.Wedstrijden =
        [
            Wedstrijd(D("2026-10-10"), 1, status: WedstrijdStatus.Gespeeld, competitie: "Onder 19 (1e fase)"),
            Wedstrijd(D("2026-11-21"), 2, status: WedstrijdStatus.Gespeeld, competitie: "Onder 19 (2e fase A-cat)"),
        ];

        var u = await Haal(poort, Vraag(code: null));

        u.Resultaat!.Categorie.Should().Be(TeamCategorie.B);
        u.Resultaat.SportlinkMeldtCategorieA.Should().BeTrue("de meest recente competitiewedstrijd draagt de markering");
    }

    [Fact]
    public async Task Ac23_ConceptKalender_KnvbIsOnbekendEnNietsIsVoorstelbaar()
    {
        var poort = Poort();
        poort.Kalender = (_, _, spoor) => Kalender(spoor, KalenderStatus.Concept);

        var u = await Haal(poort, Vraag(aantal: 12));

        u.Resultaat!.KalenderStatus.Should().Be(KalenderStatus.Concept);
        var gecontroleerd = u.Resultaat.Dagen.Where(d => d.Knvb is not null).ToList();
        gecontroleerd.Should().NotBeEmpty();
        gecontroleerd.Should().OnlyContain(d => d.Knvb!.Oordeel == DatumOordeel.Onbekend && !d.Voorstelbaar);

        // Rechtstreeks verzenden: geen voorstellen. In reviewmodus telt de conceptkalender wel (#2045, zie HerplanRoosterConceptKalenderTests).
        var voorstellen = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(poort, Vraag(), Vandaag, Nu, 3, 20, true);
        voorstellen.Voorstellen.Should().BeEmpty();
        var review = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(poort, Vraag(), Vandaag, Nu, 3, 20, false);
        review.Voorstellen.Should().NotBeEmpty().And.HaveCountLessThanOrEqualTo(3);
        review.ConceptKalenderGebruikt.Should().BeTrue();
    }

    [Fact]
    public async Task Rooster_MetGecontroleerdeKalenderHeeftVoorstelbareDagen()
    {
        var u = await Haal(Poort(), Vraag(vanaf: Jan23, aantal: 2));

        Dag(u, Jan23).Voorstelbaar.Should().BeTrue();
        Dag(u, Jan23).Rang.Should().Be(1);
        Dag(u, Jan30).Rang.Should().Be(2);
    }
}
