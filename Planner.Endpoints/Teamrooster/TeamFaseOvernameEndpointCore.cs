using Microsoft.AspNetCore.Mvc;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

public static class TeamFaseOvernameEndpointCore
{
    public static async Task<IActionResult> VerwerkAsync(TeamFaseOvernameAanvraag? aanvraag,
        Func<Task<IReadOnlyList<SeizoenPeriode>>> leesSeizoenen, Func<TeamFaseOvernameAanvraag, Task<int?>> neemOver)
    {
        if (!TeamFaseOvername.IsGeldig(aanvraag))
            return new BadRequestObjectResult(new { error = "Selecteer een geldige voorvertoning met ten hoogste 500 verschillende teams." });
        var (_, fout) = TeamKenmerkEndpointCore.KiesSeizoen(aanvraag!.Seizoen, await leesSeizoenen(), default);
        if (fout is not null) return fout;
        var aantal = await neemOver(aanvraag);
        return aantal is null
            ? new ConflictObjectResult(new { error = "De teamkeuze of Sportlink-indeling is intussen gewijzigd. Laad de voorvertoning opnieuw." })
            : new OkObjectResult(new TeamFaseOvernameResultaat(aantal.Value));
    }
}
