using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using SportlinkFunction.Planner;
using SportlinkFunction.Sportlink;

namespace SportlinkFunction.Admin;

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

    [Function("AdminTeamKenmerkenCategoriePut")]
    public static Task<IActionResult> CategoriePut(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/categorie")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKenmerkenCategoriePut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "teamcategorie opslaan",
            club => Beheer(club, log).CategorieAsync(req, teamId));
    }

    [Function("AdminTeamKenmerkenSnipperdagPut")]
    public static Task<IActionResult> SnipperdagPut(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/snipperdag")] HttpRequest req,
        int teamId, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamKenmerkenSnipperdagPut");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "snipperdag opslaan",
            club => Beheer(club, log).SnipperdagAsync(req, teamId));
    }

    private static TeamKenmerkHttp Beheer(string club, ILogger log)
    {
        var cs = SystemUtilities.DatabaseConfig.ConnectionString;
        return new TeamKenmerkHttp(new SqlServerTeamRoosterPoort(cs, club, log),
            seizoen => AdminTeamKenmerkenRepository.GetKenmerkenAsync(club, cs, seizoen),
            (id, keuze) => AdminTeamKenmerkenRepository.ZetCategorieAsync(club, cs, id, keuze),
            (id, seizoen, gebruikt) => AdminTeamKenmerkenRepository.ZetSnipperdagAsync(club, cs, id, seizoen, gebruikt),
            (id, seizoen, regio) => AdminTeamKenmerkenRepository.ZetRegioAsync(club, cs, id, seizoen, regio),
            (id, seizoen, keuze) => AdminTeamKenmerkenRepository.ZetFaseKeuzeAsync(club, cs, id, seizoen, keuze));
    }
}
