using Planner.Shared.Integrations.SportlinkClub;

namespace Planner.Shared.Planning;

/// <summary>
/// Voegt de Planning (onze eigen wedstrijden) samen met de veldplanner van Sportlink (#1582).
/// <para>
/// <b>Sportlink is leidend</b> voor wedstrijden, aanvangstijden, speelduur en velden (zie
/// <c>docs/ARCHITECTUUR.md</c>, "Sportlink is de bron van waarheid"). Waar Sportlink bereikbaar is bepaalt de
/// veldplanner dus wat de Planning toont:
/// <list type="bullet">
/// <item>een eigen regel met een Sportlink-blok neemt veld, tijd, duur en afmeting van dat blok over;</item>
/// <item>een Sportlink-blok zonder eigen regel wordt zelf een regel — bijvoorbeeld een wedstrijd van een andere club
/// op hetzelfde park, die de velden wel bezet maar niet in onze database staat;</item>
/// <item>een eigen regel die Sportlink niet kent blijft staan maar krijgt de markering "niet in Sportlink":
/// een afwijking is zichtbaar, nooit stil.</item>
/// </list>
/// Is Sportlink niet bereikbaar (<paramref name="blokken"/> is <c>null</c>), dan blijft de Planning ongewijzigd.
/// </para>
/// <para>
/// Generiek over het regeltype omdat beide databasetiers hun eigen regelmodel hebben (record resp. class, zie
/// <see cref="Planner.Shared.Deel.IVeldbezettingRegel"/>); de regels staan dus één keer hier, niet per tier.
/// </para>
/// </summary>
public static class SportlinkVeldbezettingSamenvoeging
{
    /// <summary>Waarde van het veld <c>Bron</c> voor een regel waarvan veld, tijd en duur uit de Sportlink-veldplanner komen.</summary>
    public const string BronSportlink = "Sportlink";

    /// <summary>De onderdelen van een Sportlink-blok die een tier nodig heeft om er zelf een regel van te maken.</summary>
    public sealed record NieuweRegel(string Wedstrijd, string Thuis, string? Uit, string StartTijd, string Veld, int DuurMinuten, decimal Veldafmeting);

    /// <summary>Splitst het label van een Sportlink-blok; de tiers hoeven dat niet elk te doen.</summary>
    public static NieuweRegel VanBlok(SportlinkVeldplannerBlok blok)
    {
        var (thuis, uit) = SplitsWedstrijd(blok.Label);
        return new NieuweRegel(blok.Label, thuis, uit, blok.StartTijd, blok.Veld, blok.DuurMinuten, blok.Veldafmeting);
    }

    /// <summary>Het resultaat van <see cref="Voeg{T}"/>: de regels plus de aantallen per koppelingsuitkomst (#1774).</summary>
    public sealed record Samengevoegd<T>(IReadOnlyList<T> Regels, int Gekoppeld, int NietInSportlink, int AlleenInSportlink);

