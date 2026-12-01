using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>#2032 (§5.13): in aanvraag, geen open verzoek, niet gecontroleerd. Een mislukte raadpleging is nooit "geen verzoek".</summary>
public class WijzigingsverzoekMarkeringTests
{
    private static SportlinkChangeRequestDto Verzoek(long? code, string groep = "OPEN", string? gevraagdeDatum = null) => new()
    {
        StatusGroep = groep,
        Wedstrijd = code is null ? null : new SportlinkWedstrijdContextDto { Wedstrijdcode = code.Value },
        RequestData = new SportlinkChangeRequestDataDto { RequestedDate = gevraagdeDatum },
    };

    [Fact]
    public void MislukteRaadpleging_IsNietGecontroleerd_NooitGeenOpenVerzoek()
    {
        WijzigingsverzoekMarkering.Bepaal(null, 100).Should().Be(VerzoekControle.NietGecontroleerd);
    }

    [Fact]
    public void GeluktMetOpenVerzoekVoorDeWedstrijd_IsInAanvraag()
    {
        WijzigingsverzoekMarkering.Bepaal([Verzoek(100), Verzoek(200)], 100).Should().Be(VerzoekControle.InAanvraag);
    }

    [Fact]
    public void GeluktZonderVerzoekVoorDeWedstrijd_IsGeenOpenVerzoek()
    {
        WijzigingsverzoekMarkering.Bepaal([Verzoek(200)], 100).Should().Be(VerzoekControle.GeenOpenVerzoek);
        WijzigingsverzoekMarkering.Bepaal([], 100).Should().Be(VerzoekControle.GeenOpenVerzoek);
    }

    [Theory]
    [InlineData("ACCEPTED")]
    [InlineData("DENIED")]
    [InlineData("REVOKED")]
    public void AfgehandeldVerzoek_TeltNietAlsOpen(string groep)
    {
        WijzigingsverzoekMarkering.Bepaal([Verzoek(100, groep)], 100).Should().Be(VerzoekControle.GeenOpenVerzoek);
    }

    [Fact]
    public void OpenVerzoekZonderWedstrijdcontext_KanDezeWedstrijdNietUitsluiten()
    {
        WijzigingsverzoekMarkering.Bepaal([Verzoek(null)], 100).Should().Be(VerzoekControle.NietGecontroleerd);
    }

    [Fact]
    public void ZonderWedstrijdcode_IsNietGecontroleerd()
    {
        WijzigingsverzoekMarkering.Bepaal([Verzoek(100)], null).Should().Be(VerzoekControle.NietGecontroleerd);
    }

    [Fact]
    public void GevraagdeDatums_BevatAlleenDeOpenVerzoekenVanDezeWedstrijd()
    {
        var verzoeken = new List<SportlinkChangeRequestDto>
        {
            Verzoek(100, gevraagdeDatum: "2026-10-17"),
            Verzoek(100, gevraagdeDatum: "2026-10-24T00:00:00"),
            Verzoek(100, "DENIED", "2026-10-31"),
            Verzoek(200, gevraagdeDatum: "2026-11-07"),
            Verzoek(100, gevraagdeDatum: "onleesbaar"),
        };

        WijzigingsverzoekMarkering.GevraagdeDatums(verzoeken, 100)
            .Should().BeEquivalentTo([new DateOnly(2026, 10, 17), new DateOnly(2026, 10, 24)]);
        WijzigingsverzoekMarkering.GevraagdeDatums(null, 100).Should().BeEmpty();
    }

    [Theory]
    [InlineData(VerzoekControle.InAanvraag, "in aanvraag")]
    [InlineData(VerzoekControle.GeenOpenVerzoek, "geen open verzoek")]
    [InlineData(VerzoekControle.NietGecontroleerd, "niet gecontroleerd")]
    public void Tekst_GeeftDeVasteLabels(VerzoekControle controle, string verwacht)
    {
        WijzigingsverzoekMarkering.Tekst(controle).Should().Be(verwacht);
    }
}
