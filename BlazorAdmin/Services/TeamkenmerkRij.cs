using BlazorAdmin.Models;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Services;

/// <summary>
/// Bewerkstand van één team op de pagina "Teamkenmerken" (#2032): de opgeslagen waarden plus wat de gebruiker
/// heeft ingesteld. Een leeg categoriekeuzeveld telt als B en wordt getoond als "B (standaard)".
/// </summary>
public sealed class TeamkenmerkRij
{
    public const string LeegLabel = "B (standaard)";

    public TeamkenmerkRij(TeamKenmerkDto opgeslagen)
    {
        Opgeslagen = opgeslagen;
        Categorie = Normaliseer(opgeslagen.Categorie);
        SnipperdagGebruikt = opgeslagen.SnipperdagGebruikt;
        KalenderRegio = opgeslagen.KalenderRegio ?? "";
    }

    public TeamKenmerkDto Opgeslagen { get; private set; }

    /// <summary>De gekozen categorie: <c>""</c> (leeg), <c>"A"</c> of <c>"B"</c>.</summary>
    public string Categorie { get; set; }

    public string KalenderRegio { get; set; }
    public bool RegioGewijzigd => KalenderRegio != (Opgeslagen.KalenderRegio ?? "");
    public string? RegioVoorOpslaan => KalenderRegio.Length == 0 ? null : KalenderRegio;

    public bool SnipperdagGebruikt { get; set; }

    /// <summary>Een snipperdag geldt alleen voor categorie B (#2045): bij de gekozen categorie A staat het vakje uit; een aangevinkte waarde blijft zichtbaar.</summary>
    public bool SnipperdagUitgeschakeld => Categorie == "A";
    public bool Bezig { get; set; }
    public string? Fout { get; set; }
    public string? Melding { get; set; }

    public bool CategorieGewijzigd => Categorie != Normaliseer(Opgeslagen.Categorie);
    public bool SnipperdagGewijzigd => SnipperdagGebruikt != Opgeslagen.SnipperdagGebruikt;
    public bool IsGewijzigd => CategorieGewijzigd || SnipperdagGewijzigd || RegioGewijzigd;

    /// <summary>Body-waarde voor de categorie-PUT: <c>null</c> voor leeg.</summary>
    public string? CategorieVoorOpslaan => Categorie.Length == 0 ? null : Categorie;

    /// <summary>Alleen A of B is geldig; alles anders (ook onbekende waarden) telt als leeg.</summary>
    public static string Normaliseer(string? categorie)
    {
        var c = categorie?.Trim().ToUpperInvariant();
        return c is "A" or "B" ? c : "";
    }

    public static string CategorieLabel(string categorie) => categorie.Length == 0 ? LeegLabel : categorie;

    /// <summary>Neemt de opgeslagen waarden over na een gelukte PUT.</summary>
    public void MarkeerOpgeslagen(bool categorieOpgeslagen, bool snipperdagOpgeslagen)
    {
        if (categorieOpgeslagen) Opgeslagen.Categorie = CategorieVoorOpslaan;
        if (snipperdagOpgeslagen) Opgeslagen.SnipperdagGebruikt = SnipperdagGebruikt;
    }

    /// <summary>Zet de bewerking terug naar de opgeslagen waarden (na een geweigerde opslag).</summary>
    public void Herstel()
    {
        Categorie = Normaliseer(Opgeslagen.Categorie);
        SnipperdagGebruikt = Opgeslagen.SnipperdagGebruikt;
        KalenderRegio = Opgeslagen.KalenderRegio ?? "";
    }

    /// <summary>Foutmelding bij een geweigerde of mislukte opslag; 403 krijgt de rolboodschap.</summary>
    public static string FoutTekst(int statusCode, string? serverFout) => statusCode == 403
        ? "Alleen een beheerder of wedstrijdzaken mag de teamkenmerken wijzigen."
        : serverFout ?? "Opslaan mislukt.";
}
