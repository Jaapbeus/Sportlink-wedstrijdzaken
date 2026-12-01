using FunctionApp.Postgres.Planner.Repositories;
using Planner.Shared;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner;

/// <summary>
/// Postgres-tier-tegenhanger van <c>FunctionApp/Planner/Services/TeamScheduleService.cs</c> (#888).
/// <para>
/// De zaterdagenlus en de status per zaterdag staan sinds #2032 eenmalig in
/// <c>GedeeldeBron/PlannerDto/TeamScheduleBouwer.cs</c>; alleen de data-aanroepen wijzen naar de Postgres-repositories.
/// </para>
/// </summary>
internal static class TeamScheduleService
{
    internal static async Task<TeamScheduleResponse?> GetTeamScheduleAsync(
        string connectionString, string team, string clubCode)
    {
        if (!await PlannerMatchRepository.TeamExistsAsync(connectionString, team, clubCode))
            return null;

        // #2032: het seizoenseinde is het einde van het seizoen waarin vandaag (Nederlandse datum) valt, of van het
        // eerstvolgende; niet langer de laatste einddatum in de seizoenstabel. Dezelfde terugval als het origineel
        // wanneer public.clubseason leeg is: drie maanden vooruit. Bewust hier en niet in de repository — zo blijft
        // "geen seizoen bekend" zichtbaar als een afwezige waarde in de datalaag in plaats van als een verzonnen datum.
        var vandaag = NederlandseBedrijfsKlok.Vandaag();
        var seizoenen = await TeamRoosterRepository.HaalSeizoenenOpAsync(connectionString, clubCode);
        var seizoenEinde = Seizoenskeuze.Kies(seizoenen, vandaag)?.TotEnMet ?? vandaag.AddMonths(3);
        var wedstrijden = await PlannerMatchRepository.GetFutureMatchesForTeamAsync(
            connectionString, team, vandaag, seizoenEinde, clubCode);

        return TeamScheduleBouwer.Bouw(team, vandaag, seizoenEinde, wedstrijden);
    }
}
