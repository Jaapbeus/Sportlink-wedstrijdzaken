using AwesomeAssertions;
using Newtonsoft.Json.Linq;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>
/// Voorstellen bij een conceptkalender (#2045): alleen in reviewmodus (een beoordelaar ziet elk antwoord) tot drie data uit
/// de conceptkalender, met een waarschuwing; rechtstreeks verzenden blijft zonder voorstellen en alleen-startdatum altijd.
/// </summary>
public class HerplanRoosterConceptKalenderTests
{
    private static HerplanTierFuncties Tier => new(
        _ => Task.FromResult<IAntwoordBeschikbaarheid>(FakeAntwoord.MetSlot()),
        _ => Task.FromResult<object?>(new { alternatieven = 0 }),
        () => Task.FromResult<string?>(null));

    private static FakeTeamRoosterPoort Poort(KalenderStatus status)
    {
        var wedstrijden = Programma();
        wedstrijden.Add(Wedstrijd(D("2027-03-13"), 110));
        return new FakeTeamRoosterPoort
        {
            Wedstrijden = wedstrijden,
            // Een bewust gekozen categorie B, zodat rechtstreeks verzenden niet om de standaardcategorie zwijgt.
            Team = new RoosterTeam(7, "ALLSTARS 1", "Senioren", "B"),
            Kalender = (_, _, spoor) => TeamRoosterTestData.Kalender(spoor, status),
        };
    }

    private static async Task<JObject> Verwerk(KalenderStatus status, bool rechtstreeks, string? gewenst = null)
    {
        var bericht = new BerichtClassificatie
        {
            Type = VerzoekType.HerplanVerzoek, TeamNaam = "ALLSTARS 1", Datum = "2026-12-05", GewensteDatum = gewenst,
            NamensWie = NamensWie.Tegenstander,
        };
        return JObject.Parse(await HerplanRoosterVerwerking.VerwerkAsync(
            Poort(status), bericht, new HerplanRoosterOpties(3, rechtstreeks, Vandaag, Nu), Tier));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Gecontroleerd_StelltVoorAlsAltijd_ZonderWaarschuwing(bool rechtstreeks)
    {
        var json = await Verwerk(KalenderStatus.Gecontroleerd, rechtstreeks);

        json["roosterVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["voorstellen"]!.Count().Should().BeInRange(1, 3);
        json["roosterConceptKalender"]!.Value<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task Concept_InReviewmodus_StelltHoogstensDrieDatumsVoorMetWaarschuwing()
    {
        var json = await Verwerk(KalenderStatus.Concept, rechtstreeks: false);

        json["roosterVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["voorstellen"]!.Count().Should().BeInRange(1, 3);
        json["roosterConceptKalender"]!.Value<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task Concept_RechtstreeksVerzenden_StelltNietsVoor()
    {
        var json = await Verwerk(KalenderStatus.Concept, rechtstreeks: true);

        json["roosterGeenVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["roosterVoorstellen"].Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AlleenStartdatum_StelltNooitVoor(bool rechtstreeks)
    {
        var json = await Verwerk(KalenderStatus.AlleenStartdatum, rechtstreeks);

        json["roosterGeenVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["roosterVoorstellen"].Should().BeNull();
    }

    [Fact]
    public async Task Concept_ReviewmodusBijGewensteDatum_GeeftAlternatievenMetWaarschuwingsvlag()
    {
        // 12 december is bezet: de gewenste datum kan niet, dus volgen alternatieven uit de conceptkalender.
        var json = await Verwerk(KalenderStatus.Concept, rechtstreeks: false, gewenst: "2026-12-12");

        var aantekening = json["roosterAantekening"]!;
        ((JArray)aantekening["Alternatieven"]!).Should().NotBeEmpty();
        aantekening["ConceptKalender"]!.Value<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task Concept_RechtstreeksBijGewensteDatum_GeeftGeenAlternatieven()
    {
        var json = await Verwerk(KalenderStatus.Concept, rechtstreeks: true, gewenst: "2026-12-12");

        ((JArray)json["roosterAantekening"]!["Alternatieven"]!).Should().BeEmpty();
    }

    [Fact]
    public async Task ConceptKalender_PaginaBlijftOnbekendTonen()
    {
        // De pagina (HaalOpAsync) gebruikt de conceptkalender nooit: status concept, elk KNVB-oordeel onbekend.
        var uitkomst = await TeamRoosterOrkestratie.HaalOpAsync(Poort(KalenderStatus.Concept), Vraag(), Vandaag, Nu);

        uitkomst.Resultaat!.KalenderStatus.Should().Be(KalenderStatus.Concept);
        uitkomst.Resultaat.ConceptKalenderGebruikt.Should().BeFalse();
        uitkomst.Resultaat.Dagen.Where(d => d.Knvb is not null).Should().OnlyContain(d => d.Knvb!.Oordeel == DatumOordeel.Onbekend);
    }
}
