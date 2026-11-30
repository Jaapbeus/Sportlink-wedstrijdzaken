using FunctionApp.Postgres.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;

namespace FunctionApp.Postgres.Planner;

public static partial class PlannerFunction
{
    /// <summary>
    /// <c>GET planner/team-schedule?weergave=speeldagen</c> (#2032): het rooster per speeldag. De aanroeper
    /// (<c>GetTeamSchedule</c>) laat dit lopen via <see cref="AdminEndpoint.ExecuteAuthenticatedAsync"/>: elke
    /// ingelogde gebruiker mag het rooster lezen (eigenaarsbesluit). Zonder <c>weergave</c> blijft het bestaande,
    /// alleen voor beheerders bedoelde antwoord.
    /// </summary>
    private static async Task<IActionResult> TeamRoosterAsync(HttpRequest req, ILogger log, string clubCode)
    {
        var (vraag, fout) = TeamRoosterEndpointCore.LeesVraag(req.Query);
        if (fout is not null) return fout;

        log.LogInformation("GetTeamSchedule (speeldagen): team={Team}, teamId={TeamId}, club={Club}",
            LogWaarde.Schoon(vraag!.TeamNaam), vraag.TeamId, LogWaarde.Schoon(clubCode));

        var poort = new PostgresTeamRoosterPoort(PostgresDatabaseConfig.ConnectionString, clubCode, log);
        var uitkomst = await TeamRoosterOrkestratie.HaalOpAsync(
            poort, vraag, NederlandseBedrijfsKlok.Vandaag(), DateTimeOffset.UtcNow);
        return TeamRoosterEndpointCore.Vertaal(uitkomst, vraag);
    }
}
