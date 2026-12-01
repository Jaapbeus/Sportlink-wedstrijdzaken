using AwesomeAssertions;
using Newtonsoft.Json.Linq;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Email;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Het herplanpad van de e-mailverwerking op het teamrooster (#2032, AC-26 t/m AC-28), los van een databasetier.</summary>
public class HerplanRoosterVerwerkingTests
{
    private static readonly DateOnly Jan16 = D("2027-01-16");

    private sealed class TierTeller
    {
        public int OptiesAanroepen { get; set; }
        public bool BijlageAan { get; set; }
        public Func<IAntwoordBeschikbaarheid> Beschikbaarheid { get; set; } = () => FakeAntwoord.MetSlot();
        public List<string> GewensteDatums { get; } = [];

        public HerplanTierFuncties Funcs => new(
            datum => { GewensteDatums.Add(datum); return Task.FromResult(Beschikbaarheid()); },
            _ => { OptiesAanroepen++; return Task.FromResult<object?>(new { alternatieven = 0 }); },
            BijlageAan);
    }

    /// <summary>Het standaardprogramma, verlengd met een wedstrijd op 13 maart zodat februari tussen twee wedstrijden valt.</summary>
    private static FakeTeamRoosterPoort Poort()
    {
        var wedstrijden = Programma();
        wedstrijden.Add(Wedstrijd(D("2027-03-13"), 110));
        return new() { Wedstrijden = wedstrijden };
    }

    private static BerichtClassificatie Bericht(string datum = "2026-12-05", NamensWie wie = NamensWie.Tegenstander, string? gewenst = null,
        string? tegenstander = null) => new()
        {
            Type = VerzoekType.HerplanVerzoek, TeamNaam = "ALLSTARS 1", Datum = datum, GewensteDatum = gewenst,
            NamensWie = wie, Tegenstander = tegenstander,
        };

    private static async Task<JObject> Verwerk(
        FakeTeamRoosterPoort poort, BerichtClassificatie classificatie, TierTeller? tier = null, bool rechtstreeks = false, int deadline = 3)
    {
        var json = await HerplanRoosterVerwerking.VerwerkAsync(
            poort, classificatie, new HerplanRoosterOpties(deadline, rechtstreeks, Vandaag, Nu), (tier ?? new TierTeller()).Funcs);
        return JObject.Parse(json);
    }

    private static void MaakAfgelast(FakeTeamRoosterPoort poort, DateOnly datum) =>
        poort.Wedstrijden = poort.Wedstrijden.Select(w => w.Datum == datum ? w with { Status = WedstrijdStatus.Afgelast } : w).ToList();

    [Fact]
    public async Task Ac26_GeplandeThuiswedstrijd_KrijgtVoorstellenInRoosterVolgorde()
    {
        var poort = Poort();

        var json = await Verwerk(poort, Bericht("2026-12-12"));

        json["roosterVoorstellen"]!.Value<bool>().Should().BeTrue();
        var datums = json["voorstellen"]!.Select(v => v["Datum"]!.ToString()).ToList();
        // De KNVB-regels laten van de vrije dagen alleen 23 en 30 januari toe; het maximum is drie (AC-27).
        datums.Should().Equal("2027-01-23", "2027-01-30");
        datums.Count.Should().BeLessThanOrEqualTo(HerplanRoosterVerwerking.MaxVoorstellen);
        json["voorstellen"]![0]!["VeldNaam"]!.ToString().Should().Be("Veld 1");
        json["wedstrijd"]!["Wedstrijd"]!.ToString().Should().Be("ALLSTARS 1 - ALLSTARS 2");
    }

    [Fact]
    public async Task Ac26_AfgelasteThuiswedstrijd_SlaatTeLaatControleOverEnKrijgtVoorstellen()
    {
        var poort = Poort();
        MaakAfgelast(poort, Gekozen);

        var json = await Verwerk(poort, Bericht(), deadline: 8);

        json.ContainsKey("herplanTeLaat").Should().BeFalse();
        json["roosterVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["wedstrijd"]!["Afgelast"]!.Value<bool>().Should().BeTrue();
        poort.VeldVragen.Should().NotBeEmpty("het veld wordt gecontroleerd voor de kandidaatdata");
    }

    [Fact]
    public async Task GeplandeWedstrijdBinnenDeadline_IsTeLaat()
    {
        var json = await Verwerk(Poort(), Bericht(), deadline: 8);

        json["herplanTeLaat"]!.Value<bool>().Should().BeTrue();
        json["dagenTotWedstrijd"]!.Value<int>().Should().Be(5);
    }

    [Fact]
    public async Task Ac26_Uitwedstrijd_KrijgtDatumsZonderVeldEnMetThuisclubBevestigt()
    {
        var poort = Poort();

        var json = await Verwerk(poort, Bericht("2027-01-16"));

        json["roosterVoorstellen"]!.Value<bool>().Should().BeTrue();
        json["wedstrijd"]!["Uit"]!.Value<bool>().Should().BeTrue();
        json["voorstellen"]!.Should().OnlyContain(v => v["VeldNaam"]!.Type == JTokenType.Null && v["ThuisclubBevestigt"]!.Value<bool>());
        poort.VeldVragen.Should().BeEmpty("bij een uitwedstrijd bevestigt de thuisclub veld en tijd");
    }

    [Fact]
    public async Task Ac26_TweeWedstrijdenOpEenDag_VraagtOmVerduidelijking()
    {
        var poort = Poort();
        poort.Wedstrijden.Add(Wedstrijd(Gekozen, 103, thuisUit: ThuisUit.Uit) with { Tegenstander = "ALLSTARS 3", Aanvang = new TimeOnly(14, 0) });

        var json = await Verwerk(poort, Bericht());

        json["wedstrijdVerduidelijking"]!.Value<bool>().Should().BeTrue();
        json["kandidaten"]!.Select(k => k["Tegenstander"]!.ToString()).Should().BeEquivalentTo("ALLSTARS 2", "ALLSTARS 3");
        poort.VeldVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task TweeWedstrijdenOpEenDag_MetGenoemdeTegenstander_IsEenduidig()
    {
        var poort = Poort();
        poort.Wedstrijden.Add(Wedstrijd(Gekozen, 103, thuisUit: ThuisUit.Uit) with { Tegenstander = "ALLSTARS 3" });

        var json = await Verwerk(poort, Bericht(tegenstander: "allstars 3"));

        json["wedstrijd"]!["Tegenstander"]!.ToString().Should().Be("ALLSTARS 3");
        json["wedstrijd"]!["Wedstrijdcode"]!.Value<long>().Should().Be(103);
    }

    [Fact]
    public async Task GeenWedstrijdOpDatum_GeeftNietGevonden()
    {
        var json = await Verwerk(Poort(), Bericht("2026-12-19"));

        json["gevonden"]!.Value<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task OnbekendTeam_GeeftNietGevonden()
    {
        var poort = Poort();
        poort.Team = null;

        var json = await Verwerk(poort, Bericht());

        json["gevonden"]!.Value<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task ZonderDatumInBericht_IsOnvoldoendeGegevens()
    {
        var json = await Verwerk(Poort(), Bericht(datum: ""));

        json.ContainsKey("error").Should().BeTrue();
    }

    [Fact]
    public async Task Ac16_KnvbPlantOpnieuw_GeeftGeenDatums()
    {
        var poort = Poort();
        poort.Team = poort.Team! with { HandmatigeCategorie = "A" };
        MaakAfgelast(poort, Gekozen);

        var json = await Verwerk(poort, Bericht());

        json["knvbPlantOpnieuw"]!.Value<bool>().Should().BeTrue();
        json.ContainsKey("voorstellen").Should().BeFalse();
    }

    [Fact]
    public async Task Ac17_CategorieB_AfgelasteWedstrijd_VraagtAkkoordTegenstanderEnMelding()
    {
        var poort = Poort();
        poort.Team = poort.Team! with { HandmatigeCategorie = "B" };
        MaakAfgelast(poort, Gekozen);

        var json = await Verwerk(poort, Bericht());

        json["voorstellen"]![0]!["Akkoord"]!.Select(a => a.ToString()).Should().Contain("tegenstander");
    }

    [Fact]
    public async Task Ac28_RechtstreeksVerzendenMetStandaardCategorie_GeeftGeenVoorstellen()
    {
        var poort = Poort();

        var json = await Verwerk(poort, Bericht(), rechtstreeks: true);

        json["roosterGeenVoorstellen"]!.Value<bool>().Should().BeTrue();
        poort.VeldVragen.Should().BeEmpty();
    }

    [Fact]
    public async Task Ac28_GeenVeldGevonden_GeeftGeenVoorstellen()
    {
        var poort = Poort();
        poort.Veld = _ => FakeAntwoord.Vol();

        var json = await Verwerk(poort, Bericht());

        json["roosterGeenVoorstellen"]!.Value<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task OudeVerzetZonderDatumBijlage_GaatMeeAlleenBijTegenstanderMetRegio()
    {
        var tier = new TierTeller { BijlageAan = true };
        var tegenstander = Bericht();
        var onsTeam = Bericht(wie: NamensWie.Afzender);

        var poort = Poort();
        poort.TeamRegio = (teamId, seizoen) => teamId == 7 && seizoen == Seizoen.Naam ? "Oost" : null;
        await Verwerk(poort, tegenstander, tier);
        await Verwerk(Poort(), onsTeam, tier);

        tegenstander.VoegKnvbPdfBijlageToe.Should().BeTrue();
        tegenstander.KnvbBijlageRegio.Should().Be("Oost");
        tegenstander.KnvbBijlageSeizoen.Should().Be(Seizoen.Naam);
        onsTeam.VoegKnvbPdfBijlageToe.Should().BeFalse();
    }

    [Fact]
    public async Task KalenderbijlageHoudtDeRegioVanDeWedstrijdNaHerindeling()
    {
        var poort = Poort();
        poort.Wedstrijden = poort.Wedstrijden.Select(w => w with { PouleCode = 20 }).ToList();
        TeamFaseIndelingDto Fase(int fase, long pouleCode, string regio) => new()
        {
            Fase = fase, DeelnameSleutel = $"fase{fase}", Versie = 1, PouleCode = pouleCode,
            Competitie = $"Onder 13 fase {fase}", Klasse = "3e klasse", Definitief = true, Categorie = "B",
            CategorieBron = "sportlink", KalenderRegio = regio, RegioBron = "sportlink", GeldigVanafUtc = Nu
        };
        poort.TeamKenmerk = (_, _) => new() { Historie = [Fase(2, 20, "Oost"), Fase(3, 30, "West")] };
        var bericht = Bericht();
        await Verwerk(poort, bericht, new TierTeller { BijlageAan = true });
        bericht.VoegKnvbPdfBijlageToe.Should().BeTrue();
        bericht.KnvbBijlageRegio.Should().Be("Oost");
        bericht.KnvbBijlageSeizoen.Should().Be(Seizoen.Naam);
    }

    [Fact]
    public async Task BijlageVoorWedstrijdInVolgendSeizoen_VolgtDatSeizoenEnDieTeamRegio()
    {
        var poort = Poort();
        var volgend = new SeizoenPeriode("2027/2028", D("2027-07-01"), D("2028-06-30"));
        poort.Seizoenen.Add(volgend);
        poort.Wedstrijden.Add(Wedstrijd(D("2027-09-11"), 2052));
        poort.TeamRegio = (_, seizoen) => seizoen == volgend.Naam ? "Oost" : null;
        var bericht = Bericht("2027-09-11");
        await Verwerk(poort, bericht, new TierTeller { BijlageAan = true });
        bericht.KnvbBijlageRegio.Should().Be("Oost");
        bericht.KnvbBijlageSeizoen.Should().Be(volgend.Naam);
    }

    [Fact]
    public async Task GeenSeizoen_ValtTerugOpDeBestaandeHerplanOpties()
    {
        var poort = Poort();
        var tier = new TierTeller();
        // Alleen de roosterpoort levert een seizoen niet; de wedstrijdbepaling vindt de wedstrijd via een tweede seizoen.
        poort.Seizoenen = [new SeizoenPeriode("2026/2027", D("2026-08-01"), D("2027-06-30"))];
        poort.Instellingen = new RoosterClubInstellingen(DayOfWeek.Saturday, false, null);

        var json = await Verwerk(poort, Bericht(), tier);

        // Zonder regio blijft het rooster werken (kalender onbekend): geen voorstellen, wel een antwoord.
        json["roosterGeenVoorstellen"]!.Value<bool>().Should().BeTrue();
        tier.OptiesAanroepen.Should().Be(0);
    }

    [Fact]
    public async Task Ac26_MetGewensteDatum_PastEnVeldBeschikbaar_GeenAlternatieven()
    {
        var tier = new TierTeller();

        var json = await Verwerk(Poort(), Bericht(gewenst: "2027-01-23"), tier);

        tier.GewensteDatums.Should().Equal("2027-01-23");
        json["roosterAantekening"]!["Oordeel"]!.ToString().Should().Be("past");
        json["roosterAantekening"]!["Alternatieven"]!.Should().BeEmpty();
        json["beschikbaarheid"].Should().NotBeNull();
    }

    [Fact]
    public async Task MetGewensteDatum_KnvbOnbekend_VoegtAlternatievenToe()
    {
        var json = await Verwerk(Poort(), Bericht(gewenst: "2026-12-26"));

        json["roosterAantekening"]!["Oordeel"]!.ToString().Should().Be("onbekend");
        var alternatieven = json["roosterAantekening"]!["Alternatieven"]!.Select(a => a["Datum"]!.ToString()).ToList();
        alternatieven.Should().HaveCountGreaterThan(0).And.HaveCountLessThanOrEqualTo(3);
        alternatieven.Should().NotContain("2026-12-26");
    }

    [Fact]
    public async Task MetGewensteDatum_GeenDagVanHetRaster_WordtRechtstreeksBeoordeeld()
    {
        var json = await Verwerk(Poort(), Bericht(gewenst: "2027-01-20"));

        json["roosterAantekening"]!["Oordeel"]!.Type.Should().NotBe(JTokenType.Null, "de regelset beoordeelt ook een datum buiten het raster");
    }

    [Fact]
    public async Task MetGewensteDatum_GeenVeld_VoegtAlternatievenToe()
    {
        var tier = new TierTeller { Beschikbaarheid = () => FakeAntwoord.Vol() };

        var json = await Verwerk(Poort(), Bericht(gewenst: "2027-01-23"), tier);

        json["roosterAantekening"]!["Alternatieven"]!.Select(a => a["Datum"]!.ToString()).Should().NotContain("2027-01-23").And.NotBeEmpty();
    }

    [Fact]
    public async Task Verwijzing_NoemtTeamWedstrijdEnDePaginaTeamrooster()
    {
        var json = await Verwerk(Poort(), Bericht());

        var verwijzing = json["roosterVerwijzing"]!.ToString();
        verwijzing.Should().Contain("ALLSTARS 1").And.Contain("ALLSTARS 2").And.Contain("Teamrooster").And.NotContain("http");
    }
}
