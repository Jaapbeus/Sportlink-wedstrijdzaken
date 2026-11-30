using AwesomeAssertions;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Planning;
using Xunit;

namespace Planner.Shared.Tests.Planning;

/// <summary>#2022: bij een dubbel wedstrijdnummer verbergt de Planning de knoppen die het Sportlink-ID moeten opzoeken. Fictieve gegevens.</summary>
public class SportlinkKnoppenRegelTests
{
    private static SportlinkVeldplannerBlok Blok(string publicId, long? nummer, string veld = "veld 1")
        => new("toernooi - toernooi", veld, "12:00", 1m, 90, publicId, nummer, "12:00");

    private static EigenSleutel Eigen(long? nummer, string veld = "veld 1", string? publicId = null)
        => new(publicId, nummer, veld, "12:00");

    private static IReadOnlyList<SportlinkKnoppen> Bepaal(EigenSleutel[] eigen, SportlinkVeldplannerBlok[] blokken)
        => SportlinkKnoppenRegel.Bepaal(eigen, blokken, SportlinkVeldplannerKoppeling.Koppel(eigen, blokken));

    [Fact]
    public void ZelfdeNummerBijTweeEigenRegels_BeideGekoppeld_BeperktMetHetIdVanHunEigenBlok()
    {
        var knoppen = Bepaal(
            new[] { Eigen(19, "veld 1"), Eigen(19, "veld 3") },
            new[] { Blok("M3", 19, "veld 3"), Blok("M1", 19, "veld 1") });

        knoppen[0].Should().Be(new SportlinkKnoppen(true, "M1"));
        knoppen[1].Should().Be(new SportlinkKnoppen(true, "M3"));
    }

    [Fact]
    public void ZelfdeNummer_RegelDieNietEenduidigKoppelt_BeperktZonderDeeplink()
    {
        var knoppen = Bepaal(
            new[] { Eigen(19, "veld 1"), Eigen(19, "veld 1") },
            new[] { Blok("M1", 19, "veld 1"), Blok("M2", 19, "veld 1") });

        knoppen.Should().OnlyContain(k => k.NummerDubbel && k.DeeplinkPublicMatchId == null,
            "niet vast te stellen welk blok erbij hoort: geen knop die een gok opent");
    }

    [Fact]
    public void EigenRegelDieSportlinkNietKent_BeperktZonderDeeplink()
    {
        var knoppen = Bepaal(
            new[] { Eigen(19, "veld 1"), Eigen(19, "veld 2") },
            new[] { Blok("M1", 19, "veld 1") });

        knoppen[0].Should().Be(new SportlinkKnoppen(true, "M1"));
        knoppen[1].Should().Be(new SportlinkKnoppen(true, null), "Sportlink kent deze regel niet: geen knoppen");
    }

    [Fact]
    public void EenEigenRegelMetNummerDatTweeKeerBijDeBlokkenStaat_IsOokDubbel()
    {
        var knoppen = Bepaal(new[] { Eigen(19, "veld 1") }, new[] { Blok("M1", 19, "veld 1"), Blok("M2", 19, "veld 2") });

        knoppen.Should().ContainSingle().Which.NummerDubbel.Should().BeTrue("de veldplanner heeft het nummer twee keer");
    }

    [Fact]
    public void GeverifieerdPublicMatchId_BlijftGewoonWerken_OokBijEenDubbelNummer()
    {
        var knoppen = Bepaal(
            new[] { Eigen(19, "veld 1", publicId: "M1"), Eigen(19, "veld 3") },
            new[] { Blok("M1", 19, "veld 1"), Blok("M3", 19, "veld 3") });

        knoppen[0].Should().Be(SportlinkKnoppen.Geen, "een geverifieerd ID werkt via de cache zoals altijd");
        knoppen[1].NummerDubbel.Should().BeTrue();
    }

    [Fact]
    public void EenduidigNummer_Onbeperkt()
        => Bepaal(new[] { Eigen(19), Eigen(20, "veld 2") }, new[] { Blok("M1", 19), Blok("M2", 20, "veld 2") })
            .Should().OnlyContain(k => k == SportlinkKnoppen.Geen);

    [Fact]
    public void ZonderWedstrijdnummer_Onbeperkt()
        => Bepaal(new[] { Eigen(null), Eigen(null, "veld 2") }, new[] { Blok("M1", null) })
            .Should().OnlyContain(k => k == SportlinkKnoppen.Geen, "zonder nummer is er geen dubbel nummer vast te stellen");

    [Fact]
    public void BlokZonderPublicMatchId_GeeftGeenDeeplink()
    {
        var eigen = new[] { Eigen(19, "veld 1"), Eigen(19, "veld 3") };
        var blokken = new[] { new SportlinkVeldplannerBlok("t - t", "veld 1", "12:00", 1m, 90, null, 19, "12:00"), Blok("M3", 19, "veld 3") };

        var knoppen = SportlinkKnoppenRegel.Bepaal(eigen, blokken, SportlinkVeldplannerKoppeling.Koppel(eigen, blokken));

        knoppen[0].DeeplinkPublicMatchId.Should().BeNull();
    }

    [Fact]
    public void LegeInvoer_GeeftLegeLijst()
        => SportlinkKnoppenRegel.Bepaal(Array.Empty<EigenSleutel>(), Array.Empty<SportlinkVeldplannerBlok>(),
            new Dictionary<int, SportlinkVeldplannerBlok>()).Should().BeEmpty();
}
