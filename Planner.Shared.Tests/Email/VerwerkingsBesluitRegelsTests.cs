using AwesomeAssertions;
using Planner.Shared.Email;
using Xunit;

namespace Planner.Shared.Tests.Email;

/// <summary>
/// Regelvolgorde van het idempotentiebesluit (#712/#716), sinds #1650 eenmalig in Planner.Shared.
/// De vertaling van de tier-eigen stand staat in de EmailIdempotentieTests van de tiers.
/// </summary>
public class VerwerkingsBesluitRegelsTests
{
    [Fact]
    public void Definitief_GaatVoorAlleAndereRegels()
        => VerwerkingsBesluitRegels.BepaalVoorBestaandeRij(isDefinitief: true, verzendPogingOnbeslist: true, pogingen: 99)
            .Should().Be(VerwerkingsBesluit.OverslaanAlAfgerond);

    [Fact]
    public void OnbeslisteVerzendpoging_GaatVoorDePogingengrens()
        => VerwerkingsBesluitRegels.BepaalVoorBestaandeRij(false, true, VerwerkingsBesluitRegels.MaxPogingen)
            .Should().Be(VerwerkingsBesluit.OnbeslistNaVerzendPoging);

    [Theory]
    [InlineData(0, VerwerkingsBesluit.HerhaalVerwerking)]
    [InlineData(2, VerwerkingsBesluit.HerhaalVerwerking)]
    [InlineData(3, VerwerkingsBesluit.OpgevenNaMaxPogingen)]
    [InlineData(7, VerwerkingsBesluit.OpgevenNaMaxPogingen)]
    public void Pogingengrens_BepaaltHerhalenOfOpgeven(int pogingen, VerwerkingsBesluit verwacht)
        => VerwerkingsBesluitRegels.BepaalVoorBestaandeRij(false, false, pogingen).Should().Be(verwacht);

    [Fact]
    public void MaxPogingen_IsDrie() => VerwerkingsBesluitRegels.MaxPogingen.Should().Be(3);

    [Theory]
    [InlineData("AntwoordVerstuurd", false, true)]
    [InlineData("GeenAntwoordNodig", false, true)]
    [InlineData("BuitenScope", false, true)]
    [InlineData("Fout", false, false)]
    [InlineData("Onbekend", false, false)]
    [InlineData("fout", false, false)]
    [InlineData("Fout", true, true)]
    [InlineData("Onbekend", true, true)]
    public void DefinitieveStatus_BehoudtEnumParsingEnVerzendvlag(
        string status, bool verzonden, bool verwacht)
        => VerwerkingsBesluitRegels.IsDefinitief(verzonden, status).Should().Be(verwacht);

    [Fact]
    public void VolledigBesluit_BewaartPrioriteitVanOnbeslisteVerzendpoging()
        => VerwerkingsBesluitRegels.Bepaal(false, "Fout", true, VerwerkingsBesluitRegels.MaxPogingen)
            .Should().Be(VerwerkingsBesluit.OnbeslistNaVerzendPoging);

    // #2107: een alleen geregistreerde rij (BuitenScope, nul pogingen) is nooit verwerkt.
    [Fact]
    public void AlleenGeregistreerdAfgevallenBericht_WordtBijOpnieuwAanbiedenAlsnogVerwerkt()
        => VerwerkingsBesluitRegels.Bepaal(false, "BuitenScope", false, 0).Should().Be(VerwerkingsBesluit.HerhaalVerwerking);

    [Theory]
    [InlineData(false, "BuitenScope", 1)]
    [InlineData(true, "BuitenScope", 0)]
    [InlineData(false, "GeenAntwoordNodig", 0)]
    [InlineData(false, "AntwoordVerstuurd", 0)]
    public void AndereDefinitieveRijen_BlijvenOvergeslagen(bool antwoordVerstuurd, string status, int pogingen)
        => VerwerkingsBesluitRegels.Bepaal(antwoordVerstuurd, status, false, pogingen)
            .Should().Be(VerwerkingsBesluit.OverslaanAlAfgerond);
}
