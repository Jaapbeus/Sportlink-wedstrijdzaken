namespace Planner.Shared.Knvb;

/// <summary>
/// Bepaalt categorie A/B van een team: een handmatige waarde wint, anders de markering "A-cat" in de
/// competitie- of klassenaam van Sportlink, anders B (standaard).
/// </summary>
public static class KnvbCategorieBepaling
{
    private const string Markering = "A-cat";

    public static (TeamCategorie Categorie, CategorieBron Bron) Bepaal(string? handmatig, string? competitie, string? klasse)
    {
        var waarde = handmatig?.Trim();
        if (string.Equals(waarde, "A", StringComparison.OrdinalIgnoreCase)) return (TeamCategorie.A, CategorieBron.Handmatig);
        if (string.Equals(waarde, "B", StringComparison.OrdinalIgnoreCase)) return (TeamCategorie.B, CategorieBron.Handmatig);
        var heeftMarkering = (competitie?.Contains(Markering, StringComparison.OrdinalIgnoreCase) ?? false)
            || (klasse?.Contains(Markering, StringComparison.OrdinalIgnoreCase) ?? false);
        return heeftMarkering ? (TeamCategorie.A, CategorieBron.Sportlink) : (TeamCategorie.B, CategorieBron.Standaard);
    }
}
