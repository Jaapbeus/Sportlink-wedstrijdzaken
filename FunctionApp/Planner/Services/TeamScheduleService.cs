using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Planner;

/// <summary>
/// Use-case service voor teamrooster-opvragen.
/// Extracted uit PlannerService (#475).
/// </summary>
internal static class TeamScheduleService
{
    public static async Task<TeamScheduleResponse?> GetTeamScheduleAsync(string team, string? clubCode = null)
    {
        clubCode = ClubScope.Resolve(clubCode);
        if (!await PlannerDataAccess.TeamExistsAsync(team, clubCode))
            return null;

        // #2032: "vandaag" is de Nederlandse datum en het seizoeneinde dat van het seizoen waarin vandaag valt
        // (niet het laatste einde uit de seizoentabel).
        var vandaag     = NederlandseBedrijfsKlok.Vandaag();
        var seizoenen   = await new SqlServerTeamRoosterPoort(
            SystemUtilities.DatabaseConfig.ConnectionString, clubCode, NullLogger.Instance).HaalSeizoenenOpAsync();
        var seizoenEinde = Seizoenskeuze.Kies(seizoenen, vandaag)?.TotEnMet
            ?? vandaag.AddMonths(3);
        var wedstrijden = await PlannerDataAccess.GetFutureMatchesForTeamAsync(team, vandaag, seizoenEinde, clubCode);

        return TeamScheduleBouwer.Bouw(team, vandaag, seizoenEinde, wedstrijden);
    }
}
