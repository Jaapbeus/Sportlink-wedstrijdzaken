using BlazorAdmin.Models;

namespace BlazorAdmin.Services;

/// <summary>De drie uitkomsten van de wijzigingsverzoek-markering op het teamrooster (#2032, §5.13).</summary>
public enum VerzoekControle
{
    /// <summary>Geen rol, koppeling uit of het ophalen mislukte: er is niets vastgesteld.</summary>
    NietGecontroleerd,

    /// <summary>De raadpleging is gelukt en bevat deze wedstrijd niet.</summary>
    GeenOpenVerzoek,

    /// <summary>Er staat een open verzoek voor deze wedstrijd.</summary>
    InAanvraag,
}

/// <summary>
/// Bepaalt per wedstrijd of er een open wijzigingsverzoek is. <c>null</c> als verzoekenlijst betekent: de
/// raadpleging is niet gelukt (mislukt, geen toegang, koppeling uit). Dat telt nooit als "geen verzoek".
/// </summary>
public static class WijzigingsverzoekMarkering
{
    private static bool IsOpen(SportlinkChangeRequestDto v) => (v.StatusGroep ?? "UNKNOWN") == "OPEN";

    public static VerzoekControle Bepaal(IReadOnlyList<SportlinkChangeRequestDto>? verzoeken, long? wedstrijdcode)
    {
        if (verzoeken is null || wedstrijdcode is null) return VerzoekControle.NietGecontroleerd;
        var open = verzoeken.Where(IsOpen).ToList();
        if (open.Any(v => v.Wedstrijd?.Wedstrijdcode == wedstrijdcode)) return VerzoekControle.InAanvraag;

        // Een open verzoek zonder wedstrijdcontext is niet aan een wedstrijd te koppelen; dan kunnen we niet
        // uitsluiten dat het deze wedstrijd betreft en claimen we geen "geen open verzoek".
        return open.Any(v => v.Wedstrijd is null) ? VerzoekControle.NietGecontroleerd : VerzoekControle.GeenOpenVerzoek;
    }

    /// <summary>De gevraagde datums van de open verzoeken voor deze wedstrijd; die rijen krijgen "in aanvraag".</summary>
    public static IReadOnlySet<DateOnly> GevraagdeDatums(IReadOnlyList<SportlinkChangeRequestDto>? verzoeken, long? wedstrijdcode)
    {
        var datums = new HashSet<DateOnly>();
        if (verzoeken is null || wedstrijdcode is null) return datums;
        foreach (var v in verzoeken.Where(v => IsOpen(v) && v.Wedstrijd?.Wedstrijdcode == wedstrijdcode))
        {
            var datum = TeamroosterTijd.ParseDatum(v.RequestData?.RequestedDate);
            if (datum.HasValue) datums.Add(datum.Value);
        }
        return datums;
    }

    public static string Tekst(VerzoekControle controle) => controle switch
    {
        VerzoekControle.InAanvraag => "in aanvraag",
        VerzoekControle.GeenOpenVerzoek => "geen open verzoek",
        _ => "niet gecontroleerd",
    };
}
