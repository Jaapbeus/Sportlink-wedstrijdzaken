using System.Globalization;
using BlazorAdmin.Models;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Services;

/// <summary>
/// Teksten en kleine presentatieregels van de pagina "Teamrooster" (#2032), als pure functies zodat ze zonder
/// Blazor te testen zijn. Alle waarden komen uit <c>TeamRoosterResponse</c>; onbekende waarden worden getoond
/// zoals ze binnenkomen, nooit geraden.
/// </summary>
public static class TeamroosterWeergave
{
    private static readonly CultureInfo Nl = new("nl-NL");

    /// <summary>Een snipperdag geldt alleen voor categorie B (#2045): bij een team van categorie A staat het vakje uit, een aangevinkte waarde blijft zichtbaar.</summary>
    public static bool SnipperdagUitgeschakeld(string? categorie)
        => string.Equals(categorie?.Trim(), "A", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Categorie met herkomst: "A (handmatig)", "B (handmatig)", "B (standaard)". Een leeg veld
    /// of een onbekende bron zonder categorie telt als "B (standaard)".
    /// </summary>
    public static string CategorieTekst(string? categorie, bool isStandaard, string? bron = null)
    {
        if (string.IsNullOrWhiteSpace(categorie) || (isStandaard && string.IsNullOrWhiteSpace(bron)))
            return "B (standaard)";
        var letter = categorie.Trim().ToUpperInvariant();
        return bron switch
        {
            "handmatig" => $"{letter} (handmatig)",
            "sportlink" => $"{letter} (Sportlink)",
            "knvb" => $"{letter} (KNVB-regel)",
            "standaard" => $"{letter} (standaard)",
            _ => isStandaard ? $"{letter} (standaard)" : letter,
        };
    }

    /// <summary>
    /// Hint naast "B (standaard)" als Sportlink een A-categorie meldt terwijl de categorie niet handmatig is gezet.
    /// </summary>
    public static string? CategorieHint(bool sportlinkMeldtCategorieA, string? bron) =>
        sportlinkMeldtCategorieA && bron is null or "standaard"
            ? "Sportlink meldt A-cat; stel de categorie in bij Teamkenmerken."
            : null;

    public static string SituatieTekst(string? situatie) => situatie switch
    {
        "verplaatsen" => "Verplaatsen",
        "inhalen" => "Inhalen",
        _ => "Nog geen wedstrijd gekozen",
    };

    public static string WieBeslistTekst(string? wieBeslist) => wieBeslist switch
    {
        "clubs" => "De clubs onderling",
        "knvb" => "De KNVB",
        "onbekend" => "Onbekend",
        _ => "–",
    };

    public static string KalenderStatusTekst(string? status) => status switch
    {
        "gecontroleerd" => "Gecontroleerd",
        "concept" => "Concept, nog niet gecontroleerd",
        "alleen-startdatum" => "Startdatum bekend, verplaatsingsregels nog onbekend",
        "ontbreekt" => "Ontbreekt",
        _ => "Onbekend",
    };

    public static string FaseTekst(int? fase, string? reeks)
    {
        if (!fase.HasValue) return "–";
        return string.IsNullOrWhiteSpace(reeks) ? $"Fase {fase}" : $"Fase {fase} ({reeks})";
    }

    /// <summary>Datum als "za 3 okt 2026"; een onleesbare waarde komt ongewijzigd terug.</summary>
    public static string DatumTekst(string? datum)
    {
        var d = TeamroosterTijd.ParseDatum(datum);
        return d.HasValue ? d.Value.ToString("ddd d MMM yyyy", Nl) : (datum ?? "–");
    }

    /// <summary>Ouderdom van de gegevens in lokale tijd; <c>null</c> = nooit bijgewerkt of buiten de dekking.</summary>
    public static string BijgewerktTekst(DateTimeOffset? bijgewerktOp, TimeZoneInfo? zone = null)
    {
        if (!bijgewerktOp.HasValue) return "Niet bijgewerkt of ouder dan 48 uur";
        var lokaal = TimeZoneInfo.ConvertTime(bijgewerktOp.Value, zone ?? TimeZoneInfo.Local);
        return lokaal.ToString("d MMM yyyy HH:mm", Nl);
    }

    public static string DagStatusTekst(TeamRoosterDagDto dag) => dag.Status switch
    {
        "vrij" => "VRIJ",
        "bezet" => "Bezet",
        "programma-onbekend" => "Programma onbekend",
        _ => dag.Status ?? "–",
    };

    /// <summary>Eén regel per wedstrijd: "Thuis tegen X · 14:30 · Veld 2 · Competitie".</summary>
    public static string WedstrijdTekst(TeamRoosterWedstrijdDto w)
    {
        var richting = w.ThuisUit switch
        {
            "thuis" => "Thuis tegen",
            "uit" => "Uit bij",
            _ => "Tegen",
        };
        var delen = new List<string> { $"{richting} {w.Tegenstander}" };
        if (!string.IsNullOrWhiteSpace(w.AanvangsTijd)) delen.Add(w.AanvangsTijd!);
        var plek = !string.IsNullOrWhiteSpace(w.Veld) ? w.Veld : w.Accommodatie;
        if (!string.IsNullOrWhiteSpace(plek)) delen.Add(plek!);
        var type = w.Type switch
        {
            "beker" => "Beker",
            "oefenwedstrijd" => "Oefenwedstrijd",
            _ => w.Competitie,
        };
        if (!string.IsNullOrWhiteSpace(type)) delen.Add(type!);
        if (w.Status is "afgelast" or "gestaakt") delen.Add(w.Status!);
        return string.Join(" · ", delen);
    }

    /// <summary>Label van de wedstrijdkeuze: datum, wedstrijd en eventueel de status.</summary>
    public static string KeuzeTekst(TeamRoosterWedstrijdDto w) =>
        $"{DatumTekst(w.Datum)} · {WedstrijdTekst(w)}";

    public static string AkkoordTekst(string akkoord) => akkoord switch
    {
        "tegenstander" => "Akkoord tegenstander",
        "knvb" => "Akkoord KNVB",
        "thuisclub" => "Akkoord thuisclub",
        "melden-bij-knvb" => "Melden bij de KNVB",
        _ => akkoord,
    };

    public static string KnvbOordeelTekst(string? oordeel) => oordeel switch
    {
        "past" => "Past",
        "past-niet" => "Past niet",
        _ => "Onbekend",
    };

    /// <summary>Weergave van de veldkolom: hoofdtekst plus losse notities.</summary>
    public sealed record VeldWeergave(string Hoofd, IReadOnlyList<string> Notities, string Soort);

    public static VeldWeergave VeldTekst(TeamRoosterVeldDto? veld)
    {
        if (veld is null) return new("–", [], "geen");
        var notities = new List<string>();
        var plek = VeldPlek(veld);

        string hoofd;
        switch (veld.Oordeel)
        {
            case "slot":
                hoofd = plek;
                if (veld.AfwijkendVanGebruikelijk) notities.Add("Tijd wijkt af van de gebruikelijke aanvangstijd");
                break;
            case "voorlopig":
                hoofd = plek;
                notities.Add("Voorlopig");
                break;
            case "vol":
                hoofd = "Geen veld beschikbaar";
                break;
            case "uitwedstrijd":
                hoofd = "Uitwedstrijd";
                notities.Add("De thuisclub bevestigt veld en tijd");
                break;
            default:
                hoofd = "Veld nog niet gecontroleerd";
                break;
        }
        if (veld.MogelijkAlsOefenwedstrijdWijkt) notities.Add("Mogelijk als de oefenwedstrijd wijkt");
        if (!string.IsNullOrWhiteSpace(veld.Reden)) notities.Add(veld.Reden!);
        return new(hoofd, notities, veld.Oordeel ?? "niet-gecontroleerd");
    }

    private static string VeldPlek(TeamRoosterVeldDto veld)
    {
        var naam = string.IsNullOrWhiteSpace(veld.VeldNaam) ? "Veld onbekend" : veld.VeldNaam!;
        return string.IsNullOrWhiteSpace(veld.AanvangsTijd) ? naam : $"{naam} · {veld.AanvangsTijd}";
    }
}

/// <summary>Parsen van de tekstdatums en -tijden van het teamrooster-antwoord.</summary>
public static class TeamroosterTijd
{
    /// <summary>
    /// Leest <c>yyyy-MM-dd</c>; een langere tekst (met tijdstip) telt via de eerste tien tekens.
    /// <c>null</c> als de waarde geen datum is.
    /// </summary>
    public static DateOnly? ParseDatum(string? tekst)
    {
        if (string.IsNullOrWhiteSpace(tekst)) return null;
        var kop = tekst.Trim();
        if (kop.Length > 10) kop = kop[..10];
        return DateOnly.TryParseExact(kop, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d
            : null;
    }
}
