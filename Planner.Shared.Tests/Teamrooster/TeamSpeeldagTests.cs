using AwesomeAssertions;
using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.Teamrooster;

/// <summary>Speeldag van een team tegenover de clubspeeldag (#2045); alleen verzonnen teams.</summary>
public class TeamSpeeldagTests
{
    private static HisTeamRij Rij(string naam, string? speeldag, string? soort = "regulier") => new(naam, soort, 1, speeldag);

    [Theory]
    [InlineData("Zaterdag", false)]
    [InlineData("zaterdag", false)]
    [InlineData(" ZATERDAG ", false)]
    [InlineData("Vrijdag", true)]
    [InlineData("Week", true)]
    [InlineData("Zondag", true)]
    public void IsAndereDag_VergelijktHoofdletterongevoeligMetDeClubdag(string speeldag, bool verwacht)
        => TeamSpeeldag.IsAndereDag([speeldag], DayOfWeek.Saturday).Should().Be(verwacht);

    [Fact]
    public void IsAndereDag_ZonderBekendeSpeeldag_VerbergtNooit()
        => TeamSpeeldag.IsAndereDag([], DayOfWeek.Saturday).Should().BeFalse();

    [Theory]
    [InlineData("Onbekend")]
    [InlineData("zaterdag speeldag")]
    [InlineData("-")]
    public void IsAndereDag_OnbekendeWaarde_VerbergtNiet(string speeldag)
        => TeamSpeeldag.IsAndereDag([speeldag], DayOfWeek.Saturday).Should().BeFalse("een onbekende waarde laat de keuze open (Codex-review #2048)");

    [Fact]
    public void IsAndereDag_OnbekendeWaardeNaastEenBekendeAndereDag_VerbergtWel()
        => TeamSpeeldag.IsAndereDag(["Onbekend", "Vrijdag"], DayOfWeek.Saturday).Should().BeTrue();

    [Fact]
    public void IsAndereDag_ZondagclubEnZondag_VerbergtNiet()
        => TeamSpeeldag.IsAndereDag(["Zondag"], DayOfWeek.Sunday).Should().BeFalse();

    [Fact]
    public void IsAndereDag_MeerdereVermeldingenMetDeClubdag_VerbergtNiet()
        => TeamSpeeldag.IsAndereDag(["Vrijdag", "Zaterdag"], DayOfWeek.Saturday).Should().BeFalse();

    [Fact]
    public void Speeldagen_AlleenReguliereRijenVanHetTeamMetEenWaarde()
    {
        var rijen = new[]
        {
            Rij("AllStars 35+1", "Vrijdag"), Rij("AllStars 35+1", "Zondag", "beker"), Rij("AllStars 35+1", "  "),
            Rij("AllStars 35+1", null), Rij("Ander team", "Zaterdag"),
        };

        TeamSpeeldag.Speeldagen(rijen, ["allstars 35+1"]).Should().Equal("Vrijdag");
    }

    [Fact]
    public void TeamIdsMetAndereDag_GelijkeAndereEnLegeSpeeldag()
    {
        var teams = new[] { (1, "AllStars 1"), (2, "AllStars 35+1"), (3, "AllStars 2"), (4, "AllStars 3") };
        var rijen = new[] { Rij("AllStars 1", "Zaterdag"), Rij("AllStars S35+1", "Vrijdag"), Rij("AllStars 2", null), Rij("AllStars 3", "Onbekend") };
        var aliassen = new[] { (2, "AllStars S35+1") };

        var verborgen = TeamSpeeldag.TeamIdsMetAndereDag(teams, aliassen, rijen, DayOfWeek.Saturday);

        verborgen.Should().BeEquivalentTo(new[] { 2 }, "gelijke, lege en onbekende speeldag blijven zichtbaar");
    }
}
