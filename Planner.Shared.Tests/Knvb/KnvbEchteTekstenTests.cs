using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

/// <summary>Echte Sportlink-tekstvormen: spoor, niveau en categoriebron.</summary>
public class KnvbEchteTekstenTests
{
    [Theory]
    [InlineData("Onder 12", "1234 Onder 12 Zwaluwen Jeugd (1e fase)", "4e klasse Zwaluwen Jeugd (1e fase)", null, "pupillen", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Onder 8", "Onder 8 (2e fase)", "Hoofdklasse (2e fase)", null, "pupillen", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Onder 19", "Onder 19 (2e fase A-cat)", "Hoofdklasse (2e fase A-cat)", "A", "junioren-a", KnvbNiveau.JeugdHoofdklasse, TeamCategorie.A, CategorieBron.Handmatig)]
    [InlineData("Onder 15", "Onder 15 (2e fase)", "4e klasse (2e fase)", null, "junioren-b", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Onder 15", "Onder 15 (2e fase)", "4e klasse (2e fase)", "A", "junioren-a", KnvbNiveau.Onbekend, TeamCategorie.A, CategorieBron.Handmatig)]
    [InlineData("Onder 15", "Onder 15 (2e fase A-cat)", "Hoofdklasse", "B", "junioren-b", KnvbNiveau.JeugdHoofdklasse, TeamCategorie.B, CategorieBron.Handmatig)]
    [InlineData("Onder 15 Meiden", "MO15 Zwaluwen Jeugd (1e fase)", "4e klasse", null, "meiden", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Onder 17 Meiden", "MO17 (2e fase)", "1e klasse", null, "meiden", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Senioren Vrouwen", "MO20 (2e fase)", "1e klasse", null, "meiden", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Senioren", "Onder 23 (najaarsreeks)", "5e klasse", null, "o23-b", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Senioren", "Mannen Zaterdag standaard (A-cat)", "1e klasse", "A", "senioren-a", KnvbNiveau.MannenStandaard, TeamCategorie.A, CategorieBron.Handmatig)]
    [InlineData("Senioren", "Mannen Zaterdag reserve (A-cat)", "Hoofdklasse", "A", "senioren-a", KnvbNiveau.Reserve, TeamCategorie.A, CategorieBron.Handmatig)]
    [InlineData("Senioren", "Mannen Zaterdag reserve", "5e klasse", null, "senioren-b", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Senioren Vrouwen", "Vrouwen Zaterdag", "1e klasse", null, "senioren-b", KnvbNiveau.VrouwenTopTot1E, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Senioren", "Mannen 35+ Vrijdag Toernooivorm 7x7 (najaar)", null, null, "senioren-b", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("Senioren Vrouwen", "Vrouwen 30+ Vrijdag Toernooivorm 7x7 (najaar)", "", null, "senioren-b", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("JO11", "Standaard", null, null, "pupillen", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    [InlineData("MO15", "Standaard", null, null, "meiden", KnvbNiveau.Onbekend, TeamCategorie.B, CategorieBron.Standaard)]
    public void RealeTeksten_GevenSpoorNiveauEnCategorieBron(
        string leeftijd, string competitie, string? klasse, string? handmatig,
        string spoor, KnvbNiveau niveau, TeamCategorie categorie, CategorieBron bron)
    {
        var (cat, herkomst) = KnvbCategorieBepaling.Bepaal(handmatig, competitie, klasse);

        cat.Should().Be(categorie);
        herkomst.Should().Be(bron);
        KnvbSporen.Bepaal(leeftijd, cat, competitie, klasse).Should().Be(spoor);
        KnvbNiveaus.Bepaal(klasse, competitie, leeftijd).Should().Be(niveau);
    }

    [Theory]
    [InlineData("B3400 Zwaluwen Jeugd Beker Onder 17 poulefase", "Onder 17", "junioren-b")]
    [InlineData("B1010 Mannen KNVB beker Amateurs 1e ronde", "Senioren", "senioren-b")]
    public void Beker_PoulefaseWordtNietVerwardMetEenFase(string competitie, string leeftijd, string spoor)
    {
        KnvbSporen.Bepaal(leeftijd, TeamCategorie.B, competitie, null).Should().Be(spoor);
        KnvbCategorieBepaling.Bepaal(null, competitie, null).Bron.Should().Be(CategorieBron.Standaard);
    }

    [Theory]
    [InlineData(null, "Onder 19 (2e fase A-cat)", "Hoofdklasse", TeamCategorie.B, CategorieBron.Standaard, true)]
    [InlineData("", "Mannen Zaterdag standaard", "1e klasse A-cat", TeamCategorie.B, CategorieBron.Standaard, true)]
    [InlineData(null, "Onder 19 (2e fase)", "Hoofdklasse", TeamCategorie.B, CategorieBron.Standaard, false)]
    [InlineData("A", "Onder 19 (2e fase A-cat)", null, TeamCategorie.A, CategorieBron.Handmatig, false)]
    [InlineData("B", "Onder 19 (2e fase A-cat)", null, TeamCategorie.B, CategorieBron.Handmatig, false)]
    public void LeegVeldIsBStandaard_MarkeringIsAlleenEenHint(
        string? handmatig, string competitie, string? klasse, TeamCategorie categorie, CategorieBron bron, bool hint)
    {
        var (cat, herkomst) = KnvbCategorieBepaling.Bepaal(handmatig, competitie, klasse);

        cat.Should().Be(categorie);
        herkomst.Should().Be(bron);
        KnvbCategorieBepaling.MeldtSportlinkCategorieA(handmatig, competitie, klasse).Should().Be(hint);
    }

    [Fact]
    public void Aanvangstijd_OefenwedstrijdGeeftNull()
        => Regels.AanvangstijdAanwijzing(Ctx(soort: WedstrijdSoort.Oefenwedstrijd), D("2026-11-01")).Should().BeNull();
}
