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
}
