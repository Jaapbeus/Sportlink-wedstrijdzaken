using AwesomeAssertions;
using Newtonsoft.Json.Linq;
using Planner.Shared.Email;
using Xunit;

namespace Planner.Shared.Tests.Email;

/// <summary>Antwoordtypen van het herplanpad op het teamrooster (#2032): takkeuze, tekst en reviewregel.</summary>
[Collection(BerichtAntwoordCollectie.Naam)]
public class RoosterAntwoordTests
{
    private static readonly RoosterAntwoordWedstrijd Wedstrijd =
        new(100, "ALLSTARS JO11-1 - Gast", "2026-12-05", "10:00", "Veld 1", "ALLSTARS JO11-1", "Gast", false, true);

    private static readonly RoosterAntwoordVoorstel[] Drie =
    [
        new("2027-01-23", "Veld 1", "10:00", false, ["tegenstander", "melden-bij-knvb"], true),
        new("2027-01-30", "Veld 2", "09:30", false, ["tegenstander"], false),
        new("2027-02-06", null, null, true, ["tegenstander", "thuisclub"], false),
    ];

    private sealed class Bron : ITemplateAntwoordBron
    {
        public BerichtClassificatie Classificatie { get; } = new();
        public Dictionary<string, string> Sjablonen { get; } = new();
        public List<string> Standaard { get; } = [];
        public string? LaatsteBody { get; private set; }

        public IAntwoordWedstrijd? LeesWedstrijd(JToken? w) => null;
        public IAntwoordBeschikbaarheid LeesBeschikbaarheid(JToken? b) => new TestBeschikbaarheid();
        public (string onderwerp, string body) WedstrijdAlIngepland(JToken? w) => ("", "");
        public (string onderwerp, string body) TeamOnbekend(string? t) => ("", "");
        public (string onderwerp, string body) DatumOnbekend() => ("", "");
        public (string onderwerp, string body) MultiDatum(IReadOnlyList<(string datum, JToken? response)> r) => ("", "");
        public Task<(string onderwerp, string body)> BeschikbaarheidStandaardAsync(string j) => Task.FromResult(("", ""));
        public (string onderwerp, string body) HerplanTeLaat(JToken? w, int d, int n) => ("", "");
        public (string onderwerp, string body) VerzetZonderDatum(JToken? w, List<string> v) => ("", "");
        public (string onderwerp, string body) HerplanGewensteDatum(JToken? w, string? g, JToken? b) => ("", "gewenste datum");
        public (string onderwerp, string body) HerplanStandaard(JToken? w, JToken? o) => ("", "");
        public (string onderwerp, string body) TeamContactStandaard() => ("", "");
        public (string onderwerp, string body) BevestigingStandaard() => ("", "");
        public (string onderwerp, string body) BuitenScopeStandaard() => ("", "");

        public Task<(string onderwerp, string body)?> ProbeerSjabloonAsync(
            string sleutel, IDictionary<string, string>? extraPlaceholders = null, string? gecontroleerdDagdeel = null)
            => Task.FromResult<(string onderwerp, string body)?>(null);

        public (string onderwerp, string body) StandaardSjabloonAntwoord(string sleutel, IDictionary<string, string> placeholders)
        {
            Standaard.Add(sleutel);
            var body = BerichtAntwoordGenerator.VulPlaceholdersIn(AntwoordSjabloonCatalogus.Zoek(sleutel)!.StandaardBody, placeholders);
            LaatsteBody = body;
            return (sleutel, body);
        }
    }

    private static async Task<(string onderwerp, string body)> Bouw(string json, Bron bron)
        => await TemplateAntwoordBouwer.BouwAsync("HerplanVerzoek", json, bron, null);

    [Fact]
    public async Task Voorstellen_ToontDrieDatumsMetVeldAkkoordWijkenEnThuisclub()
    {
        var bron = new Bron();

        await Bouw(RoosterAntwoordJson.Voorstellen(Wedstrijd, Drie.Select(Dag).ToList()), bron);

        bron.Standaard.Should().Equal(AntwoordSjabloonSleutels.HerplanVoorstellen);
        var body = bron.LaatsteBody!;
        body.Should().Contain("zaterdag 23 januari 2027 om 10:00 op Veld 1")
            .And.Contain("akkoord van de tegenstander, melding bij de KNVB")
            .And.Contain("de oefenwedstrijd van het team op die dag moet dan wijken")
            .And.Contain("zaterdag 6 februari 2027: de thuisclub bevestigt veld en tijd")
            .And.Contain("de tegenstander moet hier nog mee akkoord gaan");
        body.IndexOf("23 januari", StringComparison.Ordinal).Should().BeLessThan(body.IndexOf("30 januari", StringComparison.Ordinal));
        body.Should().NotContain("bevestiging van veld en tijd door de thuisclub", "bij een uitwedstrijd staat dat al in de regel zelf");
    }

