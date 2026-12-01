using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.Extensions.Logging;
using FunctionApp.Postgres.Sportlink;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Planner.Endpoints.Teamrooster;

namespace FunctionApp.Postgres.Admin;

/// <summary>Teamkenmerken lezen en beheren voor de gekozen club en het gevraagde seizoen.</summary>
public static class AdminTeamKenmerkenFunction
{
    [Function("AdminTeamKalenderOverzicht")]
    public static Task<IActionResult> KalenderOverzicht(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/teams/kalenderinstellingen")] HttpRequest req,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKalenderOverzicht");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamkalenders ophalen",
            club => Beheer(club, log).OverzichtAsync(req));
    }

    [Function("AdminTeamFaseKeuzePut")]
    public static Task<IActionResult> ZetFaseKeuze(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/fasekeuze")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamFaseKeuzePut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamfasekeuze opslaan",
            club => Beheer(club, log).FaseKeuzeAsync(req, teamId));
    }

    [Function("AdminTeamKalenderRegioPut")]
    public static Task<IActionResult> ZetKalenderRegio(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/kalenderregio")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKalenderRegioPut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamkalender opslaan",
            club => Beheer(club, log).RegioAsync(req, teamId));
    }

    [Function("AdminTeamKenmerkenGet")]
    public static Task<IActionResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/teams/kenmerken")] HttpRequest req,
        FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKenmerkenGet");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamkenmerken ophalen",
            club => Beheer(club, log).KenmerkenAsync());
    }

    [Function("AdminTeamCategoriePut")]
    public static Task<IActionResult> PutCategorie(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/categorie")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamCategoriePut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamcategorie opslaan",
            club => Beheer(club, log).CategorieAsync(req, teamId));
    }

    [Function("AdminTeamSnipperdagPut")]
    public static Task<IActionResult> PutSnipperdag(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/snipperdag")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamSnipperdagPut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "snipperdag opslaan",
            club => Beheer(club, log).SnipperdagAsync(req, teamId));
    }

    private static TeamKenmerkHttp Beheer(string club, ILogger log)
    {
        var cs = PostgresDatabaseConfig.ConnectionString;
        return new TeamKenmerkHttp(new PostgresTeamRoosterPoort(cs, club, log),
            seizoen => TeamKenmerkRepository.HaalKenmerkenOpAsync(cs, club, seizoen ?? ""),
            (id, keuze) => TeamKenmerkRepository.ZetCategorieAsync(cs, club, id, keuze),
            (id, seizoen, gebruikt) => TeamKenmerkRepository.ZetSnipperdagAsync(cs, club, id, seizoen, gebruikt),
            (id, seizoen, regio) => TeamKenmerkRepository.ZetRegioAsync(cs, club, id, seizoen, regio),
            (id, seizoen, keuze) => TeamKenmerkRepository.ZetFaseKeuzeAsync(cs, club, id, seizoen, keuze));
    }
}
