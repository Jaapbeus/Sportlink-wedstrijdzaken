using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Planner.Endpoints.Http;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Teamrooster;
using SportlinkFunction.Planner;
using SportlinkFunction.Sportlink;

namespace SportlinkFunction.Admin;

/// <summary>
/// Teamkenmerken voor het teamrooster (#2032): KNVB-categorie en "snipperdag gebruikt" per team. Alleen beheerder of
/// Wedstrijdzaken (<see cref="SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync"/>); de snipperdag geldt voor het seizoen uit de
/// body (gevalideerd tegen de seizoenen van de club) of, zonder seizoen, dat van vandaag (Nederlandse datum). De tegenhanger op de Postgres-tier heeft dezelfde routes.
/// </summary>
public static class AdminTeamKenmerkenFunction
{
    [Function("AdminTeamKalenderOverzicht")]
    public static Task<IActionResult> KalenderOverzicht(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/teams/kalenderinstellingen")] HttpRequest req,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKalenderOverzicht");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamkalenders ophalen", clubCode =>
        {
            var cs = SystemUtilities.DatabaseConfig.ConnectionString;
            return TeamKalenderRegioEndpointCore.OverzichtAsync(new SqlServerTeamRoosterPoort(cs, clubCode, log),
                req.Query["seizoen"].ToString(), NederlandseBedrijfsKlok.Vandaag(),
                seizoen => AdminTeamKenmerkenRepository.GetKenmerkenAsync(clubCode, cs, seizoen));
        });
    }

    [Function("AdminTeamKalenderGrid")]
    public static Task<IActionResult> KalenderGrid(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/teams/kalendergrid")] HttpRequest req,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKalenderGrid");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "kalendergrid ophalen", clubCode =>
        {
            var cs = SystemUtilities.DatabaseConfig.ConnectionString;
            var poort = new SqlServerTeamRoosterPoort(cs, clubCode, log);
            return KalenderGridEndpointCore.LeesAsync(poort,
                req.Query["seizoen"].ToString(), NederlandseBedrijfsKlok.Vandaag(),
                seizoen => AdminTeamKenmerkenRepository.GetKenmerkenAsync(clubCode, cs, seizoen),
                poort.LeesKalenderGridPoulesAsync, poort.LeesKalenderGridDagenAsync);
        });
    }

    [Function("AdminTeamKalenderRegioPut")]
    public static Task<IActionResult> ZetKalenderRegio(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/kalenderregio")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKalenderRegioPut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamkalender opslaan", clubCode =>
            BoundedRequestBodyReader.ExecuteJsonAsync<TeamKalenderRegioAanvraag>(req, aanvraag =>
            {
                var cs = SystemUtilities.DatabaseConfig.ConnectionString;
                return TeamKalenderRegioEndpointCore.ZetAsync(aanvraag, teamId,
                    new SqlServerTeamRoosterPoort(cs, clubCode, log).HaalSeizoenenOpAsync,
                    (seizoen, regio) => AdminTeamKenmerkenRepository.ZetRegioAsync(clubCode, cs, teamId, seizoen, regio));
            }));
    }

    [Function("AdminTeamKenmerkenGet")]
    public static Task<IActionResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/teams/kenmerken")] HttpRequest req,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKenmerkenGet");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamkenmerken ophalen",
            async clubCode =>
            {
                var cs = SystemUtilities.DatabaseConfig.ConnectionString;
                var seizoen = await KiesSeizoenAsync(cs, clubCode, log);
                return new OkObjectResult(await AdminTeamKenmerkenRepository.GetKenmerkenAsync(clubCode, cs, seizoen?.Naam));
            });
    }

    [Function("AdminTeamKenmerkenCategoriePut")]
    public static Task<IActionResult> CategoriePut(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/categorie")] HttpRequest req,
        int teamId,
        FunctionContext context) =>
        SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, context.GetLogger("AdminTeamKenmerkenCategoriePut"), "teamcategorie opslaan",
            clubCode => BoundedRequestBodyReader.ExecuteJsonAsync<TeamCategorieAanvraag>(req,
                body => TeamKenmerkEndpointCore.ZetCategorieAsync(body, teamId, categorie =>
                    AdminTeamKenmerkenRepository.ZetCategorieAsync(
                        clubCode, SystemUtilities.DatabaseConfig.ConnectionString, teamId, categorie))));

    [Function("AdminTeamKenmerkenSnipperdagPut")]
    public static Task<IActionResult> SnipperdagPut(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/snipperdag")] HttpRequest req,
        int teamId,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKenmerkenSnipperdagPut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "snipperdag opslaan",
            clubCode => BoundedRequestBodyReader.ExecuteJsonAsync<TeamSnipperdagAanvraag>(req, body =>
            {
                var cs = SystemUtilities.DatabaseConfig.ConnectionString;
                return TeamKenmerkEndpointCore.ZetSnipperdagAsync(body, teamId,
                    () => new SqlServerTeamRoosterPoort(cs, clubCode, log).HaalSeizoenenOpAsync(),
                    NederlandseBedrijfsKlok.Vandaag(),
                    (seizoen, gebruikt) => AdminTeamKenmerkenRepository.ZetSnipperdagAsync(clubCode, cs, teamId, seizoen, gebruikt));
            }));
    }

    /// <summary>Het seizoen dat vandaag (Nederlandse datum) omvat, zoals het teamrooster het kiest.</summary>
    private static async Task<SeizoenPeriode?> KiesSeizoenAsync(string cs, string clubCode, Microsoft.Extensions.Logging.ILogger log)
    {
        var seizoenen = await new SqlServerTeamRoosterPoort(cs, clubCode, log).HaalSeizoenenOpAsync();
        return Seizoenskeuze.Kies(seizoenen, NederlandseBedrijfsKlok.Vandaag());
    }
}