    [Fact]
    public async Task KnvbPlantOpnieuw_ZegtDatEnNoemtGeenDatums()
    {
        var bron = new Bron();

        await Bouw(RoosterAntwoordJson.KnvbPlantOpnieuw(Wedstrijd), bron);

        bron.Standaard.Should().Equal(AntwoordSjabloonSleutels.HerplanKnvbPlantOpnieuw);
        bron.LaatsteBody.Should().Contain("De KNVB plant deze wedstrijd opnieuw in").And.NotContain("januari");
    }

    [Fact]
    public async Task GeenVoorstellen_ZegtDatErNogNietsVoorgesteldKanWordenEnNoemtGeenDatums()
    {
        var bron = new Bron();

        await Bouw(RoosterAntwoordJson.GeenVoorstellen(Wedstrijd), bron);

        bron.Standaard.Should().Equal(AntwoordSjabloonSleutels.HerplanGeenVoorstellen);
        bron.LaatsteBody.Should().Contain("nog geen datum automatisch voorstellen").And.Contain("bij je op terug");
    }

    [Fact]
    public async Task GeenVoorstellen_MetReden_NoemtDeRedenEnGeenDatums()
    {
        var bron = new Bron();

        await Bouw(RoosterAntwoordJson.GeenVoorstellen(Wedstrijd, RoosterAntwoordJson.RedenAndereSpeeldag), bron);

        bron.Standaard.Should().Equal(AntwoordSjabloonSleutels.HerplanGeenVoorstellen);
        bron.LaatsteBody.Should().Contain("speelt op een andere dag dan de gewone speeldag").And.Contain("bij je op terug");
        bron.LaatsteBody.Should().NotContain("  ", "zonder reden blijft er geen dubbele spatie staan");
    }

    [Fact]
    public async Task Verduidelijking_NoemtDeKandidaten()
    {
        var bron = new Bron();
        var json = RoosterAntwoordJson.Verduidelijking("ALLSTARS JO11-1", [
            new(100, new DateOnly(2026, 12, 5), new TimeOnly(10, 0), Planner.Shared.Teamrooster.ThuisUit.Thuis, "Gast",
                Planner.Shared.Teamrooster.WedstrijdSoort.Competitie, Planner.Shared.Teamrooster.WedstrijdStatus.Gepland, null, null, null, null, null, null, false),
            new(101, new DateOnly(2026, 12, 5), new TimeOnly(14, 0), Planner.Shared.Teamrooster.ThuisUit.Uit, "Andere Gast",
                Planner.Shared.Teamrooster.WedstrijdSoort.Beker, Planner.Shared.Teamrooster.WedstrijdStatus.Gepland, null, null, null, null, null, null, false)]);

        await Bouw(json, bron);

        bron.Standaard.Should().Equal(AntwoordSjabloonSleutels.HerplanWedstrijdOnduidelijk);
        bron.LaatsteBody.Should().Contain("om 10:00, thuis tegen Gast").And.Contain("om 14:00, uit tegen Andere Gast");
    }

    [Fact]
    public async Task Review_ReviewKopNoemtTeamEnWedstrijdEnDePaginaTeamrooster()
    {
        var bron = new Bron();
        await Bouw(RoosterAntwoordJson.GeenVoorstellen(Wedstrijd), bron);

        var (_, body) = BerichtAntwoordGenerator.BouwAangepasteAntwoord(
            new TestSjabloon("x", "", "Tekst"), bron.Classificatie, new TestAfzender { Onderwerp = "Verzetten" },
            new TestInstellingen { EmailVoetnoot = "Testomgeving", EmailReviewModusActief = true });

        body.Should().Contain("Teamrooster: ALLSTARS JO11-1, wedstrijd op zaterdag 5 december 2026 tegen Gast")
            .And.Contain("pagina \"Teamrooster\"").And.NotContain("http");
    }

    private static (string onderwerp, string body) ReviewMail(Bron bron, bool review)
        => BerichtAntwoordGenerator.BouwAangepasteAntwoord(
            new TestSjabloon("x", "", "Tekst"), bron.Classificatie, new TestAfzender { Onderwerp = "Verzetten" },
            new TestInstellingen { EmailVoetnoot = "Testomgeving", EmailReviewModusActief = review });

