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
}
