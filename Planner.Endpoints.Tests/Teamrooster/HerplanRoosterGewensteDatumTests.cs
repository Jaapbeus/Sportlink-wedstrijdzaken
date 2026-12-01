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
/// Herplannen naar een gewenste datum (#2032, reviewronde 1): de KNVB-beslissing en de dekking bepalen of de datum positief
/// mag worden gepresenteerd, en bij een uitwedstrijd wordt het eigen veld niet gecontroleerd. Getoetst op de uiteindelijke mailtekst.
/// </summary>
public partial class HerplanRoosterGewensteDatumTests
{
    private const string GewensteZaterdag = "2027-01-23";

    private sealed class Tier
    {
        public Func<IAntwoordBeschikbaarheid> Beschikbaarheid { get; set; } = () => FakeAntwoord.MetSlot();
        public List<string> VeldChecks { get; } = [];

        public HerplanTierFuncties Funcs => new(
            datum => { VeldChecks.Add(datum); return Task.FromResult(Beschikbaarheid()); },
            _ => Task.FromResult<object?>(new { alternatieven = 0 }),
            false);
    }

    /// <summary>Bron die de catalogustekst met de echte placeholders invult: de mailtekst zonder databasetier.</summary>
    private sealed class Bron : ITemplateAntwoordBron
    {
        public BerichtClassificatie Classificatie { get; } = new();
        public string Body { get; private set; } = "";

        public IAntwoordWedstrijd? LeesWedstrijd(JToken? w) => w?.ToObject<RoosterAntwoordWedstrijd>();
        public IAntwoordBeschikbaarheid LeesBeschikbaarheid(JToken? b) => b?.ToObject<FakeAntwoord>() ?? new FakeAntwoord();
        public (string onderwerp, string body) WedstrijdAlIngepland(JToken? w) => ("", "");
        public (string onderwerp, string body) TeamOnbekend(string? t) => ("", "");
        public (string onderwerp, string body) DatumOnbekend() => ("", "");
        public (string onderwerp, string body) MultiDatum(IReadOnlyList<(string datum, JToken? response)> r) => ("", "");
        public Task<(string onderwerp, string body)> BeschikbaarheidStandaardAsync(string j) => Task.FromResult(("", ""));
        public (string onderwerp, string body) HerplanTeLaat(JToken? w, int d, int n) => ("", "");
        public (string onderwerp, string body) VerzetZonderDatum(JToken? w, List<string> v) => ("", "");
        public (string onderwerp, string body) HerplanGewensteDatum(JToken? w, string? g, JToken? b) => ("", "");
        public (string onderwerp, string body) HerplanStandaard(JToken? w, JToken? o) => ("", "");
        public (string onderwerp, string body) TeamContactStandaard() => ("", "");
        public (string onderwerp, string body) BevestigingStandaard() => ("", "");
        public (string onderwerp, string body) BuitenScopeStandaard() => ("", "");

        public Task<(string onderwerp, string body)?> ProbeerSjabloonAsync(
            string sleutel, IDictionary<string, string>? extraPlaceholders = null, string? gecontroleerdDagdeel = null)
            => Task.FromResult<(string onderwerp, string body)?>(StandaardSjabloonAntwoord(sleutel, extraPlaceholders ?? new Dictionary<string, string>()));

        public (string onderwerp, string body) StandaardSjabloonAntwoord(string sleutel, IDictionary<string, string> placeholders)
        {
            Body = BerichtAntwoordGenerator.VulPlaceholdersIn(AntwoordSjabloonCatalogus.Zoek(sleutel)!.StandaardBody, placeholders);
            return (sleutel, Body);
        }

        /// <summary>De hele mailtekst: het sjabloon met de aanvulling die de generator er in de echte verwerking onder zet.</summary>
        public string Mail => Body + (string.IsNullOrWhiteSpace(Classificatie.RoosterAanvulling) ? "" : "\n\n" + Classificatie.RoosterAanvulling);
    }

