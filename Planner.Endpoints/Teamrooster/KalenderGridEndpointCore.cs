using Microsoft.AspNetCore.Mvc;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

public static class KalenderGridEndpointCore
{
    public static async Task<IActionResult> LeesAsync(ITeamRoosterPoort poort, string? gevraagd, DateOnly vandaag,
        Func<string, Task<List<TeamKenmerkDto>>> leesTeams, Func<Task<List<KalenderTeamPoule>>> leesPoules,
        Func<string, Task<List<KalenderBronRij>>> leesDagen)
    {
        var seizoenen = await poort.HaalSeizoenenOpAsync();
        var (naam, fout) = TeamKenmerkEndpointCore.KiesSeizoen(gevraagd, seizoenen, vandaag);
        if (!string.IsNullOrWhiteSpace(gevraagd) && fout is not null) return fout;
        naam ??= seizoenen.OrderByDescending(s => s.Van).FirstOrDefault()?.Naam;
        var grid = new KalenderGridDto
        {
            Seizoen = naam,
            Seizoenen = seizoenen.OrderByDescending(s => s.Van).Select(s => s.Naam).ToList()
        };
        if (naam is not null)
        {
            // De lokale poulekopie heeft geen seizoenssleutel. Gebruik haar alleen tijdens het gekozen seizoen.
            var actueel = seizoenen.Any(s => s.Naam == naam && s.Van <= vandaag && vandaag <= s.TotEnMet);
            var instellingen = await poort.HaalClubInstellingenOpAsync();
            grid.Teams = KalenderGrid.Teams(await leesTeams(naam), instellingen.IngesteldeKalenderRegio,
                actueel ? await leesPoules() : null);
            grid.Kolommen = KalenderGrid.Kolommen(naam, grid.Teams, await leesDagen(naam));
        }
        return new OkObjectResult(grid);
    }
}
