using System.Text.RegularExpressions;

namespace Planner.Shared.Teamrooster;

/// <summary>
/// Herkent de fase in de competitieteksten van Sportlink (#2032): "1e fase", "2e fase", "Fase 3" (nummer)
/// en "najaar" / "voorjaar" (reeks, zonder nummer: de koppeling van najaar/voorjaar aan een fasenummer
/// hangt per spoor af en wordt nooit geraden).
/// </summary>
public static partial class FaseHerkenning
{
    [GeneratedRegex(@"(?<![\p{L}\d])(\d{1,2})\s*e\s*fase(?![\p{L}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NummerVoorFase();

    [GeneratedRegex(@"(?<![\p{L}])fase\s*(\d{1,2})(?!\d)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FaseVoorNummer();

    public static CompetitieFase Herken(string? competitie, string? klasse, string? poule)
    {
        int? fase = null;
        string? reeks = null;
        foreach (var tekst in new[] { competitie, klasse, poule })
        {
            if (string.IsNullOrWhiteSpace(tekst))
                continue;
            fase ??= Nummer(tekst);
            reeks ??= Reeks(tekst);
        }
        return new CompetitieFase(fase, reeks);
    }

    private static int? Nummer(string tekst)
    {
        var m = NummerVoorFase().Match(tekst);
        if (!m.Success)
            m = FaseVoorNummer().Match(tekst);
        return m.Success && int.TryParse(m.Groups[1].Value, out var n) ? n : null;
    }

    private static string? Reeks(string tekst)
    {
        if (tekst.Contains("najaar", StringComparison.OrdinalIgnoreCase))
            return "najaar";
        if (tekst.Contains("voorjaar", StringComparison.OrdinalIgnoreCase))
            return "voorjaar";
        return null;
    }
}