    private static FakeTeamRoosterPoort Poort()
    {
        var wedstrijden = Programma();
        wedstrijden.Add(Wedstrijd(D("2027-03-13"), 110));
        return new() { Wedstrijden = wedstrijden };
    }

    private static BerichtClassificatie Bericht(string datum, string gewenst) => new()
    {
        Type = VerzoekType.HerplanVerzoek, TeamNaam = "ALLSTARS 1", Datum = datum, GewensteDatum = gewenst, NamensWie = NamensWie.Tegenstander,
    };

    private static async Task<(JObject Json, string Mail)> Verwerk(FakeTeamRoosterPoort poort, Tier tier, string datum = "2026-12-05", string gewenst = GewensteZaterdag, bool rechtstreeks = false)
    {
        var json = await HerplanRoosterVerwerking.VerwerkAsync(
            poort, Bericht(datum, gewenst), new HerplanRoosterOpties(3, rechtstreeks, Vandaag, Nu), tier.Funcs);
        var bron = new Bron();
        await TemplateAntwoordBouwer.BouwAsync("HerplanVerzoek", json, bron, null);
        return (JObject.Parse(json), bron.Mail);
    }

    private static void MaakAfgelast(FakeTeamRoosterPoort poort, DateOnly datum) =>
        poort.Wedstrijden = poort.Wedstrijden.Select(w => w.Datum == datum ? w with { Status = WedstrijdStatus.Afgelast } : w).ToList();

    private static void MagGeenVeldsuggestieBevatten(string mail) =>
        mail.Should().NotContain("beschikbaar").And.NotContain("Veld 1").And.NotContain("ruimte");

    [Fact]
    public async Task Ac16_CategorieAAfgelast_KnvbPlantOpnieuw_ZonderPositieveVeldsuggestie()
    {
        var poort = Poort();
        poort.Team = poort.Team! with { HandmatigeCategorie = "A" };
        MaakAfgelast(poort, Gekozen);
        var tier = new Tier();

        var (json, mail) = await Verwerk(poort, tier);

        json["knvbPlantOpnieuw"]!.Value<bool>().Should().BeTrue();
        json.ContainsKey("beschikbaarheid").Should().BeFalse();
        mail.Should().Contain("De KNVB plant deze wedstrijd opnieuw in");
        MagGeenVeldsuggestieBevatten(mail);
        tier.VeldChecks.Should().BeEmpty("er is geen datum om de velden voor te controleren");
    }

