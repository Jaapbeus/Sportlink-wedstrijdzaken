using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>
/// Gewenste datum (#2032, reviewronde 2): dezelfde eigenaarsvoorwaarde als zonder datum (rechtstreeks verzenden vraagt een bewust gekozen
/// categorie) en een voorlopige clubveldbezetting (na de clubhorizon) is nooit een onvoorwaardelijk positief antwoord.
/// </summary>
public partial class HerplanRoosterGewensteDatumTests
{
    private static async Task<(string Mail, List<string> VeldChecks, FakeTeamRoosterPoort Poort)> Scenario(
        string? categorie, bool rechtstreeks, bool uit, DateOnly? horizon = null, bool horizonLeeg = false)
    {
        var poort = Poort();
        poort.Team = poort.Team! with { HandmatigeCategorie = categorie };
        poort.Horizon = horizonLeeg ? null : horizon ?? Seizoen.TotEnMet;
        var tier = new Tier();
        var (_, mail) = await Verwerk(poort, tier, datum: uit ? "2027-01-16" : "2026-12-05", rechtstreeks: rechtstreeks);
        return (mail, tier.VeldChecks, poort);
    }

    [Theory]
    [InlineData(null, true, false, false)]
    [InlineData(null, true, true, false)]
    [InlineData(null, false, false, true)]
    [InlineData(null, false, true, true)]
    [InlineData("B", true, false, true)]
    [InlineData("B", true, true, true)]
    [InlineData("B", false, false, true)]
    [InlineData("B", false, true, true)]
    public async Task Categorie_RechtstreeksMetLeegCategorie_IsNooitPositiefEnControleertGeenVeld(
        string? categorie, bool rechtstreeks, bool uit, bool verwachtPositief)
    {
        var (mail, veldChecks, poort) = await Scenario(categorie, rechtstreeks, uit);

        if (verwachtPositief)
            mail.Should().Contain("Volgens de KNVB-regels kan de wedstrijd op");
        else
        {
            mail.Should().Contain("kunnen we nog niet bevestigen").And.Contain("categorie")
                .And.NotContain("Volgens de KNVB-regels kan de wedstrijd op").And.NotContain("beschikbaar");
            veldChecks.Should().BeEmpty();
            poort.VeldVragen.Should().BeEmpty();
        }
        veldChecks.Count.Should().Be(!uit && verwachtPositief ? 1 : 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Categorie_HandmatigA_RechtstreeksVerandertNiets_BuitenDeLegeCategorie(bool uit)
    {
        var rechtstreeks = await Scenario("A", true, uit);
        var review = await Scenario("A", false, uit);

        rechtstreeks.Mail.Should().Be(review.Mail);
        rechtstreeks.VeldChecks.Should().Equal(review.VeldChecks);
    }

    [Theory]
    [InlineData("2027-01-22", false)] // horizon vóór de datum
    [InlineData("2027-01-23", true)]  // horizon op de datum
    [InlineData("2027-01-30", true)]  // horizon na de datum
    [InlineData(null, false)]         // ontbrekende horizon
    public async Task Clubhorizon_VoorlopigeDatum_WordtNooitOnvoorwaardelijkPositief_ZoalsHetRaster(string? horizonTekst, bool verwachtPositief)
    {
        DateOnly? horizon = horizonTekst is null ? null : D(horizonTekst);
        var (mail, veldChecks, poort) = await Scenario("B", false, false, horizon, horizonTekst is null);

        var raster = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(
            poort, new TeamRoosterVraag(7, null, GekozenCode), Vandaag, Nu, 12, 12, false);
        var rasterDag = raster.Resultaat!.Dagen.Single(d => d.Datum == D(GewensteZaterdag));

        if (verwachtPositief)
        {
            mail.Should().Contain("Volgens de KNVB-regels kan de wedstrijd op").And.NotContain("voorlopig");
            veldChecks.Should().HaveCount(1);
            rasterDag.Veld!.Oordeel.Should().Be(VeldOordeel.Slot);
        }
        else
        {
            mail.Should().Contain("kunnen we nog niet bevestigen").And.Contain("voorlopig")
                .And.NotContain("Volgens de KNVB-regels kan de wedstrijd op").And.NotContain("beschikbaar");
            veldChecks.Should().BeEmpty();
            rasterDag.Veld!.Oordeel.Should().Be(VeldOordeel.Voorlopig, "het raster markeert deze datum als voorlopig");
            rasterDag.Voorstelbaar.Should().BeFalse();
        }
    }
}
