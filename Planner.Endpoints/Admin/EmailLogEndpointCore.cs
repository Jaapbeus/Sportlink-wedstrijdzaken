using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Planner.Shared.Email.Trace;

namespace Planner.Endpoints.Admin;

/// <summary>
/// Tier-onafhankelijke aansluiting van de e-maillog-endpoints (#1568): lezen van de queryparameters en
/// de vertaling van een opgeslagen trace naar HTTP. Alleen de databasevraag blijft per tier.
/// </summary>
public static class EmailLogEndpointCore
{
    public const int DefaultLimit = 50;
    public const int MaxLimit = 200;

    /// <param name="Vanaf">Begin (UTC, inclusief) of <c>null</c>.</param>
    /// <param name="Tot">Eind (UTC, exclusief) of <c>null</c>; een datum zonder tijd omvat die hele kalenderdag.</param>
    public sealed record Filter(DateTime? Vanaf, DateTime? Tot, string Status, int Limit);

    /// <summary>
    /// Leest <c>vanaf</c>, <c>tot</c>, <c>status</c> en <c>limit</c>. Datums krijgen Kind=Utc: Npgsql weigert
    /// een Unspecified <c>DateTime</c> voor een <c>TIMESTAMPTZ</c>-kolom; SQL Server's <c>DATETIME2</c> kent geen Kind.
    /// </summary>
    public static Filter LeesFilter(IQueryCollection query)
    {
        DateTime? vanaf = null, tot = null;
        vanaf = LeesGrens(query["vanaf"].ToString(), false);
        tot = LeesGrens(query["tot"].ToString(), true);
        var limit = int.TryParse(query["limit"].ToString(), out var l) ? Math.Min(MaxLimit, Math.Max(1, l)) : DefaultLimit;
        return new Filter(vanaf, tot, query["status"].ToString(), limit);
    }

    private static DateTime? LeesGrens(string waarde, bool isEindgrens)
    {
        if (string.IsNullOrWhiteSpace(waarde)) return null;
        if (DateOnly.TryParseExact(waarde, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out var dag))
        {
            var grens = dag.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            return isEindgrens ? grens.AddDays(1) : grens;
        }

        if (!DateTimeOffset.TryParse(waarde, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var moment)) return null;
        return moment.UtcDateTime;
    }

    public const string NietGevondenTekst = "Deze verwerking bestaat niet (meer). Na 30 dagen wordt alles verwijderd.";
    public const string GraphNietBeschikbaarTekst = "Outlook-link niet beschikbaar: de mailboxkoppeling is in deze omgeving niet actief.";
    public const string BerichtNietGevondenTekst =
        "Geen Outlook-link: het bericht is verplaatst of verwijderd, of de mailbox is nu niet bereikbaar.";

    /// <summary>De lijst met aantallen per status voor de filters uit de queryparameters.</summary>
    public static async Task<IActionResult> LijstAsync(IQueryCollection query,
        Func<Filter, Task<List<Dictionary<string, object?>>>> haalRegels,
        Func<Filter, Task<Dictionary<string, int>>> haalAantallen)
    {
        var filter = LeesFilter(query);
        var items = await haalRegels(filter);
        var statusCounts = await haalAantallen(filter);
        return new OkObjectResult(new { count = items.Count, limit = filter.Limit, statusCounts, items });
    }

    /// <summary>Het detail van één verwerking; de trace wordt alleen opgehaald als de rij bestaat (#2107).</summary>
    public static async Task<IActionResult> DetailAsync(
        Func<Task<Dictionary<string, object?>?>> haalRij, Func<Task<EmailTraceAntwoord?>> haalTrace)
    {
        var rij = await haalRij();
        return VertaalDetail(rij, rij is null ? null : await haalTrace());
    }

    /// <summary>404 als de verwerking niet (meer) bestaat, anders de volledige rij met zijn trace (#2107).</summary>
    public static IActionResult VertaalDetail(Dictionary<string, object?>? rij, EmailTraceAntwoord? trace)
    {
        if (rij is null) return NietGevonden(NietGevondenTekst);
        rij["Trace"] = trace;
        return new OkObjectResult(rij);
    }

    /// <summary>
    /// De Outlook-link van één bericht, op aanvraag uit Graph en niet opgeslagen (#2107). 404 met uitleg als de
    /// verwerking niet bestaat, Graph niet beschikbaar is of het bericht niet meer te vinden is.
    /// </summary>
    /// <param name="messageId">Bericht-id van de verwerkingsrij van deze club; <c>null</c> als die er niet is.</param>
    /// <param name="haalWebLink">De Graph-adapter van de tier; <c>null</c> als die niet geregistreerd is.</param>
    public static async Task<IActionResult> OutlookLinkAsync(
        string? messageId, Func<string, Task<string?>>? haalWebLink, ILogger log)
    {
        if (messageId is null) return NietGevonden(NietGevondenTekst);
        if (haalWebLink is null) return NietGevonden(GraphNietBeschikbaarTekst);

        string? link = null;
        try
        {
            link = await haalWebLink(messageId);
        }
        catch (Exception ex)
        {
            // Alleen het fouttype: een Graph-melding kan mailbox- of berichtgegevens bevatten (AVG).
            log.LogWarning("Outlook-link opvragen mislukt ({Fouttype})", ex.GetType().Name);
        }

        return IsHttpsLink(link) ? new OkObjectResult(new { url = link }) : NietGevonden(BerichtNietGevondenTekst);
    }

    private static bool IsHttpsLink(string? link)
        => Uri.TryCreate(link, UriKind.RelativeOrAbsolute, out var uri)
           && uri.IsAbsoluteUri && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Length > 0;

    private static NotFoundObjectResult NietGevonden(string melding) => new(new { error = melding });

    /// <summary>404 als er geen trace is (nooit gemaakt), anders 200 met de PII-arme trace.</summary>
    public static IActionResult VertaalTrace(EmailTraceAntwoord? trace)
        => trace is null
            ? new NotFoundObjectResult(new { error = "Geen trace gevonden voor deze verwerking" })
            : new OkObjectResult(trace);
}
