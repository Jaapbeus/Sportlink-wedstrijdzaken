using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.Extensions.Logging;
using FunctionApp.Postgres.Sportlink;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Planner.Endpoints.Http;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Admin;

/// <summary>
/// Teamkenmerken van het teamrooster (#2032): de KNVB-categorie A/B en de vlag "snipperdag gebruikt" per team.
/// Alleen beheerder of Wedstrijdzaken mag lezen en wijzigen, via dezelfde tweepoortswrapper als de
/// Wedstrijdzaken-endpoints (<see cref="SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync"/>: eerst de rol,
/// daarna <see cref="AdminEndpoint"/>). De snipperdag geldt voor het seizoen uit de body (gevalideerd tegen de seizoenen van de club)
/// of, zonder seizoen, voor het seizoen waarin vandaag (Nederlandse datum) valt. Er wordt niet bewaard wie een waarde zette. SQL Server-tegenhanger: <c>FunctionApp/Admin/AdminTeamKenmerkenFunction.cs</c>.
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
            var cs = PostgresDatabaseConfig.ConnectionString;
            return TeamKalenderRegioEndpointCore.OverzichtAsync(new PostgresTeamRoosterPoort(cs, clubCode, log),
                req.Query["seizoen"].ToString(), NederlandseBedrijfsKlok.Vandaag(),
                seizoen => TeamKenmerkRepository.HaalKenmerkenOpAsync(cs, clubCode, seizoen ?? ""));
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
                var cs = PostgresDatabaseConfig.ConnectionString;
                return TeamKalenderRegioEndpointCore.ZetAsync(aanvraag, teamId,
                    new PostgresTeamRoosterPoort(cs, clubCode, log).HaalSeizoenenOpAsync,
                    (seizoen, regio) => TeamKenmerkRepository.ZetRegioAsync(cs, clubCode, teamId, seizoen, regio));
            }));
    }

    [Function("AdminTeamKenmerkenGet")]
    public static Task<IActionResult> Get(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "beheer/teams/kenmerken")] HttpRequest req,
        FunctionContext context) =>
        SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, context.GetLogger("AdminTeamKenmerkenGet"), "teamkenmerken ophalen",
            async clubCode =>
            {
                var seizoen = await HuidigSeizoenAsync(clubCode);
                return new OkObjectResult(await TeamKenmerkRepository.HaalKenmerkenOpAsync(
                    PostgresDatabaseConfig.ConnectionString, clubCode, seizoen ?? ""));
            });

    [Function("AdminTeamCategoriePut")]
    public static Task<IActionResult> PutCategorie(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/categorie")] HttpRequest req,
        int teamId,
        FunctionContext context) =>
        SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, context.GetLogger("AdminTeamCategoriePut"), "teamcategorie opslaan",
            clubCode => BoundedRequestBodyReader.ExecuteJsonAsync<TeamCategorieAanvraag>(req, async aanvraag =>
            {
                if (aanvraag is null)
                    return new BadRequestObjectResult(new { error = "Lege body" });
                if (!TeamKenmerkValidatie.TryNormaliseerCategorie(aanvraag.Categorie, out var categorie, out var fout))
                    return new BadRequestObjectResult(new { error = fout });

                return await TeamKenmerkRepository.ZetCategorieAsync(PostgresDatabaseConfig.ConnectionString, clubCode, teamId, categorie)
                    ? new OkObjectResult(new { teamId, categorie })
                    : new NotFoundObjectResult(new { error = $"Team {teamId} niet gevonden." });
            }));

    [Function("AdminTeamSnipperdagPut")]
    public static Task<IActionResult> PutSnipperdag(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/{teamId:int}/snipperdag")] HttpRequest req,
        int teamId,
        FunctionContext context) =>
        SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, context.GetLogger("AdminTeamSnipperdagPut"), "snipperdag opslaan",
            clubCode => BoundedRequestBodyReader.ExecuteJsonAsync<TeamSnipperdagAanvraag>(req, aanvraag =>
                TeamKenmerkEndpointCore.ZetSnipperdagAsync(aanvraag, teamId,
                    () => TeamRoosterRepository.HaalSeizoenenOpAsync(PostgresDatabaseConfig.ConnectionString, clubCode),
                    NederlandseBedrijfsKlok.Vandaag(),
                    (seizoen, gebruikt) => TeamKenmerkRepository.ZetSnipperdagAsync(
                        PostgresDatabaseConfig.ConnectionString, clubCode, teamId, seizoen, gebruikt))));

    /// <summary>De naam ("2026/2027") van het seizoen waarin vandaag valt, of het eerstvolgende; null als er geen seizoen is.</summary>
    private static async Task<string?> HuidigSeizoenAsync(string clubCode)
    {
        var seizoenen = await TeamRoosterRepository.HaalSeizoenenOpAsync(PostgresDatabaseConfig.ConnectionString, clubCode);
        return Seizoenskeuze.Kies(seizoenen, NederlandseBedrijfsKlok.Vandaag())?.Naam;
    }
}
