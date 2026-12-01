using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Voorstellen voor het e-mailantwoord (#2032): stoppen bij het maximum, het checkplafond en rechtstreeks verzenden.</summary>
public class TeamRoosterVoorstellenTests
{
    private static readonly DateOnly Jan23 = D("2027-01-23");
    private static readonly DateOnly Jan30 = D("2027-01-30");

    private static FakeTeamRoosterPoort Poort() => new() { Wedstrijden = Programma() };

    private static Task<TeamRoosterUitkomst> Voorstellen(
        FakeTeamRoosterPoort poort, int max, int maxChecks, bool rechtstreeks = false) =>
        TeamRoosterOrkestratie.HaalVoorstellenOpAsync(poort, Vraag(), Vandaag, Nu, max, maxChecks, rechtstreeks);

    [Fact]
    public async Task Ac27_StoptZodraHetMaximumVoorstellenIsBereikt()
    {
        var poort = Poort();

        var u = await Voorstellen(poort, max: 1, maxChecks: 20);

        u.Voorstellen.Select(d => d.Datum).Should().Equal(Jan23);
        poort.VeldVragen.Should().HaveCount(1, "de eerste controle levert al een voorstelbare rij");
    }

    [Fact]
    public async Task Ac27_ControleertVerderTotErGenoegVoorstellenZijn()
    {
        var poort = Poort();
        poort.Veld = v => v.Datum == Jan23 ? FakeAntwoord.Vol() : FakeAntwoord.MetSlot();

        var u = await Voorstellen(poort, max: 1, maxChecks: 20);

        u.Voorstellen.Select(d => d.Datum).Should().Equal(Jan30);
        poort.VeldVragen.Select(v => v.Datum).Should().Equal(Jan23, Jan30);
    }

    [Fact]
    public async Task Ac27_StoptBijHetMaximumAantalVeldchecks()
    {
        var poort = Poort();
        poort.Veld = _ => FakeAntwoord.Vol();

        var u = await Voorstellen(poort, max: 3, maxChecks: 1);

        poort.VeldVragen.Should().HaveCount(1);
        u.Voorstellen.Should().BeEmpty();
        u.Resultaat!.VeldNogTeControleren.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Ac27_StoptAlsErNietsMeerTeControlerenIs()
    {
        var poort = Poort();
        poort.Veld = _ => FakeAntwoord.Vol();

        var u = await Voorstellen(poort, max: 3, maxChecks: 50);

        u.Voorstellen.Should().BeEmpty();
        poort.VeldVragen.Select(v => v.Datum).Should().Equal(Jan23, Jan30);
    }

    [Fact]
    public async Task ControleertGeenDatumsDieDeKnvbAfwijst()
    {
        var poort = Poort();
        poort.Veld = _ => FakeAntwoord.Vol();

        await Voorstellen(poort, max: 3, maxChecks: 50);

        poort.VeldVragen.Select(v => v.Datum).Should().NotContain(d => d < Jan23, "winterstop en latere data kunnen nooit voorstelbaar worden");
    }

    [Fact]
    public async Task Ac28_RechtstreeksVerzendenMetStandaardCategorieGeeftNietsEnControleertNiets()
    {
        var poort = Poort();

        var u = await Voorstellen(poort, max: 3, maxChecks: 20, rechtstreeks: true);

        u.Soort.Should().Be(TeamRoosterUitkomstSoort.Gevonden);
        u.Voorstellen.Should().BeEmpty();
        u.Resultaat!.CategorieIsStandaard.Should().BeTrue();
        poort.VeldVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task Ac28_RechtstreeksVerzendenMetHandmatigeCategorieGeeftWelVoorstellen()
    {
        var poort = Poort();
        poort.Team = poort.Team! with { HandmatigeCategorie = "B" };

        var u = await Voorstellen(poort, max: 2, maxChecks: 20, rechtstreeks: true);

        u.Voorstellen.Select(d => d.Datum).Should().Equal(Jan23, Jan30);
    }

    [Fact]
    public async Task DoordeweeksDagenWordenNooitGecontroleerdOfVoorgesteld()
    {
        var poort = Poort();
        poort.Instellingen = new RoosterClubInstellingen(DayOfWeek.Saturday, true, "West");
        poort.Veld = _ => FakeAntwoord.Vol();

        var u = await Voorstellen(poort, max: 3, maxChecks: 50);

        poort.VeldVragen.Should().OnlyContain(v => v.Datum.DayOfWeek == DayOfWeek.Saturday);
        u.Voorstellen.Should().OnlyContain(d => !d.Doordeweeks);
    }

    [Fact]
    public async Task TeamNietGevonden_GeeftApartUitkomst()
    {
        var poort = Poort();
        poort.Team = null;

        var u = await Voorstellen(poort, 3, 5);

        u.Soort.Should().Be(TeamRoosterUitkomstSoort.TeamNietGevonden);
        u.Voorstellen.Should().BeEmpty();
    }

    [Fact]
    public async Task MaximumNul_ControleertNiets()
    {
        var poort = Poort();

        var u = await Voorstellen(poort, 0, 5);

        u.Voorstellen.Should().BeEmpty();
        poort.VeldVragen.Should().BeEmpty();
    }
}
