using BlazorAdmin.Models;

namespace BlazorAdmin.Services;

/// <summary>
/// Zoeken binnen de geladen regels van het e-maillog op afzender, onderwerp en type (#2107). Puur en alleen in de
/// browser: de zoekterm gaat niet naar de server en wordt niet bewaard.
/// </summary>
public static class EmailLogZoek
{
    /// <summary>Elk woord van de zoekterm moet in afzender, onderwerp of type voorkomen; leeg = alles.</summary>
    public static IReadOnlyList<EmailLogDto> Filter(IReadOnlyList<EmailLogDto> items, string? zoekterm)
    {
        var woorden = (zoekterm ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (woorden.Length == 0) return items;
        return items.Where(i => woorden.All(w => Bevat(i.Afzender, w) || Bevat(i.Onderwerp, w) || Bevat(i.VerzoekType, w)))
            .ToList();
    }

    private static bool Bevat(string? waarde, string woord)
        => waarde?.Contains(woord, StringComparison.OrdinalIgnoreCase) == true;
}
