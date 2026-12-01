using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Http;
using Planner.Shared;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>De beheeracties van één club. De Functions controleren de rol en leveren hun tiergebonden lees- en schrijfmethoden.</summary>
public sealed class TeamKenmerkHttp(ITeamRoosterPoort poort, Func<string?, Task<List<TeamKenmerkDto>>> lees,
    Func<int, string?, Task<bool>> categorie, Func<int, string, bool, Task<bool>> snipperdag,
    Func<int, string, string?, Task<bool>> regio, Func<int, string, TeamFaseKeuzeAanvraag, Task<bool>> fase)
{
    public Task<IActionResult> OverzichtAsync(HttpRequest req) =>
        TeamKalenderRegioEndpointCore.OverzichtAsync(poort, req.Query["seizoen"].ToString(), NederlandseBedrijfsKlok.Vandaag(), lees);

    public async Task<IActionResult> KenmerkenAsync()
    {
        var seizoen = Seizoenskeuze.Kies(await poort.HaalSeizoenenOpAsync(), NederlandseBedrijfsKlok.Vandaag());
        return new OkObjectResult(await lees(seizoen?.Naam));
    }

    public Task<IActionResult> CategorieAsync(HttpRequest req, int teamId) =>
        BoundedRequestBodyReader.ExecuteJsonAsync<TeamCategorieAanvraag>(req, aanvraag =>
            TeamKenmerkEndpointCore.ZetCategorieAsync(aanvraag, teamId, keuze => categorie(teamId, keuze)));

    public Task<IActionResult> SnipperdagAsync(HttpRequest req, int teamId) =>
        BoundedRequestBodyReader.ExecuteJsonAsync<TeamSnipperdagAanvraag>(req, aanvraag =>
            TeamKenmerkEndpointCore.ZetSnipperdagAsync(aanvraag, teamId, poort.HaalSeizoenenOpAsync, NederlandseBedrijfsKlok.Vandaag(),
                (seizoen, gebruikt) => snipperdag(teamId, seizoen, gebruikt)));

    public Task<IActionResult> RegioAsync(HttpRequest req, int teamId) =>
        BoundedRequestBodyReader.ExecuteJsonAsync<TeamKalenderRegioAanvraag>(req, aanvraag =>
            TeamKalenderRegioEndpointCore.ZetAsync(aanvraag, teamId, poort.HaalSeizoenenOpAsync,
                (seizoen, keuze) => regio(teamId, seizoen, keuze)));

    public Task<IActionResult> FaseKeuzeAsync(HttpRequest req, int teamId) =>
        BoundedRequestBodyReader.ExecuteJsonAsync<TeamFaseKeuzeAanvraag>(req, aanvraag =>
            TeamFaseKenmerken.ZetKeuzeAsync(aanvraag, teamId, poort.HaalSeizoenenOpAsync,
                (seizoen, keuze) => fase(teamId, seizoen, keuze)));
}
