namespace Planner.Shared.Knvb;

/// <summary>
/// Bepaalt categorie A/B van een team: een handmatige waarde (A of B) wint; een leeg veld is B (standaard), ook als de
/// competitie- of klassenaam in Sportlink de markering "A-cat" draagt (eigenaarsbesluit, #2032). Die markering is alleen
/// een hint (<see cref="MeldtSportlinkCategorieA"/>) en verandert de beoordeling niet.
/// </summary>
public static class KnvbCategorieBepaling
{
    private const string Markering = "A-cat";

    public static (TeamCategorie Categorie, CategorieBron Bron) Bepaal(string? handmatig, string? competitie, string? klasse)
    {
        var waarde = handmatig?.Trim();
        if (string.Equals(waarde, "A", StringComparison.OrdinalIgnoreCase)) return (TeamCategorie.A, CategorieBron.Handmatig);
        if (string.Equals(waarde, "B", StringComparison.OrdinalIgnoreCase)) return (TeamCategorie.B, CategorieBron.Handmatig);
        return (TeamCategorie.B, CategorieBron.Standaard);
    }

    /// <summary>
    /// Waar als de categorie niet handmatig is ingesteld (leeg) en Sportlink "A-cat" in de competitie- of klassenaam meldt.
    /// Bij een handmatige A of B is er niets te melden: die wint.
    /// </summary>
    public static bool MeldtSportlinkCategorieA(string? handmatig, string? competitie, string? klasse)
    {
        if (Bepaal(handmatig, competitie, klasse).Bron != CategorieBron.Standaard)
            return false;
        return (competitie?.Contains(Markering, StringComparison.OrdinalIgnoreCase) ?? false)
            || (klasse?.Contains(Markering, StringComparison.OrdinalIgnoreCase) ?? false);
    }
}
