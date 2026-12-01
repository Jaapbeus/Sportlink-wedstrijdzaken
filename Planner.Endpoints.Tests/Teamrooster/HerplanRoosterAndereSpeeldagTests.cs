using AwesomeAssertions;
using Newtonsoft.Json.Linq;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Email;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Een team met een andere speeldag dan de club krijgt in het e-mailantwoord geen voorstellen (#2045).</summary>
public class HerplanRoosterAndereSpeeldagTests
{
    private static HerplanTierFuncties Tier => new(
        _ => Task.FromResult<IAntwoordBeschikbaarheid>(FakeAntwoord.MetSlot()),
        _ => Task.FromResult<object?>(new { alternatieven = 0 }),
        () => Task.FromResult<string?>(null));

    private static async Task<JObject> Verwerk(string[] speeldagen, string? gewenst = null, bool rechtstreeks = false)
    {
        var wedstrijden = Programma();
        wedstrijden.Add(Wedstrijd(D("2027-03-13"), 110));
        var poort = new FakeTeamRoosterPoort { Wedstrijden = wedstrijden, TeamSpeeldagen = [.. speeldagen] };
        var bericht = new BerichtClassificatie
        {
            Type = VerzoekType.HerplanVerzoek, TeamNaam = "ALLSTARS 1", Datum = "2026-12-12", GewensteDatum = gewenst,
            NamensWie = NamensWie.Tegenstander,
        };
        return JObject.Parse(await HerplanRoosterVerwerking.VerwerkAsync(
            poort, bericht, new HerplanRoosterOpties(3, rechtstreeks, Vandaag, Nu), Tier));
    }

    [Theory]
    [InlineData("Zaterdag")]
    [InlineData("zaterdag")]
    public async Task GelijkeSpeeldag_StelltDatumsVoorAlsAltijd(string speeldag)
    {
        var json = await Verwerk([speeldag]);

        json["roosterVoorstellen"]?.Value<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task LegeOfOnbekendeSpeeldag_StelltDatumsVoorAlsAltijd()
    {
        var json = await Verwerk([]);

        json["roosterVoorstellen"]?.Value<bool>().Should().BeTrue();
    }

    [Theory]
    [InlineData("Vrijdag")]
    [InlineData("Week")]
    public async Task AndereSpeeldag_GeeftGeenVoorstellenMetReden(string speeldag)
    {
        var json = await Verwerk([speeldag]);

        json["roosterGeenVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["roosterVoorstellen"].Should().BeNull();
        json["roosterGeenVoorstellenReden"]!.Value<string>().Should().Contain("andere dag");
    }

    [Fact]
    public async Task AndereSpeeldag_MetGewensteDatum_GeeftGeenAlternatieven()
    {
        // 13 december is vrij op de kalender maar de gewenste datum is bezet; een ander team zou alternatieven krijgen.
        var json = await Verwerk(["Vrijdag"], gewenst: "2026-12-12");

        // Codex-review #2048 (P3): het veld heet "Alternatieven"; zonder dat veld faalt de test in plaats van groen te blijven.
        ((JArray)json["roosterAantekening"]!["Alternatieven"]!).Should().BeEmpty();
    }

    [Fact]
    public async Task ClubSpeeldag_MetGewensteDatum_KrijgtWelAlternatieven()
    {
        // Controle bij de vorige test: dezelfde vraag voor een team op de clubspeeldag levert alternatieven op.
        var json = await Verwerk(["Zaterdag"], gewenst: "2026-12-12");

        ((JArray)json["roosterAantekening"]!["Alternatieven"]!).Should().NotBeEmpty();
    }

    [Theory]
    [InlineData("zaterdag speeldag")]
    [InlineData("Onbekend")]
    public async Task OnbekendeSpeeldagwaarde_StelltDatumsVoorAlsAltijd(string speeldag)
    {
        // Codex-review #2048 (P3): een niet herkende waarde sluit een team niet uit.
        var json = await Verwerk([speeldag]);

        json["roosterVoorstellen"].Should().NotBeNull();
        json["roosterGeenVoorstellen"]?.Value<bool>().Should().NotBe(true);
    }
}
