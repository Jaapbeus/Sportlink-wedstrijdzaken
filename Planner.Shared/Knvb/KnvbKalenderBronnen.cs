using System.Reflection;
using Planner.Shared.Teamrooster;

namespace Planner.Shared.Knvb;

public static class KnvbKalenderBronnen
{
    private static readonly IReadOnlySet<string> Archief =
        (typeof(KnvbKalenderBronnen).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .SingleOrDefault(a => a.Key == "KnvbKalenderArchief")?.Value ?? "")
        .Replace('\\', '/').Split('|', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);

    /// <summary>Relatief aan de Admin GUI. Alleen een daadwerkelijk meegepubliceerde PDF krijgt een link.</summary>
    public static string? PdfUrl(string seizoen, string regio) => PdfUrl(seizoen, regio, Archief);

    internal static string? PdfUrl(string seizoen, string regio, IReadOnlySet<string> archief)
    {
        if (seizoen is not { Length: 9 } || seizoen[4] != '/' || !KnvbKalenderRegios.Alle.Contains(regio))
            return null;

        var jaren = seizoen.Replace('/', '-');
        string Pad(string slug) => $"{jaren}/speeldagenkalender-veld-{slug}-{jaren}.pdf";
        var pad = Pad(regio == "LandelijkJeugd" ? "landelijk-jeugd" : regio.ToLowerInvariant());
        if (!archief.Contains(pad) && regio is "Noord" or "Oost")
            pad = Pad("noord-oost");

        return archief.Contains(pad) ? $"knvb-speeldagenkalenders/{pad}" : null;
    }
}