    /// <param name="eigen">De wedstrijden uit onze database voor die dag.</param>
    /// <param name="blokken">De Sportlink-veldplanner voor die dag, of <c>null</c> bij een terugval.</param>
    /// <param name="sleutel">De sleutels van een eigen regel (<c>PublicMatchId</c>, <c>wedstrijdnummer</c>) — nooit zijn naam (#1915).</param>
    /// <param name="overschrijf">Neemt de gegevens van een Sportlink-blok over in een eigen regel.</param>
    /// <param name="nieuw">Maakt een regel van een Sportlink-blok dat geen eigen regel heeft.</param>
    /// <param name="nietInSportlink">Markeert een eigen regel die Sportlink niet kent.</param>
    /// <param name="metKnoppen">Zet de beperking van de Sportlink-knoppen (#2022) op een eigen regel, zie
    /// <see cref="SportlinkKnoppenRegel"/>; <c>null</c> = de regels krijgen geen beperking.</param>
    /// <param name="sorteerTijd">De aanvangstijd van een regel, voor de volgorde van het resultaat.</param>
    /// <returns>De regels plus de aantallen per uitkomst, zodat een tier de koppelingskwaliteit kan loggen (#1774).
    /// Zonder blokken (terugval) blijven de regels dezelfde instantie en zijn alle aantallen nul; alleen met <paramref name="metKnoppen"/>
    /// worden de dubbele wedstrijdnummers uit de eigen regels alsnog beperkt (#2022), zonder een regel als afwezig te markeren.</returns>
    public static Samengevoegd<T> Voeg<T>(
        IReadOnlyList<T> eigen, IReadOnlyList<SportlinkVeldplannerBlok>? blokken,
        Func<T, EigenSleutel> sleutel,
        Func<T, SportlinkVeldplannerBlok, T> overschrijf,
        Func<SportlinkVeldplannerBlok, T> nieuw,
        Func<T, T> nietInSportlink,
        Func<T, string?> sorteerTijd,
        Func<T, SportlinkKnoppen, T>? metKnoppen = null)
    {
        var sleutels = eigen.Select(sleutel).ToList();
        if (blokken == null)
        {
            if (metKnoppen == null) return new Samengevoegd<T>(eigen, 0, 0, 0);

            // #2022: een dubbel nummer is ook zonder veldplanner uit de eigen regels vast te stellen; zonder blokken is er geen
            // deeplink en geen koppeling, en geen regel is "niet in Sportlink": Sportlink is dan gewoon niet geraadpleegd.
            var lokaal = SportlinkKnoppenRegel.Bepaal(sleutels, [], new Dictionary<int, SportlinkVeldplannerBlok>());
            return new Samengevoegd<T>(eigen.Select((regel, i) => metKnoppen(regel, lokaal[i])).ToList(), 0, 0, 0);
        }

        var koppeling = SportlinkVeldplannerKoppeling.Koppel(sleutels, blokken);
        var knoppen = metKnoppen == null ? null : SportlinkKnoppenRegel.Bepaal(sleutels, blokken, koppeling);
        var resultaat = new List<T>(eigen.Count + blokken.Count);
        for (var i = 0; i < eigen.Count; i++)
        {
            var regel = koppeling.TryGetValue(i, out var blok) ? overschrijf(eigen[i], blok) : nietInSportlink(eigen[i]);
            resultaat.Add(knoppen == null ? regel : metKnoppen!(regel, knoppen[i]));
        }

        // Referentie-vergelijking: twee blokken met dezelfde velden zijn nog steeds twee wedstrijden.
        var gebruikt = new HashSet<SportlinkVeldplannerBlok>(koppeling.Values, ReferenceEqualityComparer.Instance);
        var alleenSportlink = blokken.Where(b => !gebruikt.Contains(b)).Select(nieuw).ToList();
        resultaat.AddRange(alleenSportlink);

        var gesorteerd = resultaat.OrderBy(r => string.IsNullOrWhiteSpace(sorteerTijd(r)) ? "99:99" : sorteerTijd(r), StringComparer.Ordinal).ToList();
        return new Samengevoegd<T>(gesorteerd, koppeling.Count, eigen.Count - koppeling.Count, alleenSportlink.Count);
    }

    /// <summary>Splitst "Thuis - Uit"; zonder scheidingsteken is de uitploeg <c>null</c>.</summary>
    public static (string Thuis, string? Uit) SplitsWedstrijd(string? wedstrijd)
    {
        var tekst = wedstrijd ?? "";
        var i = tekst.IndexOf(" - ", StringComparison.Ordinal);
        return i < 0 ? (tekst.Trim(), null) : (tekst[..i].Trim(), tekst[(i + 3)..].Trim());
    }

    /// <summary>
    /// De tegenstander van <paramref name="teamNaam"/> in <paramref name="wedstrijd"/>: de andere kant van het label.
    /// De Planning toonde hier de uitploeg, zodat bij een uitwedstrijd de eigen ploeg in beide kolommen stond (#1582).
    /// Is niet vast te stellen welke kant het eigen team is, dan geldt <paramref name="uitteam"/>.
    /// </summary>
    public static string? Tegenstander(string? wedstrijd, string? teamNaam, string? uitteam)
    {
        var (thuis, uit) = SplitsWedstrijd(wedstrijd);
        if (uit == null || string.IsNullOrWhiteSpace(teamNaam)) return uitteam;

        var eigenThuis = SportlinkVeldplannerKoppeling.Normaliseer(teamNaam) == SportlinkVeldplannerKoppeling.Normaliseer(thuis);
        var eigenUit = SportlinkVeldplannerKoppeling.Normaliseer(teamNaam) == SportlinkVeldplannerKoppeling.Normaliseer(uit);
        // Geen exacte treffer: een ploegnaam met een extra clubvoorvoegsel telt alleen als precies één kant past.
        if (!eigenThuis && !eigenUit)
        {
            eigenThuis = SportlinkVeldplannerKoppeling.ZijnZelfdePloeg(teamNaam, thuis);
            eigenUit = SportlinkVeldplannerKoppeling.ZijnZelfdePloeg(teamNaam, uit);
        }
        if (eigenThuis == eigenUit) return uitteam ?? uit;
        return eigenThuis ? uit : thuis;
    }
}
