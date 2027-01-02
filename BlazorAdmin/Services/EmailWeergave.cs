using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BlazorAdmin.Services;

/// <summary>Opmaak van datums, JSON en HTML-antwoorden voor het e-maillog (#2107). Levert altijd platte tekst.</summary>
public static class EmailWeergave
{
    private static readonly JsonSerializerOptions Ingesprongen = new()
    {
        WriteIndented = true,
        // Alleen platte tekst (klembord, of door Razor gecodeerd getoond): accenten niet als \u-code.
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>De server levert UTC; zonder tijdzone-aanduiding (SQL Server) is de waarde ook UTC.</summary>
    public static DateTime AlsUtc(DateTime waarde)
        => waarde.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(waarde, DateTimeKind.Utc) : waarde.ToUniversalTime();

    public static string Utc(DateTime? waarde)
        => waarde is { } w ? $"{AlsUtc(w):yyyy-MM-dd HH:mm:ss} UTC" : "-";

    public static string Lokaal(DateTime? waarde)
        => waarde is { } w ? $"{AlsUtc(w).ToLocalTime():dd-MM-yyyy HH:mm}" : "-";

    /// <summary>JSON ingesprongen; geen geldige JSON blijft ongewijzigd staan.</summary>
    public static string LeesbareJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return "";
        try
        {
            using var document = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(document.RootElement, Ingesprongen);
        }
        catch (JsonException)
        {
            return json;
        }
    }

    /// <summary>
    /// Een HTML-antwoord als leesbare tekst. Uitsluitend voor weergave als tekst (nooit als <c>MarkupString</c>).
    /// </summary>
    public static string ZonderHtml(string? html)
    {
        if (string.IsNullOrWhiteSpace(html)) return "";
        var tekst = Regex.Replace(html, @"<(style|script|head)\b[^>]*>.*?</\1>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        tekst = Regex.Replace(tekst, @"<br\s*/?>|</(p|div|li|tr|h\d)>", "\n", RegexOptions.IgnoreCase);
        tekst = Regex.Replace(tekst, @"<[^>]+>", "");
        tekst = WebUtility.HtmlDecode(tekst).Replace("\r", "");
        return Regex.Replace(tekst, @"\n[ \t]*(\n[ \t]*)+", "\n\n").Trim();
    }
}
