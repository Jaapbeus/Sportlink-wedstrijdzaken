using Planner.Shared.Teamrooster;

namespace Planner.Shared.Knvb;

public static class KnvbKalenderBronnen
{
    /// <summary>Relatief aan de Admin GUI. Alleen seizoenen met meegepubliceerde KNVB-documenten hebben een link.</summary>
    public static string? PdfUrl(string seizoen, string regio)
    {
        if (seizoen is not ("2025/2026" or "2026/2027") || !KnvbKalenderRegios.Alle.Contains(regio)) return null;
        var slug = (seizoen, regio) switch
        {
            ("2025/2026", "Noord" or "Oost") => "noord-oost",
            (_, "LandelijkJeugd") => "landelijk-jeugd",
            _ => regio.ToLowerInvariant()
        };
        var jaren = seizoen.Replace('/', '-');
        return $"knvb-speeldagenkalenders/{jaren}/speeldagenkalender-veld-{slug}-{jaren}.pdf";
    }
}
