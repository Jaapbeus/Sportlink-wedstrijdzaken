using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

public static class TeamFaseKenmerken
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static List<TeamFaseIndelingDto> LeesHistorie(string? json) =>
        json is null ? [] : JsonSerializer.Deserialize<List<TeamFaseIndelingDto>>(json, Json) ?? [];

    public static async Task<IActionResult> ZetKeuzeAsync(TeamFaseKeuzeAanvraag? aanvraag, int teamId,
        Func<Task<IReadOnlyList<SeizoenPeriode>>> leesSeizoenen, Func<string, TeamFaseKeuzeAanvraag, Task<bool>> zet)
    {
        if (string.IsNullOrWhiteSpace(aanvraag?.Seizoen))
            return new BadRequestObjectResult(new { error = TeamKenmerkEndpointCore.SeizoenFormaatMelding });
        if (aanvraag.CategorieKeuze is null && aanvraag.RegioKeuze is null)
            return new BadRequestObjectResult(new { error = "Geef een categorie- of regiokeuze op." });
        if (aanvraag.CategorieKeuze is not (null or "sportlink" or "handmatig")
            || (aanvraag.CategorieKeuze == "handmatig" ? aanvraag.Categorie is not ("A" or "B") : aanvraag.Categorie is not null))
            return new BadRequestObjectResult(new { error = "Kies Sportlink volgen of stel de categorie in op A of B." });
        if (aanvraag.RegioKeuze is not (null or "sportlink" or "clubstandaard" or "handmatig")
            || (aanvraag.RegioKeuze == "handmatig" ? !KnvbKalenderRegios.Alle.Contains(aanvraag.KalenderRegio)
                : aanvraag.KalenderRegio is not null))
            return new BadRequestObjectResult(new { error = "Kies Sportlink, de clubstandaard of een geldige KNVB-kalender." });
        var (seizoen, fout) = TeamKenmerkEndpointCore.KiesSeizoen(aanvraag.Seizoen, await leesSeizoenen(), default);
        if (fout is not null) return fout;
        return await zet(seizoen!, aanvraag)
            ? new OkObjectResult(new { teamId, seizoen })
            : new NotFoundObjectResult(new { error = TeamKenmerkEndpointCore.TeamNietGevondenMelding });
    }
}
