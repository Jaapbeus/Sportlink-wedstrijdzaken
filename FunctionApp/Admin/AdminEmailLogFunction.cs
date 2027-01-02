using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Planner.Endpoints.Admin;
using SportlinkFunction.Email;

namespace SportlinkFunction.Admin;

/// <summary>
/// Admin API voor email-verwerkingslog. v2 — #93.
///
/// GET /api/beheer/email-log?vanaf=YYYY-MM-DD&amp;tot=YYYY-MM-DD&amp;status=X&amp;limit=50
///
/// AVG (#2107): uitsluitend admin. De lijst bevat geen berichttekst; het detail-endpoint wel. Alles verdwijnt na 30 dagen.
/// </summary>
public static class AdminEmailLogFunction
{
    [Function("AdminEmailLogGet")]
    public static Task<IActionResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log")] HttpRequest req,
        FunctionContext context) =>
        AdminEndpoint.ExecuteAsync(req, context.GetLogger("AdminEmailLogGet"), "email-log ophalen",
            async clubCode =>
            {
                var filter = EmailLogEndpointCore.LeesFilter(req.Query);
                var items = await AdminEmailLogRepository.GetAsync(
                    clubCode, filter.Vanaf, filter.Tot, filter.Status, filter.Limit, SystemUtilities.DatabaseConfig.ConnectionString);
                var statusCounts = await AdminEmailLogRepository.GetStatusCountsAsync(
                    clubCode, filter.Vanaf, filter.Tot, filter.Status, SystemUtilities.DatabaseConfig.ConnectionString);
                return new OkObjectResult(new { count = items.Count, limit = filter.Limit, statusCounts, items });
            });

    /// <summary>
    /// GET /api/beheer/email-log/{id} — één verwerking met inhoud en trace, uitsluitend voor de beheerder (#2107).
    /// Logt nooit afzender, onderwerp of inhoud.
    /// </summary>
    [Function("AdminEmailLogDetailGet")]
    public static Task<IActionResult> GetDetail(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log/{id}")] HttpRequest req,
        int id,
        FunctionContext context) =>
        AdminEndpoint.ExecuteAsync(req, context.GetLogger("AdminEmailLogDetailGet"), "email-verwerking ophalen",
            async clubCode =>
            {
                var rij = await AdminEmailLogRepository.GetDetailAsync(clubCode, id, SystemUtilities.DatabaseConfig.ConnectionString);
                var trace = rij is null ? null
                    : await EmailTraceRepository.HaalOpAsync(SystemUtilities.DatabaseConfig.ConnectionString, clubCode, id);
                return EmailLogEndpointCore.VertaalDetail(rij, trace);
            });

    /// <summary>GET /api/beheer/email-log/{id}/outlook-link — de link naar het bericht in Outlook, op aanvraag (#2107).</summary>
    [Function("AdminEmailLogOutlookLinkGet")]
    public static Task<IActionResult> GetOutlookLink(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log/{id}/outlook-link")] HttpRequest req,
        int id,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminEmailLogOutlookLinkGet");
        return AdminEndpoint.ExecuteAsync(req, log, "outlook-link ophalen",
            async clubCode =>
            {
                var messageId = await AdminEmailLogRepository.GetMessageIdAsync(clubCode, id, SystemUtilities.DatabaseConfig.ConnectionString);
                var graph = context.InstanceServices.GetService<IEmailGraphService>();
                return await EmailLogEndpointCore.OutlookLinkAsync(
                    messageId, graph is null ? null : graph.HaalWebLinkAsync, log);
            });
    }

    /// <summary>
    /// GET /api/beheer/email-log/{id}/trace — PII-arme beslissingstrace van één verwerking (#1568).
    /// Bevat nooit body, afzender of onderwerp; blijft beschikbaar nadat de verwerking is opgeruimd.
    /// </summary>
    [Function("AdminEmailLogTraceGet")]
    public static Task<IActionResult> GetTrace(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log/{id}/trace")] HttpRequest req,
        int id,
        FunctionContext context) =>
        AdminEndpoint.ExecuteAsync(req, context.GetLogger("AdminEmailLogTraceGet"), "email-trace ophalen",
            async clubCode =>
            {
                var trace = await EmailTraceRepository.HaalOpAsync(SystemUtilities.DatabaseConfig.ConnectionString, clubCode, id);
                return EmailLogEndpointCore.VertaalTrace(trace);
            });
}
