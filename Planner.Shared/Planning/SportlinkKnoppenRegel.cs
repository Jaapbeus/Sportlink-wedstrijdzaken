using Planner.Shared.Integrations.SportlinkClub;

namespace Planner.Shared.Planning;

/// <summary>
/// Welke Sportlink-knoppen de Planning bij een eigen regel mag tonen (#2022).
/// </summary>
/// <param name="NummerDubbel">Het wedstrijdnummer van de regel komt die dag vaker voor en de regel heeft geen geverifieerd
/// <c>PublicMatchId</c>. De knoppen die dat ID opzoeken (<i>Toon</i> en de zoekende <i>Open in Sportlink</i>) kunnen dan niet
/// slagen en horen niet getoond te worden: hetzelfde pad levert het ID ook aan de schrijfacties van het paneel.</param>
/// <param name="DeeplinkPublicMatchId">Alleen bij <paramref name="NummerDubbel"/> en een regel die aan een Sportlink-blok
/// gekoppeld is: het <c>PublicMatchId</c> van dat blok, waarmee <i>Open in Sportlink</i> (alleen lezen, nieuw tabblad) direct
/// mag openen. Anders <c>null</c>.</param>
public readonly record struct SportlinkKnoppen(bool NummerDubbel, string? DeeplinkPublicMatchId)
{
    /// <summary>Geen beperking: de knoppen werken zoals altijd.</summary>
    public static SportlinkKnoppen Geen => new(false, null);
}

/// <summary>
/// Bepaalt per eigen regel of de Sportlink-knoppen beperkt moeten worden omdat het wedstrijdnummer niet eenduidig is (#2022).
/// <para>
/// <b>Waarom.</b> De knoppen werken op de eigen wedstrijdcode. Het endpoint zoekt daarbij eerst in de geverifieerde cache en
/// vraagt anders het dagoverzicht van Sportlink op, waar <see cref="SportlinkPublicMatchIdKoppeling.VindEenduidigeMatch"/> bij
/// een dubbel wedstrijdnummer bewust niets kiest. Zo'n regel krijgt dus nooit een <c>PublicMatchId</c> en de knoppen geven een
/// misleidende 404. Het ID dat het endpoint levert wordt bovendien ook gebruikt voor de schrijfacties (kleedkamers, veld,
/// officials, wijzigingsverzoek); een ID dat op veld en tijd gegokt is hoort daar nooit terecht te komen.
/// </para>
/// <para>
/// <b>Regel.</b> Een regel is beperkt als haar nummer vaker voorkomt (bij de eigen regels of bij de blokken van de veldplanner)
/// én zij geen geverifieerd <c>PublicMatchId</c> heeft: een geverifieerd ID werkt via de cache zoals altijd. Is zo'n regel aan een
/// Sportlink-blok gekoppeld, dan mag alleen <i>Open in Sportlink</i> blijven, via het ID van dat blok.
/// </para>
/// </summary>
public static class SportlinkKnoppenRegel
{
    /// <param name="eigen">De eigen regels, in dezelfde volgorde als <paramref name="koppeling"/> verwijst.</param>
    /// <param name="blokken">De Sportlink-veldplanner voor die dag.</param>
    /// <param name="koppeling">Het resultaat van <see cref="SportlinkVeldplannerKoppeling.Koppel"/>.</param>
    /// <returns>Per eigen regel de knoppenbeperking, op dezelfde index.</returns>
    public static IReadOnlyList<SportlinkKnoppen> Bepaal(
        IReadOnlyList<EigenSleutel> eigen, IReadOnlyList<SportlinkVeldplannerBlok> blokken,
        IReadOnlyDictionary<int, SportlinkVeldplannerBlok> koppeling)
    {
        var perNummer = new Dictionary<long, int>();
        foreach (var nummer in eigen.Where(e => e.Wedstrijdnummer != null).Select(e => e.Wedstrijdnummer!.Value))
            perNummer[nummer] = perNummer.GetValueOrDefault(nummer) + 1;
        var blokkenPerNummer = new Dictionary<long, int>();
        foreach (var nummer in blokken.Where(b => b.ExternalMatchId != null).Select(b => b.ExternalMatchId!.Value))
            blokkenPerNummer[nummer] = blokkenPerNummer.GetValueOrDefault(nummer) + 1;

        var resultaat = new SportlinkKnoppen[eigen.Count];
        for (var i = 0; i < eigen.Count; i++)
        {
            var sleutel = eigen[i];
            var dubbel = sleutel.Wedstrijdnummer is { } nummer
                && string.IsNullOrWhiteSpace(sleutel.PublicMatchId)
                && (perNummer[nummer] > 1 || blokkenPerNummer.GetValueOrDefault(nummer) > 1);
            if (!dubbel) { resultaat[i] = SportlinkKnoppen.Geen; continue; }

            var deeplink = koppeling.TryGetValue(i, out var blok) && !string.IsNullOrWhiteSpace(blok.PublicMatchId)
                ? blok.PublicMatchId : null;
            resultaat[i] = new SportlinkKnoppen(true, deeplink);
        }
        return resultaat;
    }
}
