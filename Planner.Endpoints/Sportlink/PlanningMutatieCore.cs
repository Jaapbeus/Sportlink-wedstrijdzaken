using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Planning;

namespace Planner.Endpoints.Sportlink;

/// <summary>Controleert bij een schrijfactie vanuit Planning opnieuw of de gekozen dag kan worden opgehaald.</summary>
public static class PlanningMutatieCore
{
    public static Func<string, Task<IActionResult>> MetRaadpleging(
        HttpRequest req, FunctionContext? context, Func<string, Task<IActionResult>> wijzig,
        Func<string, string?> leesInstelling, Func<bool> egressToegestaan, ILogger log)
        => context == null ? wijzig : clubCode => VerwerkAsync(req,
            datum => RaadpleegAsync(clubCode, context, leesInstelling, egressToegestaan, datum, log),
            () => wijzig(clubCode));

    private static async Task<SportlinkVeldplannerStatus> RaadpleegAsync(
        string clubCode, FunctionContext context, Func<string, string?> leesInstelling,
        Func<bool> egressToegestaan, DateOnly datum, ILogger log)
    {
        if (clubCode.Equals("ALLSTARS", StringComparison.OrdinalIgnoreCase))
            return SportlinkVeldplannerStatus.Terugval(SportlinkVeldplannerStatus.RedenDemoclub);

        var resultaat = await VeldplannerOverlayCore.HaalBlokkenAsync(
            () => SportlinkEndpointCore.BepaalTimerStatus(leesInstelling, egressToegestaan),
            () => SportlinkEndpointSupportCore.ClientOfFout(context),
            SportlinkEndpointSupportCore.RolWedstrijdzaken, leesInstelling("accommodatie"),
            datum, log, actueel: true);
        return resultaat.Status;
    }

    public static async Task<IActionResult> VerwerkAsync(
        HttpRequest req, Func<DateOnly, Task<SportlinkVeldplannerStatus>> raadpleeg, Func<Task<IActionResult>> wijzig)
    {
        if (!req.Query.TryGetValue(PlanningUitval.QueryDatum, out var waarde))
            return await wijzig();

        if (waarde.Count != 1 || !DateOnly.TryParseExact(waarde[0], "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var datum))
            return new BadRequestObjectResult(new { error = "'planningDatum' moet het formaat yyyy-MM-dd hebben." });

        var status = await raadpleeg(datum);
        if (PlanningUitval.BevriestPlanning(status.Geraadpleegd, status.Reden))
            return new ConflictObjectResult(new { error = PlanningUitval.Melding, code = PlanningUitval.NietActueelCode });

        return await wijzig();
    }
}
