using AwesomeAssertions;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.Teamrooster.TeamRoosterTestHulp;

namespace Planner.Shared.Tests.Teamrooster;

/// <summary>Tests voor Seizoenskeuze, FaseHerkenning, DekkingRegel, VeldUitkomstVertaling, WedstrijdBepaling en RoosterVoorstellen (#2032).</summary>
public class TeamRoosterHulpklassenTests
{
    private static readonly SeizoenPeriode S2627 = new("2026/2027", new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30));
    private static readonly SeizoenPeriode S2728 = new("2027/2028", new DateOnly(2027, 8, 1), new DateOnly(2028, 6, 30));

    [Fact]
    public void Ac02_SeizoenDatDeDatumOmvat_OokBijAankomendSeizoenInTabel()
    {
        Seizoenskeuze.Kies([S2728, S2627], new DateOnly(2026, 11, 30)).Should().Be(S2627);
        Seizoenskeuze.Kies([S2627, S2728], new DateOnly(2027, 8, 1)).Should().Be(S2728);
    }

    [Fact]
    public void Ac02_TussenTweeSeizoenenKomtHetAankomende()
    {
        Seizoenskeuze.Kies([S2627, S2728], new DateOnly(2027, 7, 15)).Should().Be(S2728);
    }

    [Fact]
    public void Ac02_GeenSeizoenOfAllemaalVoorbij_IsNull()
    {
        Seizoenskeuze.Kies([], new DateOnly(2026, 11, 30)).Should().BeNull();
        Seizoenskeuze.Kies([S2627], new DateOnly(2028, 1, 1)).Should().BeNull();
    }

    [Theory]
    [InlineData("JO11 1e fase", 1, null)]
    [InlineData("Najaar 2e fase", 2, "najaar")]
    [InlineData("Fase 3", 3, null)]
    [InlineData("FASE 2", 2, null)]
    [InlineData("1E FASE", 1, null)]
    [InlineData("JO13 (najaar)", null, "najaar")]
    [InlineData("Voorjaar Hoofdklasse", null, "voorjaar")]
    [InlineData("VOORJAAR", null, "voorjaar")]
    [InlineData("Eerste klasse", null, null)]
    [InlineData("Competitie senioren", null, null)]
    public void FaseHerkenning_HerkentFaseEnReeks(string tekst, int? fase, string? reeks)
    {
        var uit = FaseHerkenning.Herken(tekst, null, null);

        uit.Fase.Should().Be(fase);
        uit.Reeks.Should().Be(reeks);
        uit.HeeftFase.Should().Be(fase.HasValue);
    }

    [Fact]
    public void FaseHerkenning_LeestOokKlasseEnPouleEnVerdraagtNull()
    {
        FaseHerkenning.Herken("Competitie", "Klasse 2e fase", null).Fase.Should().Be(2);
        FaseHerkenning.Herken(null, null, "Poule 1 (voorjaar)").Reeks.Should().Be("voorjaar");
        FaseHerkenning.Herken(null, null, null).Should().Be(new CompetitieFase(null, null));
    }

    [Fact]
    public void DekkingRegel_NeemtLaatsteJobDieDeDatumOmvat()
    {
        var jobs = new[]
        {
            Job(new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30), geslaagd: true, urenGeleden: 10),
            Job(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31), geslaagd: false, urenGeleden: 3),
        };

        DekkingRegel.Beoordeel(jobs, new DateOnly(2026, 12, 5), Nu, TimeSpan.FromHours(48)).Gedekt.Should().BeFalse();
        var buiten = DekkingRegel.Beoordeel(jobs, new DateOnly(2027, 2, 6), Nu, TimeSpan.FromHours(48));
        buiten.Gedekt.Should().BeTrue();
        buiten.BijgewerktOpUtc.Should().Be(Nu.AddHours(-10));
        DekkingRegel.Beoordeel([], new DateOnly(2027, 2, 6), Nu, TimeSpan.FromHours(48)).Gedekt.Should().BeFalse();
    }

    private sealed class Antwoord : IAntwoordBeschikbaarheid
    {
        public bool Beschikbaar { get; set; }
        public SlotToewijzing? Toewijzing { get; set; }
        public bool HeeftTeamConflict { get; set; }
        public string? Reden { get; set; }
        public string? GecontroleerdDagdeel { get; set; }
        public List<SlotToewijzing> Alternatieven { get; set; } = [];
        public IReadOnlyList<IAntwoordVenster>? BeschikbareVensters { get; set; }
        public List<string> Waarschuwingen { get; set; } = [];
    }

    private static SlotToewijzing Slot(string tijd) => new() { AanvangsTijd = tijd, VeldNaam = "Veld 2" };

    [Fact]
    public void Ac10_GebruikelijkeTijdVolMaarLaterPlek_GeeftSlotMetLatereTijd()
    {
        var antwoord = new Antwoord { Beschikbaar = false, Alternatieven = [Slot("12:30")] };

        var uit = VeldUitkomstVertaling.Uit(antwoord, new TimeOnly(10, 0), false, true);

        uit.Oordeel.Should().Be(VeldOordeel.Slot);
        uit.Slot!.Aanvang.Should().Be(new TimeOnly(12, 30));
        uit.Slot.AfwijkendVanGebruikelijk.Should().BeTrue();
    }

    [Fact]
    public void VeldUitkomstVertaling_GebruikelijkeTijdIsGeenAfwijking_EnOefenvlagKomtMee()
    {
        var uit = VeldUitkomstVertaling.Uit(new Antwoord { Toewijzing = Slot("10:00") }, new TimeOnly(10, 0), true, true);

        uit.Slot!.AfwijkendVanGebruikelijk.Should().BeFalse();
        uit.MogelijkAlsOefenwedstrijdWijkt.Should().BeTrue();
    }

    [Fact]
    public void Ac10_GeenSlot_IsVolMetReden()
    {
        var uit = VeldUitkomstVertaling.Uit(new Antwoord { Reden = "Alle velden bezet." }, new TimeOnly(10, 0), false, true);

        uit.Oordeel.Should().Be(VeldOordeel.Vol);
        uit.Slot.Should().BeNull();
        uit.Reden.Should().Be("Alle velden bezet.");
    }

    [Fact]
    public void Ac09_NietGedektVoorClub_IsVoorlopigMetSlot()
    {
        var uit = VeldUitkomstVertaling.Uit(new Antwoord { Toewijzing = Slot("10:00") }, null, false, clubGedekt: false);

        uit.Oordeel.Should().Be(VeldOordeel.Voorlopig);
        uit.Slot.Should().NotBeNull();
    }

    private static readonly DateOnly D1 = new(2026, 12, 5);
    private static readonly DateOnly D2 = new(2026, 12, 12);

    [Fact]
    public void WedstrijdBepaling_EenGeplandeWedstrijd()
    {
        var w = new[] { Wedstrijd(D1, 1), Wedstrijd(new DateOnly(2026, 11, 14), 2, status: WedstrijdStatus.Gespeeld) };

        var r = WedstrijdBepaling.Bepaal(w, new WedstrijdAanwijzing(null, null), Vandaag);

        r.Uitkomst.Should().Be(BepalingUitkomst.Een);
        r.Wedstrijd!.Wedstrijdcode.Should().Be(1);
    }

    [Fact]
    public void WedstrijdBepaling_TweeWedstrijdenOpEenDagGeeftMeerdere()
    {
        var w = new[] { Wedstrijd(D1, 1, tegenstander: "ALLSTARS JO11-2"), Wedstrijd(D1, 2, tegenstander: "ALLSTARS JO11-3") };

        var r = WedstrijdBepaling.Bepaal(w, new WedstrijdAanwijzing(D1, null), Vandaag);

        r.Uitkomst.Should().Be(BepalingUitkomst.Meerdere);
        r.Kandidaten.Should().HaveCount(2);
        r.Wedstrijd.Should().BeNull();
    }

    [Fact]
    public void WedstrijdBepaling_TegenstanderVernauwtAlleenAlsDatErIetsOverLaat()
    {
        var w = new[] { Wedstrijd(D1, 1, tegenstander: "ALLSTARS JO11-2"), Wedstrijd(D1, 2, tegenstander: "ALLSTARS JO11-3") };

        WedstrijdBepaling.Bepaal(w, new WedstrijdAanwijzing(D1, "jo11-3"), Vandaag).Wedstrijd!.Wedstrijdcode.Should().Be(2);
        WedstrijdBepaling.Bepaal(w, new WedstrijdAanwijzing(D1, "onbekend team"), Vandaag).Uitkomst.Should().Be(BepalingUitkomst.Meerdere);
    }

    [Fact]
    public void WedstrijdBepaling_GeenKandidaat()
    {
        var w = new[] { Wedstrijd(D1, 1) };

        WedstrijdBepaling.Bepaal(w, new WedstrijdAanwijzing(D2, null), Vandaag).Uitkomst.Should().Be(BepalingUitkomst.Geen);
        WedstrijdBepaling.Bepaal([], new WedstrijdAanwijzing(null, null), Vandaag).Uitkomst.Should().Be(BepalingUitkomst.Geen);
    }

    [Fact]
    public void WedstrijdBepaling_AfgelasteWedstrijdInHetVerledenEnUitwedstrijdWordenGevonden()
    {
        var afgelast = Wedstrijd(new DateOnly(2026, 11, 21), 1, status: WedstrijdStatus.Afgelast);
        var uit = Wedstrijd(D1, 2, thuisUit: ThuisUit.Uit);

        WedstrijdBepaling.Bepaal([afgelast], new WedstrijdAanwijzing(null, null), Vandaag).Wedstrijd.Should().Be(afgelast);
        WedstrijdBepaling.Bepaal([uit], new WedstrijdAanwijzing(D1, null), Vandaag).Wedstrijd.Should().Be(uit);
    }

    private static TeamRoosterResultaat Resultaat(bool standaard, int aantalVoorstelbaar, bool metDoordeweeks = false)
    {
        var dagen = new List<RoosterDag>();
        for (var i = 0; i < aantalVoorstelbaar; i++)
            dagen.Add(Dag(D1.AddDays(7 * i), voorstelbaar: true, doordeweeks: false, rang: aantalVoorstelbaar - i));
        if (metDoordeweeks)
            dagen.Add(Dag(D1.AddDays(-4), voorstelbaar: true, doordeweeks: true, rang: 99));
        dagen.Add(Dag(D1.AddDays(-14), voorstelbaar: false, doordeweeks: false, rang: null));
        return new TeamRoosterResultaat
        {
            Team = "ALLSTARS JO11-1", Seizoen = S2627, Regio = "West", CategorieIsStandaard = standaard, Dagen = dagen,
        };
    }

    private static RoosterDag Dag(DateOnly d, bool voorstelbaar, bool doordeweeks, int? rang) =>
        new(d, doordeweeks, DagStatus.Vrij, null, [], null, null, null, null, voorstelbaar, null, rang);

    [Fact]
    public void Ac27_HoogstensMaximumInVolgordeVanRang()
    {
        var r = RoosterVoorstellen.Kies(Resultaat(false, 5), 3, false);

        r.Should().HaveCount(3);
        r.Select(d => d.Rang).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void Ac28_NooitDoordeweeksOfNietVoorstelbaar()
    {
        var r = RoosterVoorstellen.Kies(Resultaat(false, 2, metDoordeweeks: true), 10, false);

        r.Should().HaveCount(2).And.OnlyContain(d => d.Voorstelbaar && !d.Doordeweeks);
    }

    [Fact]
    public void Ac28_RechtstreeksVerzendenMetStandaardCategorieGeeftNiets()
    {
        RoosterVoorstellen.Kies(Resultaat(true, 3), 3, true).Should().BeEmpty();
        RoosterVoorstellen.Kies(Resultaat(true, 3), 3, false).Should().HaveCount(3);
        RoosterVoorstellen.Kies(Resultaat(false, 3), 3, true).Should().HaveCount(3);
        RoosterVoorstellen.Kies(Resultaat(false, 3) with { Regio = null }, 3, true).Should().BeEmpty();
    }
}
