using AwesomeAssertions;
using Planner.Shared.Knvb;
using Xunit;

namespace Planner.Shared.Tests.KnvbRegels;

public class KnvbSporenTests
{
    [Theory]
    [InlineData("JO11", TeamCategorie.B, null, null, "pupillen")]
    [InlineData("JO7", TeamCategorie.B, null, null, "pupillen")]
    [InlineData("MO12", TeamCategorie.B, null, null, "pupillen")]
    [InlineData("MO15", TeamCategorie.B, null, null, "meiden")]
    [InlineData("JO15 Meiden", TeamCategorie.B, null, null, "meiden")]
    [InlineData("MO20", TeamCategorie.A, null, null, "meiden-a")]
    [InlineData("JO15", TeamCategorie.A, null, null, "junioren-a")]
    [InlineData("JO15", TeamCategorie.A, "Onder 15 Divisie", null, "junioren-a-divisie")]
    [InlineData("JO15", TeamCategorie.A, "Onder 15 (2e fase A-cat)", "Eerste Divisie", "junioren-a-divisie")]
    [InlineData("JO15", TeamCategorie.A, "Onder 15 (2e fase A-cat)", "Hoofdklasse (2e fase A-cat)", "junioren-a")]
    [InlineData("JO15", TeamCategorie.B, "Onder 15 Divisie", null, "junioren-b")]
    [InlineData("JO9", TeamCategorie.A, null, null, "pupillen")]
    [InlineData("MO15", TeamCategorie.B, null, null, "meiden")]
    [InlineData("JO19", TeamCategorie.B, null, null, "junioren-b")]
    [InlineData("Senioren", TeamCategorie.B, null, null, "senioren-b")]
    [InlineData("Senioren", TeamCategorie.A, null, null, "senioren-a")]
    [InlineData("Senioren Vrouwen", TeamCategorie.A, null, null, "senioren-a")]
    [InlineData("JO23", TeamCategorie.B, null, null, "o23-b")]
    [InlineData("Senioren", TeamCategorie.A, "O23 Divisie", null, "o23-a")]
    public void Bepaal_HerkentTypischeCategorieen(string leeftijd, TeamCategorie categorie, string? competitie, string? klasse, string verwacht)
        => KnvbSporen.Bepaal(leeftijd, categorie, competitie, klasse).Should().Be(verwacht);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("35+")]
    [InlineData("VR30+")]
    [InlineData("JO21")]
    [InlineData("Onbekend")]
    public void Bepaal_OnbekendeCategorie_GeeftNull(string? leeftijd)
        => KnvbSporen.Bepaal(leeftijd, TeamCategorie.B, null, null).Should().BeNull();

    [Theory]
    [InlineData("Senioren", TeamCategorie.B, 12, "senioren-b-schema12")]
    [InlineData("Senioren", TeamCategorie.A, 14, "senioren-a-schema14")]
    [InlineData("Senioren Vrouwen", TeamCategorie.A, 12, "senioren-a-schema12")]
    [InlineData("Senioren", TeamCategorie.B, null, "senioren-b")]
    [InlineData("Senioren", TeamCategorie.B, 8, "senioren-b")]
    [InlineData("Senioren", TeamCategorie.A, 13, "senioren-a")]
    public void Bepaal_Senioren_KiestHetSchemaspoorAlleenBijTwaalfOfVeertien(string leeftijd, TeamCategorie categorie, int? speelschema, string verwacht)
        => KnvbSporen.Bepaal(leeftijd, categorie, null, null, speelschema).Should().Be(verwacht);

    [Theory]
    [InlineData("JO19", TeamCategorie.B, 12, "junioren-b")]
    [InlineData("JO11", TeamCategorie.B, 14, "pupillen")]
    [InlineData("JO23", TeamCategorie.B, 12, "o23-b")]
    public void Bepaal_NietSenioren_NegeertHetSpeelschema(string leeftijd, TeamCategorie categorie, int? speelschema, string verwacht)
        => KnvbSporen.Bepaal(leeftijd, categorie, null, null, speelschema).Should().Be(verwacht);

    [Theory]
    [InlineData("Senioren", null, null, true)]
    [InlineData("Senioren Vrouwen", null, null, true)]
    [InlineData("Senioren", "Mannen Zaterdag Reserve", "3e klasse", true)]
    [InlineData("Senioren", "O23 Divisie", null, false)]
    [InlineData("JO19", null, null, false)]
    [InlineData("JO11", "Onder 11", null, false)]
    [InlineData(null, null, null, false)]
    public void IsSenioren_HerkentSeniorencompetities(string? leeftijd, string? competitie, string? klasse, bool verwacht)
        => KnvbSporen.IsSenioren(leeftijd, competitie, klasse).Should().Be(verwacht);
}
