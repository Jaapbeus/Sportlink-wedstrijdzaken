using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

public class NederlandseFeestdagenTests
{
    [Theory]
    [InlineData(2026, "2026-04-05")]
    [InlineData(2027, "2027-03-28")]
    [InlineData(2028, "2028-04-16")]
    public void Pasen_KlopMetDeBekendeDatums(int jaar, string verwacht)
        => NederlandseFeestdagen.Pasen(jaar).Should().Be(D(verwacht));

    [Fact]
    public void Feestdagen2027_AfgeleidVanPasen()
        => NederlandseFeestdagen.VanJaar(2027).Should().Equal(
            D("2027-01-01"), D("2027-03-26"), D("2027-03-29"), D("2027-04-27"), D("2027-05-05"),
            D("2027-05-06"), D("2027-05-17"), D("2027-12-25"), D("2027-12-26"));

    [Fact]
    public void Koningsdag_ZondagSchuiftNaarZaterdag()
    {
        NederlandseFeestdagen.Koningsdag(2025).Should().Be(D("2025-04-26"));
        NederlandseFeestdagen.Koningsdag(2027).Should().Be(D("2027-04-27"));
    }

    [Theory]
    [InlineData("2027-03-29", true)]  // Tweede Paasdag, maandag
    [InlineData("2027-05-06", true)]  // Hemelvaartsdag, donderdag
    [InlineData("2027-05-17", true)]  // Tweede Pinksterdag, maandag
    [InlineData("2027-03-31", false)] // gewone woensdag
    [InlineData("2027-12-25", false)] // Eerste Kerstdag op zaterdag: de weekendregel beslist
    public void IsDoordeweekseFeestdag(string datum, bool verwacht)
        => NederlandseFeestdagen.IsDoordeweekseFeestdag(D(datum)).Should().Be(verwacht);

    private static KnvbWedstrijdContext SeniorenA14()
        => Ctx(TeamCategorie.A, "Senioren", "3e klasse", "Standaard", "senioren-a-schema14", "2027-04-24");

    [Fact]
    public void Hemelvaart6Mei2027_ZonderRij_SeniorenAIsOnbekendMetKnvbAkkoord()
    {
        var uitkomst = Beoordeel(SeniorenA14(), "2027-05-06", "2026-12-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Onbekend);
        uitkomst.Akkoord.Should().Be(AkkoordNodig.Tegenstander | AkkoordNodig.Knvb);
        uitkomst.Reden.Should().Be("Feestdag zonder vermelding in de speeldagenkalender; alleen in overleg met de KNVB.");
    }

    [Fact]
    public void TweedePaasdag29Maart2027_ZonderRij_SeniorenBIsOnbekend()
    {
        var ctx = Ctx(spoor: "senioren-b-schema12", origineel: "2027-03-27");

        var uitkomst = Beoordeel(ctx, "2027-03-29", "2026-12-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Onbekend);
        uitkomst.Akkoord.Should().Be(AkkoordNodig.Tegenstander | AkkoordNodig.Knvb);
    }

    [Fact]
    public void GewoneWoensdagZonderRij_BlijftPassen()
    {
        var uitkomst = Beoordeel(Ctx(spoor: "senioren-b-schema12", origineel: "2027-03-27"), "2027-03-31", "2026-12-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Past);
        uitkomst.Reden.Should().NotContain("Feestdag");
    }

    [Fact]
    public void FeestdagMetRij_VolgtDeRij()
    {
        var kalender = Kalender("junioren-b");
        kalender = kalender with { Dagen = [.. kalender.Dagen, new SpoorDag(D("2027-03-29"), KalenderDagtype.Vrij, null)] };
        var ctx = Ctx(TeamCategorie.B, "JO13", "Hoofdklasse", "JO13 Hoofdklasse", "junioren-b", "2027-03-27");

        var uitkomst = Beoordeel(ctx, "2027-03-29", "2026-12-01", kalender);

        uitkomst.Reden.Should().Contain("KNVB-vrij weekend");
        uitkomst.Reden.Should().NotContain("Feestdag");
    }
}
