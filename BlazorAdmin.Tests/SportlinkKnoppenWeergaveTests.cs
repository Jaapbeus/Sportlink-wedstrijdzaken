using System.Text.Json;
using AwesomeAssertions;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Microsoft.JSInterop;
using Xunit;

namespace BlazorAdmin.Tests;

/// <summary>
/// #2022: bij een dubbel wedstrijdnummer toont de Planning niet de knoppen die een Sportlink-ID moeten opzoeken (hetzelfde pad
/// levert dat ID ook aan de schrijfacties van het paneel), en alleen een aan een Sportlink-blok gekoppelde regel houdt
/// <i>Open in Sportlink</i>, via het ID van dat blok.
/// </summary>
public class SportlinkKnoppenWeergaveTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private static VeldbezettingItemDto Item(bool dubbel, string? deeplink = null)
        => new() { WedstrijdCode = 1, Wedstrijd = "A - B", TeamNaam = "A", NummerDubbel = dubbel, SportlinkDeeplinkId = deeplink };

    [Fact]
    public void EenduidigNummer_ToontAlleKnoppen()
        => SportlinkKnoppenWeergave.Bepaal(Item(false)).Should().Be(SportlinkKnoppenModus.Alle);

    [Fact]
    public void DubbelNummerZonderGekoppeldBlok_ToontGeenKnoppen()
        => SportlinkKnoppenWeergave.Bepaal(Item(true)).Should().Be(SportlinkKnoppenModus.Geen);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void DubbelNummerMetLeegId_ToontGeenKnoppen(string leeg)
        => SportlinkKnoppenWeergave.Bepaal(Item(true, leeg)).Should().Be(SportlinkKnoppenModus.Geen);

    [Fact]
    public void DubbelNummerMetGekoppeldBlok_ToontAlleenOpenen_NooitToon()
        => SportlinkKnoppenWeergave.Bepaal(Item(true, "M-BLOK")).Should().Be(SportlinkKnoppenModus.AlleenOpenen,
            "Toon opent het paneel met schrijfacties en valt dus weg");

    [Fact]
    public void EenduidigNummerMetEenAfgeleidId_BlijftGewoonAlleKnoppen()
        => SportlinkKnoppenWeergave.Bepaal(Item(false, "M-BLOK")).Should().Be(SportlinkKnoppenModus.Alle,
            "alleen NummerDubbel beperkt; het ID alleen verandert niets");

    [Fact]
    public void OudAntwoordZonderDeNieuweVelden_IsOnbeperkt()
    {
        var item = JsonSerializer.Deserialize<VeldbezettingItemDto>(
            """{ "wedstrijdCode": 1, "wedstrijd": "A - B", "teamNaam": "A" }""", Web)!;

        SportlinkKnoppenWeergave.Bepaal(item).Should().Be(SportlinkKnoppenModus.Alle, "een oudere server kent de velden niet");
    }

    [Fact]
    public void NieuwAntwoord_LeestDeBeperkingEnHetId()
    {
        var item = JsonSerializer.Deserialize<VeldbezettingItemDto>(
            """{ "wedstrijdCode": 1, "wedstrijd": "A - B", "teamNaam": "A", "nummerDubbel": true, "sportlinkDeeplinkId": "M-BLOK" }""", Web)!;

        item.NummerDubbel.Should().BeTrue();
        item.SportlinkDeeplinkId.Should().Be("M-BLOK");
        SportlinkKnoppenWeergave.Bepaal(item).Should().Be(SportlinkKnoppenModus.AlleenOpenen);
    }

    [Fact]
    public async Task OpenInSportlinkMetId_OpentAlleenEenTabbladMetDeWedstrijdUrl()
    {
        var js = new VastleggendeJs();

        await new SportlinkActieKolomState().OpenInSportlinkMetIdAsync("a/b?c", js);

        js.Aanroepen.Should().ContainSingle().Which.Should().Be(
            ("blazorHelpers.openInNewTab", "https://clubweb.sportlink.com/competition-affairs/match-details/a%2Fb%3Fc"));
    }

    private sealed class VastleggendeJs : IJSRuntime
    {
        public List<(string Id, string Url)> Aanroepen { get; } = new();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            Aanroepen.Add((identifier, (string)args![0]!));
            return default;
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
