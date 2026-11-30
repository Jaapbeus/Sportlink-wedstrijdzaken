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
/// Wedstrijdzaken (<see cref="SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync"/>); het seizoen is dat van vandaag
/// (Nederlandse datum). De tegenhanger op de Postgres-tier heeft dezelfde routes.
/// </summary>
public static class AdminTeamKenmerkenFunction
{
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
            clubCode => BoundedRequestBodyReader.ExecuteJsonAsync<TeamCategorieAanvraag>(req, async verzoek =>
            {
                var fout = TeamKenmerkEndpointCore.ControleerCategorie(verzoek, out var categorie);
                if (fout is not null) return fout;
                return await AdminTeamKenmerkenRepository.ZetCategorieAsync(
                        clubCode, SystemUtilities.DatabaseConfig.ConnectionString, teamId, categorie)
                    ? new OkObjectResult(new { teamId, categorie })
                    : new NotFoundObjectResult(new { error = TeamKenmerkEndpointCore.TeamNietGevondenMelding });
            }));

    [Function("AdminTeamKenmerkenSnipperdagPut")]
    public static Task<IActionResult> SnipperdagPut(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/snipperdag")] HttpRequest req,
        int teamId,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKenmerkenSnipperdagPut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "snipperdag opslaan",
            clubCode => BoundedRequestBodyReader.ExecuteJsonAsync<TeamSnipperdagAanvraag>(req, async verzoek =>
            {
                var fout = TeamKenmerkEndpointCore.ControleerSnipperdag(verzoek, out var gebruikt);
                if (fout is not null) return fout;

                var cs = SystemUtilities.DatabaseConfig.ConnectionString;
                var seizoen = await KiesSeizoenAsync(cs, clubCode, log);
                if (seizoen is null)
                    return new NotFoundObjectResult(new { error = TeamKenmerkEndpointCore.GeenSeizoenMelding });
                return await AdminTeamKenmerkenRepository.ZetSnipperdagAsync(clubCode, cs, teamId, seizoen.Naam, gebruikt)
                    ? new OkObjectResult(new { teamId, seizoen = seizoen.Naam, gebruikt })
                    : new NotFoundObjectResult(new { error = TeamKenmerkEndpointCore.TeamNietGevondenMelding });
            }));
    }

    /// <summary>Het seizoen dat vandaag (Nederlandse datum) omvat, zoals het teamrooster het kiest.</summary>
    private static async Task<SeizoenPeriode?> KiesSeizoenAsync(string cs, string clubCode, Microsoft.Extensions.Logging.ILogger log)
    {
        var seizoenen = await new SqlServerTeamRoosterPoort(cs, clubCode, log).HaalSeizoenenOpAsync();
        return Seizoenskeuze.Kies(seizoenen, NederlandseBedrijfsKlok.Vandaag());
    }
}
