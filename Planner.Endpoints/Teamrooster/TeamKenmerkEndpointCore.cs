using Microsoft.AspNetCore.Mvc;

namespace Planner.Endpoints.Teamrooster;

/// <summary>
/// Tier-onafhankelijke invoercontrole van de teamkenmerk-endpoints (#2032). De tiers doen alleen de database.
/// </summary>
public static class TeamKenmerkEndpointCore
{
    public const string TeamNietGevondenMelding = "Team niet gevonden.";
    public const string GeenSeizoenMelding = "Er is geen seizoen bekend voor deze club; de snipperdag kan niet worden vastgelegd.";
    public const string GebruiktOntbreektMelding = "Veld 'gebruikt' is verplicht (true of false).";

    /// <summary>Null = geldig, met de genormaliseerde categorie ("A", "B" of null); anders de 400-respons.</summary>
    public static IActionResult? ControleerCategorie(TeamCategorieAanvraag? verzoek, out string? categorie)
    {
        categorie = null;
        if (verzoek is null)
            return new BadRequestObjectResult(new { error = TeamKenmerkValidatie.FoutMelding });
        return TeamKenmerkValidatie.TryNormaliseerCategorie(verzoek.Categorie, out categorie, out var fout)
            ? null
            : new BadRequestObjectResult(new { error = fout });
    }

    /// <summary>Null = geldig; anders de 400-respons.</summary>
    public static IActionResult? ControleerSnipperdag(TeamSnipperdagAanvraag? verzoek, out bool gebruikt)
    {
        gebruikt = verzoek?.Gebruikt ?? false;
        return verzoek?.Gebruikt is null ? new BadRequestObjectResult(new { error = GebruiktOntbreektMelding }) : null;
    }

    /// <summary>Valideert de body en schrijft via <paramref name="zet"/> (false = onbekend team): 400, 404 of 200.</summary>
    public static async Task<IActionResult> ZetCategorieAsync(
        TeamCategorieAanvraag? aanvraag, int teamId, Func<string?, Task<bool>> zet)
    {
        if (ControleerCategorie(aanvraag, out var categorie) is { } fout) return fout;
        return await zet(categorie)
            ? new OkObjectResult(new { teamId, categorie })
            : new NotFoundObjectResult(new { error = TeamNietGevondenMelding });
    }

    /// <summary>
    /// Valideert de body, kiest het seizoen van vandaag via <paramref name="seizoenNaam"/> (null = geen seizoen: 404) en
    /// schrijft via <paramref name="zet"/> (false = onbekend team: 404).
    /// </summary>
    public static async Task<IActionResult> ZetSnipperdagAsync(
        TeamSnipperdagAanvraag? aanvraag, int teamId, Func<Task<string?>> seizoenNaam, Func<string, bool, Task<bool>> zet)
    {
        if (ControleerSnipperdag(aanvraag, out var gebruikt) is { } fout) return fout;
        if (await seizoenNaam() is not { } seizoen)
            return new NotFoundObjectResult(new { error = GeenSeizoenMelding });
        return await zet(seizoen, gebruikt)
            ? new OkObjectResult(new { teamId, seizoen, gebruikt })
            : new NotFoundObjectResult(new { error = TeamNietGevondenMelding });
    }
}