    [Fact]
    public async Task ZonderProgrammadekking_KanDeDatumNietBevestigdWorden()
    {
        var poort = Poort();
        poort.Jobs = [];
        var tier = new Tier();

        var (json, mail) = await Verwerk(poort, tier);

        json["roosterGewensteDatum"]!.Value<bool>().Should().BeTrue();
        json.ContainsKey("beschikbaarheid").Should().BeFalse();
        mail.Should().Contain("kunnen we nog niet bevestigen");
        MagGeenVeldsuggestieBevatten(mail);
        tier.VeldChecks.Should().BeEmpty();
        poort.VeldVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task VerouderdeDekking_KanDeDatumNietBevestigdWorden()
    {
        var poort = Poort();
        poort.Jobs = [new DekkingJob(Seizoen.Van, Seizoen.TotEnMet, true, Nu.AddHours(-72))];
        var tier = new Tier();

        var (json, mail) = await Verwerk(poort, tier);

        json["roosterAantekening"]!["Status"]!.ToString().Should().Be("programma-onbekend");
        mail.Should().Contain("kunnen we nog niet bevestigen");
        MagGeenVeldsuggestieBevatten(mail);
        tier.VeldChecks.Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OntbrekendOfOnbekendKnvbOordeel_KanDeDatumNietBevestigdWorden(bool conceptKalender)
    {
        var poort = Poort();
        poort.Kalender = conceptKalender ? (_, _, spoor) => Kalender(spoor, KalenderStatus.Concept) : (_, _, _) => null;
        var tier = new Tier();

        var (json, mail) = await Verwerk(poort, tier);

        json["roosterGewensteDatum"]!.Value<bool>().Should().BeTrue();
        mail.Should().Contain("kunnen we nog niet bevestigen");
        if (conceptKalender)
        {
            // #2045: in reviewmodus mogen de alternatieven uit de conceptkalender komen, met een waarschuwing voor de beoordelaar.
            json["roosterAantekening"]!["ConceptKalender"]!.Value<bool>().Should().BeTrue();
            mail.Should().NotContain("Volgens de KNVB-regels");
        }
        else
        {
            MagGeenVeldsuggestieBevatten(mail);
        }
        tier.VeldChecks.Should().BeEmpty();
    }

    [Fact]
    public async Task OefenwedstrijdMetBekendeCategorie_HoudtHetBestaandeOverlegZonderCompetitiekalender()
    {
        var poort = Poort();
        poort.Wedstrijden = poort.Wedstrijden.Select(w => w.Wedstrijdcode == GekozenCode
            ? w with { Soort = WedstrijdSoort.Oefenwedstrijd } : w).ToList();
        poort.TeamKenmerk = (_, _) => new() { Categorie = "B", RegioKeuze = "sportlink" };
        var tier = new Tier();
        var (_, mail) = await Verwerk(poort, tier, rechtstreeks: true);
        mail.Should().Contain("Veld 1 beschikbaar om 10:00");
        tier.VeldChecks.Should().Equal(GewensteZaterdag);
    }

    [Fact]
    public async Task BevestigdeDatum_WordtPositiefGepresenteerdMetKnvbOordeelEnVeld()
    {
        var tier = new Tier();

        var (json, mail) = await Verwerk(Poort(), tier);

        json["roosterAantekening"]!["Status"]!.ToString().Should().Be("vrij");
        json["roosterAantekening"]!["WieBeslist"]!.ToString().Should().Be("clubs");
        json["beschikbaarheid"].Should().NotBeNull();
        mail.Should().Contain("Veld 1 beschikbaar om 10:00").And.Contain("Volgens de KNVB-regels kan de wedstrijd op")
            .And.NotContain("nog niet bevestigen");
        tier.VeldChecks.Should().Equal(GewensteZaterdag);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ac26_Uitwedstrijd_ControleertGeenEigenVeldenEnZegtThuisclubBevestigt(bool eigenVeldenVol)
    {
        var tier = new Tier { Beschikbaarheid = () => eigenVeldenVol ? FakeAntwoord.Vol() : FakeAntwoord.MetSlot() };
        var poort = Poort();

        var (json, mail) = await Verwerk(poort, tier, datum: "2027-01-16");

        tier.VeldChecks.Should().BeEmpty("een uitwedstrijd wordt op het veld van de thuisclub gespeeld");
        poort.VeldVragen.Should().BeEmpty();
        json.ContainsKey("beschikbaarheid").Should().BeFalse();
        mail.Should().Contain("de thuisclub bevestigt veld en tijd").And.Contain("Volgens de KNVB-regels kan de wedstrijd op");
        MagGeenVeldsuggestieBevatten(mail);
    }

    [Fact]
    public async Task Ac26_Uitwedstrijd_VolleEnVrijeEigenVelden_GevenHetzelfdeAntwoord()
    {
        var vol = await Verwerk(Poort(), new Tier { Beschikbaarheid = () => FakeAntwoord.Vol() }, datum: "2027-01-16");
        var vrij = await Verwerk(Poort(), new Tier { Beschikbaarheid = () => FakeAntwoord.MetSlot() }, datum: "2027-01-16");

        vol.Json.ToString().Should().Be(vrij.Json.ToString());
        vol.Mail.Should().Be(vrij.Mail);
    }

    [Fact]
    public async Task Uitwedstrijd_ZonderKnvbOordeel_ZegtNietsOverEigenVelden()
    {
        var poort = Poort();
        poort.Jobs = [];
        var tier = new Tier();

        var (_, mail) = await Verwerk(poort, tier, datum: "2027-01-16");

        mail.Should().Contain("kunnen we nog niet bevestigen");
        MagGeenVeldsuggestieBevatten(mail);
        tier.VeldChecks.Should().BeEmpty();
    }
}
