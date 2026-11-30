using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;

namespace SportlinkFunction.Planner
{
    public static partial class PlannerFunction
    {
        /// <summary>
        /// <c>GET planner/team-schedule?weergave=speeldagen</c> (#2032): het rooster per speeldag, leesbaar voor elke
        /// ingelogde rol (de aanroeper gebruikt <c>ExecuteAuthenticatedAsync</c>). Tegenhanger van de Postgres-tier.
        /// </summary>
        private static async Task<IActionResult> TeamRoosterAsync(HttpRequest req, ILogger log, string clubCode)
        {
            log.LogInformation("GetTeamSchedule (speeldagen): club={Club}", LogWaarde.Schoon(clubCode));
            return await TeamRoosterEndpointCore.VerwerkAsync(req.Query,
                new SqlServerTeamRoosterPoort(SystemUtilities.DatabaseConfig.ConnectionString, clubCode, log));
        }
    }
}