    [Fact]
    public async Task Voorstellen_UitConceptkalender_WaarschuwtAlleenInDeReviewmail_EnClaimtGeenKnvbOordeel()
    {
        var bron = new Bron();
        var (_, tekst) = await Bouw(RoosterAntwoordJson.Voorstellen(Wedstrijd, [Dag(Drie[1])], conceptKalender: true), bron);

        bron.Classificatie.TeamroosterWaarschuwing.Should().Be(RoosterAntwoordJson.ConceptKalenderWaarschuwing);
        tekst.Should().NotContain("Volgens de KNVB-regels").And.NotContain("LET OP").And.NotContain("conceptkalender");
        var review = ReviewMail(bron, review: true).body;
        review.Should().Contain("LET OP: De KNVB-kalender van dit spoor is nog niet gecontroleerd")
            .And.Contain("Loop de KNVB-regels zelf na");
        ReviewMail(bron, review: false).body.Should().NotContain("LET OP");
    }

    [Fact]
    public async Task Voorstellen_UitGecontroleerdeKalender_HeeftGeenWaarschuwing()
    {
        var bron = new Bron();
        await Bouw(RoosterAntwoordJson.Voorstellen(Wedstrijd, [Dag(Drie[1])]), bron);

        bron.Classificatie.TeamroosterWaarschuwing.Should().BeNull();
        ReviewMail(bron, review: true).body.Should().NotContain("LET OP");
    }

    [Fact]
    public async Task GewensteDatum_AlternatievenUitConceptkalender_Waarschuwen()
    {
        var bron = new Bron();
        var aantekening = RoosterAntwoordJson.Aantekening(new DateOnly(2026, 12, 26), null, []) with
        {
            Alternatieven = [Drie[0]], ConceptKalender = true,
        };

        await Bouw(RoosterAntwoordJson.MetGewensteDatum(Wedstrijd, "2026-12-26", new { }, aantekening), bron);

        bron.Classificatie.TeamroosterWaarschuwing.Should().NotBeNull();
    }

    [Fact]
    public async Task GewensteDatum_AantekeningKomtOnderHetAntwoord()
    {
        var bron = new Bron();
        var aantekening = RoosterAntwoordJson.Aantekening(new DateOnly(2026, 12, 26), null, []);
        var json = RoosterAntwoordJson.MetGewensteDatum(Wedstrijd, "2026-12-26", new { }, aantekening with
        {
            Oordeel = "past-niet", Reden = "Winterstop.", Alternatieven = [Drie[0]],
        });

        await Bouw(json, bron);

        bron.Classificatie.RoosterAanvulling.Should().Contain("kan de wedstrijd niet op zaterdag 26 december 2026")
            .And.Contain("Winterstop.").And.Contain("Als alternatief").And.Contain("23 januari 2027");
    }

    private static Planner.Shared.Teamrooster.RoosterDag Dag(RoosterAntwoordVoorstel v)
    {
        var uit = v.ThuisclubBevestigt;
        var akkoord = Planner.Shared.Knvb.AkkoordNodig.Geen;
        if (v.Akkoord.Contains("tegenstander")) akkoord |= Planner.Shared.Knvb.AkkoordNodig.Tegenstander;
        if (v.Akkoord.Contains("thuisclub")) akkoord |= Planner.Shared.Knvb.AkkoordNodig.ThuisclubVeldEnTijd;
        if (v.Akkoord.Contains("melden-bij-knvb")) akkoord |= Planner.Shared.Knvb.AkkoordNodig.MeldenBijKnvb;
        var veld = uit
            ? new Planner.Shared.Teamrooster.VeldUitkomst(Planner.Shared.Teamrooster.VeldOordeel.Uitwedstrijd, null, false, null)
            : new Planner.Shared.Teamrooster.VeldUitkomst(Planner.Shared.Teamrooster.VeldOordeel.Slot,
                new Planner.Shared.Teamrooster.VeldSlot(v.VeldNaam!, TimeOnly.Parse(v.AanvangsTijd!), false), v.OefenwedstrijdWijkt, null);
        return new(DateOnly.Parse(v.Datum), false, Planner.Shared.Teamrooster.DagStatus.Vrij, null, [], null, null, veld,
            new Planner.Shared.Knvb.KnvbUitkomst(Planner.Shared.Knvb.DatumOordeel.Past, Planner.Shared.Knvb.WieBeslist.ClubsOnderling, akkoord, null, "", false),
            true, null, 1);
    }
}
