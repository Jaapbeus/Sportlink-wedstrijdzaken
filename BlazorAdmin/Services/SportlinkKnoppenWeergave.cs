using BlazorAdmin.Models;

namespace BlazorAdmin.Services;

/// <summary>Welke Sportlink-knoppen een Planning-regel toont (#2022).</summary>
public enum SportlinkKnoppenModus
{
    /// <summary><i>Toon</i> en <i>Open in Sportlink</i>, zoals altijd.</summary>
    Alle,

    /// <summary>Alleen <i>Open in Sportlink</i>, direct via het ID van het gekoppelde veldplanner-blok.</summary>
    AlleenOpenen,

    /// <summary>Geen knoppen: het wedstrijdnummer is niet eenduidig en de regel is niet aan een Sportlink-blok gekoppeld.</summary>
    Geen
}

/// <summary>
/// Beslist per regel welke Sportlink-knoppen zichtbaar zijn (#2022). Bij een dubbel wedstrijdnummer kan het endpoint het
/// Sportlink-ID niet bepalen, en hetzelfde pad levert dat ID ook aan de schrijfacties van het paneel: dan verdwijnt <i>Toon</i> en
/// blijft alleen <i>Open in Sportlink</i> over voor een regel die aan een Sportlink-blok gekoppeld is.
/// </summary>
public static class SportlinkKnoppenWeergave
{
    /// <summary>Uitleg bij een regel zonder knoppen, voor de tooltip.</summary>
    public const string GeenKnoppenToelichting =
        "Meerdere wedstrijden hebben hetzelfde wedstrijdnummer en deze regel is niet eenduidig aan Sportlink gekoppeld: geen Sportlink-acties";

    public static SportlinkKnoppenModus Bepaal(VeldbezettingItemDto item)
    {
        if (!item.NummerDubbel) return SportlinkKnoppenModus.Alle;
        return string.IsNullOrWhiteSpace(item.SportlinkDeeplinkId) ? SportlinkKnoppenModus.Geen : SportlinkKnoppenModus.AlleenOpenen;
    }
}
