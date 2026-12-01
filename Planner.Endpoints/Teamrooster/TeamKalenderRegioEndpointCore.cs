using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

public sealed class TeamKalenderRegioAanvraag
{
    public string? Seizoen { get; set; }
    [JsonProperty(Required = Required.AllowNull)]
    public string? Regio { get; set; }
}

public static class TeamKalenderRegioEndpointCore
{
    public static async Task<IActionResult> OverzichtAsync(ITeamRoosterPoort poort, string? gevraagd, DateOnly vandaag,
        Func<string?, Task<List<TeamKenmerkDto>>> leesTeams)
    {
        var seizoenen = await poort.HaalSeizoenenOpAsync();
        var (seizoen, fout) = TeamKenmerkEndpointCore.KiesSeizoen(gevraagd, seizoenen, vandaag);
        if (!string.IsNullOrEmpty(gevraagd) && fout is not null) return fout;
        return new OkObjectResult(new TeamKenmerkenOverzicht
        {
            Seizoen = seizoen,
            Seizoenen = seizoenen.OrderByDescending(s => s.Van).Select(s => s.Naam).ToList(),
            ClubRegio = (await poort.HaalClubInstellingenOpAsync()).IngesteldeKalenderRegio,
            Teams = await leesTeams(seizoen)
        });
    }

    public static async Task<IActionResult> ZetAsync(TeamKalenderRegioAanvraag? aanvraag, int teamId,
        Func<Task<IReadOnlyList<SeizoenPeriode>>> leesSeizoenen, Func<string, string?, Task<bool>> zet)
    {
        if (string.IsNullOrWhiteSpace(aanvraag?.Seizoen))
            return new BadRequestObjectResult(new { error = TeamKenmerkEndpointCore.SeizoenFormaatMelding });
        if (aanvraag.Regio is not null && !KnvbKalenderRegios.Alle.Contains(aanvraag.Regio))
            return new BadRequestObjectResult(new { error = "Onbekende KNVB-regio." });
        var (seizoen, fout) = TeamKenmerkEndpointCore.KiesSeizoen(aanvraag.Seizoen, await leesSeizoenen(), default);
        if (fout is not null) return fout;
        return await zet(seizoen!, aanvraag.Regio)
            ? new OkObjectResult(new { teamId, seizoen, aanvraag.Regio })
            : new NotFoundObjectResult(new { error = TeamKenmerkEndpointCore.TeamNietGevondenMelding });
    }
}
