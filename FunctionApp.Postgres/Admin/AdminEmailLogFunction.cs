using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Planner.Endpoints.Admin;
using FunctionApp.Postgres.Email;

namespace FunctionApp.Postgres.Admin;

/// <summary>
/// Postgres-tier-tegenhanger van <c>FunctionApp/Admin/AdminEmailLogFunction.cs</c> (#887).
/// Enige verschil: <c>vanaf</c>/<c>tot</c> krijgen <c>DateTime.SpecifyKind(…, Utc)</c> vóórdat ze als
/// parameter naar een <c>TIMESTAMPTZ</c>-kolom gaan — Npgsql weigert een <c>Kind=Unspecified</c>
/// <c>DateTime</c> voor dat type (waar SQL Server's <c>DATETIME2</c> geen Kind kent). Overige logica
/// ongewijzigd.
/// </summary>
public static class AdminEmailLogFunction
{
    [Function("AdminEmailLogGet")]
    public static Task<IActionResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log")] HttpRequest req,
        FunctionContext context) =>
        AdminEndpoint.ExecuteAsync(req, context.GetLogger("AdminEmailLogGet"), "email-log ophalen",
            clubCode => EmailLogEndpointCore.LijstAsync(req.Query,
                f => AdminEmailLogRepository.GetAsync(clubCode, f.Vanaf, f.Tot, f.Status, f.Limit, PostgresDatabaseConfig.ConnectionString),
                f => AdminEmailLogRepository.GetStatusCountsAsync(clubCode, f.Vanaf, f.Tot, f.Status, PostgresDatabaseConfig.ConnectionString)));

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
                () => AdminEmailLogRepository.GetDetailAsync(clubCode, id, PostgresDatabaseConfig.ConnectionString),
                () => EmailTraceRepository.HaalOpAsync(PostgresDatabaseConfig.ConnectionString, clubCode, id)));

    /// <summary>GET /api/beheer/email-log/{id}/outlook-link — de link naar het bericht in Outlook, op aanvraag (#2107).</summary>
    [Function("AdminEmailLogOutlookLinkGet")]
    public static Task<IActionResult> GetOutlookLink(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/email-log/{id}/outlook-link")] HttpRequest req,
        int id,
        FunctionContext context) =>
        AdminEndpoint.ExecuteAsync(req, context.GetLogger("AdminEmailLogOutlookLinkGet"), "outlook-link ophalen",
            async clubCode => await EmailLogEndpointCore.OutlookLinkAsync(
                await AdminEmailLogRepository.GetMessageIdAsync(clubCode, id, PostgresDatabaseConfig.ConnectionString),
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
                await EmailTraceRepository.HaalOpAsync(PostgresDatabaseConfig.ConnectionString, clubCode, id)));
}
