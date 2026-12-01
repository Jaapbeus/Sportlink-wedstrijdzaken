using System.Security.Cryptography;
using System.Text;

namespace Planner.Shared.Teamrooster;

/// <summary>Een reguliere teamdeelname met bewijs uit wedstrijden van hetzelfde team, seizoen en dezelfde poule.</summary>
public sealed record TeamFaseBron(int TeamId, long TeamCode, string Seizoen, long? PouleCode,
    string? Competitie, string? Klasse, string? Poule, string? Leeftijd, string? Geslacht, string? Spelsoort,
    string? CategorieMin, string? CategorieMax, DateOnly? EersteDuel, DateOnly? LaatsteDuel,
    long? Wedstrijdcode, long? Wedstrijdnummer);

public sealed record TeamFaseDuiding(string DeelnameSleutel, int? Fase, string? Reeks, string? Categorie,
    string CategorieBron, string? KalenderRegio, string RegioBron, bool Definitief);

public static class TeamFaseBepaling
{
    public static TeamFaseDuiding Bepaal(TeamFaseBron bron, string? organisatorischDistrict)
    {
        var fase = FaseHerkenning.Herken(bron.Competitie, bron.Klasse, bron.Poule);
        var competitie = Normaliseer(bron.Competitie);
        var klasse = Normaliseer(bron.Klasse);
        var openbaar = competitie.Length > 0 && klasse.Length > 0 && klasse != "-"
            && !IsVoorlopig(competitie) && !IsVoorlopig(klasse) && !IsVoorlopig(Normaliseer(bron.Poule));
        var (categorie, categorieBron) = Categorie(bron, fase.Fase);
        var (kalender, regioBron) = TeamFaseRegels.Kalender(bron, organisatorischDistrict);
        return new(Sleutel(competitie, fase), fase.Fase, fase.Reeks, categorie, categorieBron, kalender, regioBron, openbaar);
    }

    private static (string?, string) Categorie(TeamFaseBron bron, int? fase)
    {
        var min = Normaliseer(bron.CategorieMin);
        var max = Normaliseer(bron.CategorieMax);
        if (min.Length > 0 || max.Length > 0)
            return min == max && min is "A" or "B" ? (min, "sportlink") : (null, "conflict");
        var categorie = TeamFaseRegels.Categorie(bron, fase);
        return categorie is null ? (null, "onbekend") : (categorie, "knvb");
    }

    private static string Sleutel(string competitie, CompetitieFase fase)
    {
        // De genummerde KNVB-competitie blijft herkenbaar bij naamscorrecties en bij het vrijgeven van de poule.
        var code = competitie.Split(' ')[0];
        var identiteit = code.Length is >= 3 and <= 5 && code.All(char.IsAsciiDigit) ? code : competitie;
        var bytes = Encoding.UTF8.GetBytes($"{identiteit}|{fase.Fase}|{fase.Reeks}");
        return Convert.ToHexString(SHA256.HashData(bytes));
    }

    private static bool IsVoorlopig(string tekst) => tekst.Contains("CONCEPT", StringComparison.Ordinal)
        || tekst.Contains("VOORLOPIG", StringComparison.Ordinal) || tekst.Contains("NOG NIET INGEDEELD", StringComparison.Ordinal)
        || tekst.Contains("NADER TE BEPALEN", StringComparison.Ordinal) || tekst is "N.T.B." or "NTB" or "ONBEKEND";

    internal static string Normaliseer(string? tekst) => string.Join(' ', (tekst ?? "").Normalize(NormalizationForm.FormKC)
        .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant();
}
