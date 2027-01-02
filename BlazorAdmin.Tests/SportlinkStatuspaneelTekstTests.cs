using AwesomeAssertions;
using BlazorAdmin.Models;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2114: het statuspaneel toonde "Afwijking:" en "laatst ververst" zonder inhoud.</summary>
public class SportlinkStatuspaneelTekstTests
{
    [Theory]
    [InlineData(true, null, null, "OK")]
    [InlineData(false, "Home, Away", "Contractvorm afwijkend: Home, Away", "Afwijking: Home, Away")]
    [InlineData(false, null, "Timeout bij token endpoint", "Niet gelukt: Timeout bij token endpoint")]
    [InlineData(false, "", null, "Niet gelukt (geen foutmelding vastgelegd)")]
    public void ContractCheck_toont_altijd_een_inhoudelijke_uitkomst(
        bool isOk, string? velden, string? fout, string verwacht)
        => new SportlinkContractCheckDto { IsOk = isOk, AfwijkendeVelden = velden, FoutmeldingSamenvatting = fout }
            .Uitkomst.Should().Be(verwacht);

    [Fact]
    public void Zonder_bekend_verversmoment_staat_er_geen_tekst()
        => new SportlinkExtensieHealthRolDto { Gekoppeld = true }.VerversTekst.Should().BeEmpty();

    [Fact]
    public void Met_bekend_verversmoment_staat_de_datum_erbij()
    {
        var op = new DateTime(2027, 1, 2, 10, 0, 0, DateTimeKind.Utc);

        new SportlinkExtensieHealthRolDto { Gekoppeld = true, LaatstVerverstOp = op }.VerversTekst
            .Should().Be($" — laatst ververst {op.ToLocalTime():dd-MM-yyyy HH:mm}");
    }
}
