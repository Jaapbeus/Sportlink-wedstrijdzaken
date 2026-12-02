using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Services;

/// <summary>
/// Bewerkstand van één team op de pagina "Teamkenmerken" (#2032): de opgeslagen waarden plus wat de gebruiker
/// heeft ingesteld. Een lege keuze volgt het automatisch gevonden bewijs.
/// </summary>
public sealed class TeamkenmerkRij
{
    public const string LeegLabel = "Volg Sportlink";
    public const string AutomatischeRegio = "automatisch";

    public TeamkenmerkRij(TeamKenmerkDto opgeslagen)
    {
        Opgeslagen = opgeslagen;
        Categorie = OpgeslagenCategoriekeuze;
        SnipperdagGebruikt = opgeslagen.SnipperdagGebruikt;
        KalenderRegio = OpgeslagenRegiokeuze;
    }

    public TeamKenmerkDto Opgeslagen { get; private set; }

    /// <summary>De gekozen categorie: <c>""</c> (leeg), <c>"A"</c> of <c>"B"</c>.</summary>
    public string Categorie { get; set; }

    public string KalenderRegio { get; set; }
    private string OpgeslagenCategoriekeuze => Opgeslagen.CategorieKeuze == "sportlink" ? "" : Normaliseer(Opgeslagen.Categorie);
    private string OpgeslagenRegiokeuze => Opgeslagen.RegioKeuze switch
    {
        "sportlink" => "", "clubstandaard" => "clubstandaard",
        _ => Opgeslagen.KalenderRegio ?? AutomatischeRegio
    };
    public bool CategorieVastzetten { get; set; }
    public bool RegioVastzetten { get; set; }
    public bool KanCategorieVastzetten => Opgeslagen.CategorieKeuze is null && Categorie.Length > 0 && !CategorieGewijzigd;
    public bool HeeftAutomatischeRegio => OpgeslagenRegiokeuze == AutomatischeRegio;
    public bool KanRegioVastzetten => Opgeslagen.RegioKeuze is null && Opgeslagen.KalenderRegio is not null && !RegioGewijzigd;
    public bool RegioGewijzigd => RegioVastzetten || KalenderRegio != OpgeslagenRegiokeuze;
    public string? RegioVoorOpslaan => KalenderRegio is "" or "clubstandaard" or AutomatischeRegio ? null : KalenderRegio;

    public bool SnipperdagGebruikt { get; set; }

    /// <summary>Een snipperdag geldt alleen voor categorie B (#2045): bij de gekozen categorie A staat het vakje uit; een aangevinkte waarde blijft zichtbaar.</summary>
    public bool SnipperdagUitgeschakeld => (Categorie.Length == 0 ? Opgeslagen.ActieveIndeling?.Categorie : Categorie) == "A";
    public bool Bezig { get; set; }
    public string? Fout { get; set; }
    public string? Melding { get; set; }

    public bool CategorieGewijzigd => CategorieVastzetten || Categorie != OpgeslagenCategoriekeuze;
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

    public TeamFaseKeuzeAanvraag MaakFaseKeuze(string seizoen) => new()
    {
        Seizoen = seizoen,
        CategorieKeuze = CategorieGewijzigd ? (Categorie.Length == 0 ? "sportlink" : "handmatig") : null,
        Categorie = CategorieGewijzigd ? CategorieVoorOpslaan : null,
        RegioKeuze = RegioGewijzigd ? KalenderRegio switch
            { "" => "sportlink", "clubstandaard" => "clubstandaard", _ => "handmatig" } : null,
        KalenderRegio = RegioGewijzigd ? RegioVoorOpslaan : null
    };

    public static string FaseTekst(TeamFaseIndelingDto fase) =>
        fase.Fase.HasValue ? TeamroosterWeergave.FaseTekst(fase.Fase, fase.Reeks) : fase.Reeks ?? "Jaarcompetitie";

    public static string BronTekst(string? bron) => bron switch
    {
        "sportlink" => "Sportlink", "knvb" => "KNVB-regel", "handmatig" => "Handmatig",
        "clubstandaard" => "Clubstandaard", "conflict" => "Tegenstrijdig bewijs", _ => "Onbekend"
    };

    public void NeemOpgeslagenKeuzeOver(TeamFaseKeuzeAanvraag keuze)
    {
        if (keuze.CategorieKeuze is not null)
        {
            CategorieVastzetten = false;
            Opgeslagen.CategorieKeuze = keuze.CategorieKeuze;
            if (keuze.Categorie is not null) Opgeslagen.Categorie = keuze.Categorie;
        }
        if (keuze.RegioKeuze is not null)
        {
            RegioVastzetten = false;
            Opgeslagen.RegioKeuze = keuze.RegioKeuze;
            Opgeslagen.KalenderRegio = keuze.KalenderRegio;
        }
    }

    /// <summary>Neemt de opgeslagen waarden over na een gelukte PUT.</summary>
    public void MarkeerOpgeslagen(bool categorieOpgeslagen, bool snipperdagOpgeslagen)
    {
        if (categorieOpgeslagen) Opgeslagen.Categorie = CategorieVoorOpslaan;
        if (snipperdagOpgeslagen) Opgeslagen.SnipperdagGebruikt = SnipperdagGebruikt;
    }

    /// <summary>Zet de bewerking terug naar de opgeslagen waarden (na een geweigerde opslag).</summary>
    public void Herstel()
    {
        CategorieVastzetten = false;
        RegioVastzetten = false;
        Categorie = OpgeslagenCategoriekeuze;
        SnipperdagGebruikt = Opgeslagen.SnipperdagGebruikt;
        KalenderRegio = OpgeslagenRegiokeuze;
    }

    /// <summary>Foutmelding bij een geweigerde of mislukte opslag; 403 krijgt de rolboodschap.</summary>
    public static string FoutTekst(int statusCode, string? serverFout) => statusCode == 403
        ? "Alleen een beheerder of wedstrijdzaken mag de teamkenmerken wijzigen."
        : serverFout ?? "Opslaan mislukt.";
}
