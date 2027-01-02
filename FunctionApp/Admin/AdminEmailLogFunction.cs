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
            clubCode => EmailLogEndpointCore.LijstAsync(req.Query,
                f => AdminEmailLogRepository.GetAsync(clubCode, f.Vanaf, f.Tot, f.Status, f.Limit, SystemUtilities.DatabaseConfig.ConnectionString),
                f => AdminEmailLogRepository.GetStatusCountsAsync(clubCode, f.Vanaf, f.Tot, f.Status, SystemUtilities.DatabaseConfig.ConnectionString)));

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
            clubCode => EmailLogEndpointCore.DetailAsync(
                () => AdminEmailLogRepository.GetDetailAsync(clubCode, id, SystemUtilities.DatabaseConfig.ConnectionString),
                () => EmailTraceRepository.HaalOpAsync(SystemUtilities.DatabaseConfig.ConnectionString, clubCode, id)));

    /// <summary>GET /api/beheer/email-log/{id}/outlook-link — de link naar het bericht in Outlook, op aanvraag (#2107).</summary>
    [Function("AdminEmailLogOutlookLinkGet")]
    public static Task<IActionResult> GetOutlookLink(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log/{id}/outlook-link")] HttpRequest req,
        int id,
        FunctionContext context) =>
        AdminEndpoint.ExecuteAsync(req, context.GetLogger("AdminEmailLogOutlookLinkGet"), "outlook-link ophalen",
            async clubCode => await EmailLogEndpointCore.OutlookLinkAsync(
                await AdminEmailLogRepository.GetMessageIdAsync(clubCode, id, SystemUtilities.DatabaseConfig.ConnectionString),
                context.InstanceServices.GetService<IEmailGraphService>() is { } graph ? graph.HaalWebLinkAsync : null,
                context.GetLogger("AdminEmailLogOutlookLinkGet")));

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
            async clubCode => EmailLogEndpointCore.VertaalTrace(
                await EmailTraceRepository.HaalOpAsync(SystemUtilities.DatabaseConfig.ConnectionString, clubCode, id)));
}
