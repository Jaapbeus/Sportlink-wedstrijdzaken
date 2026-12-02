using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Planner.Shared.Teamrooster;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2032: bewerkstand van de pagina "Teamkenmerken".</summary>
public class TeamkenmerkRijTests
{
    private static TeamkenmerkRij Rij(string? categorie = null, bool snipper = false) =>
        new(new TeamKenmerkDto { TeamId = 7, Teamnaam = "ALLSTARS JO11-1", Categorie = categorie, SnipperdagGebruikt = snipper });

    [Fact]
    public void NieuweRij_IsNietGewijzigd_EnVolgtSportlink()
    {
        var rij = Rij();

        rij.IsGewijzigd.Should().BeFalse();
        TeamkenmerkRij.CategorieLabel(rij.Categorie).Should().Be("Volg Sportlink");
        rij.CategorieVoorOpslaan.Should().BeNull();
    }

    [Theory]
    [InlineData("A", true)]
    [InlineData("B", false)]
    [InlineData(null, false)]
    public void Snipperdagvakje_IsUitVoorCategorieA_EnBehoudtDeWaarde(string? categorie, bool uit)
    {
        var rij = Rij(categorie, snipper: true);

        rij.SnipperdagUitgeschakeld.Should().Be(uit);
        rij.SnipperdagGebruikt.Should().BeTrue("een aangevinkte waarde blijft zichtbaar");
    }

    [Fact]
    public void Snipperdagvakje_VolgtDeGekozenCategorie()
    {
        var rij = Rij("B");
        rij.Categorie = "A";
        rij.SnipperdagUitgeschakeld.Should().BeTrue();
    }

    [Theory]
    [InlineData("clubstandaard", "West")]
    [InlineData("sportlink", "Oost")]
    public void AutomatischeRegioKanOokBijBewezenBronExplicietSportlinkVolgen(string bron, string regio)
    {
        var rij = new TeamkenmerkRij(new TeamKenmerkDto { RegioBron = bron, EffectieveRegio = regio });
        rij.KalenderRegio.Should().Be(TeamkenmerkRij.AutomatischeRegio);
        rij.KanRegioVastzetten.Should().BeFalse();
        rij.IsGewijzigd.Should().BeFalse();
        rij.KalenderRegio = "";
        rij.MaakFaseKeuze("2026/2027").RegioKeuze.Should().Be("sportlink");
    }

    [Fact]
    public void KalenderRegio_KanLosVanCategorieGewijzigdEnHersteldWorden()
    {
        var rij = Rij("B");
        rij.KalenderRegio = "Oost";
        rij.IsGewijzigd.Should().BeTrue();
        rij.RegioVoorOpslaan.Should().Be("Oost");
        rij.CategorieGewijzigd.Should().BeFalse();
        rij.Herstel();
        rij.RegioVoorOpslaan.Should().BeNull();
        rij.IsGewijzigd.Should().BeFalse();
    }

    [Fact]
    public void WijzigingenWordenApartHerkend()
    {
        var rij = Rij("B");
        rij.Categorie = "A";
        rij.CategorieGewijzigd.Should().BeTrue();
        rij.SnipperdagGewijzigd.Should().BeFalse();
        rij.CategorieVoorOpslaan.Should().Be("A");

        rij.SnipperdagGebruikt = true;
        rij.SnipperdagGewijzigd.Should().BeTrue();
    }

    [Fact]
    public void LeegNaarB_IsEenWijziging_Want_HetVeldWordtDanExpliciet()
    {
        var rij = Rij(null);
        rij.Categorie = "B";

        rij.CategorieGewijzigd.Should().BeTrue();
    }

    [Fact]
    public void Herstel_ZetDeOpgeslagenWaardenTerug()
    {
        var rij = Rij("A", snipper: true);
        rij.Categorie = "";
        rij.SnipperdagGebruikt = false;

        rij.Herstel();

        rij.Categorie.Should().Be("A");
        rij.SnipperdagGebruikt.Should().BeTrue();
        rij.IsGewijzigd.Should().BeFalse();
    }

    [Fact]
    public void MarkeerOpgeslagen_NeemtDeGekozenWaardenOver()
    {
        var rij = Rij("B");
        rij.Categorie = "A";
        rij.SnipperdagGebruikt = true;

        rij.MarkeerOpgeslagen(true, true);

        rij.IsGewijzigd.Should().BeFalse();
        rij.Opgeslagen.Categorie.Should().Be("A");
    }

    [Fact]
    public void SportlinkVolgen_NegeertBewusteOudeWaarde_EnBewaartClubstandaardLos()
    {
        var rij = new TeamkenmerkRij(new TeamKenmerkDto
        {
            Categorie = "B", CategorieKeuze = "sportlink",
            ActieveIndeling = new() { Categorie = "A" }, RegioKeuze = "clubstandaard"
        });
        rij.Categorie.Should().BeEmpty();
        rij.SnipperdagUitgeschakeld.Should().BeTrue();
        rij.KalenderRegio.Should().Be("clubstandaard");
        rij.KalenderRegio = "";
        var keuze = rij.MaakFaseKeuze("2026/2027");
        keuze.CategorieKeuze.Should().BeNull();
        keuze.RegioKeuze.Should().Be("sportlink");
        keuze.KalenderRegio.Should().BeNull();
    }

    [Fact]
    public void EerdereHandwaardeKanZonderLetterwijzigingBewustWordenVastgezet()
    {
        var rij = Rij("B");
        rij.KanCategorieVastzetten.Should().BeTrue();
        rij.CategorieVastzetten = true;
        var keuze = rij.MaakFaseKeuze("2026/2027");
        keuze.CategorieKeuze.Should().Be("handmatig");
        keuze.Categorie.Should().Be("B");
        rij.NeemOpgeslagenKeuzeOver(keuze);
        rij.IsGewijzigd.Should().BeFalse();
        rij.KanCategorieVastzetten.Should().BeFalse();
    }

    [Theory]
    [InlineData(403, null, "Alleen een beheerder of wedstrijdzaken mag de teamkenmerken wijzigen.")]
    [InlineData(500, "Kapot", "Kapot")]
    [InlineData(500, null, "Opslaan mislukt.")]
    public void FoutTekst_GeeftDeRolboodschapBij403(int status, string? serverFout, string verwacht)
    {
        TeamkenmerkRij.FoutTekst(status, serverFout).Should().Be(verwacht);
    }

    [Theory]
    [InlineData("a", "A")]
    [InlineData("C", "")]
    [InlineData(null, "")]
    public void Normaliseer_KentAlleenAEnB(string? invoer, string verwacht)
    {
        TeamkenmerkRij.Normaliseer(invoer).Should().Be(verwacht);
    }
}
