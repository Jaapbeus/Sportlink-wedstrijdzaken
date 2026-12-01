using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>
/// Tier-onafhankelijke invoercontrole van de teamkenmerk-endpoints (#2032). De tiers doen alleen de database.
/// </summary>
public static partial class TeamKenmerkEndpointCore
{
    public const string TeamNietGevondenMelding = "Team niet gevonden.";
    public const string GeenSeizoenMelding = "Er is geen seizoen bekend voor deze club; de snipperdag kan niet worden vastgelegd.";
    public const string SeizoenFormaatMelding = "Ongeldig seizoen: gebruik de vorm jjjj/jjjj, bijvoorbeeld 2026/2027.";
    public const string SeizoenOnbekendMelding = "Dit seizoen is niet bekend voor deze club.";
    public const string GebruiktOntbreektMelding = "Veld 'gebruikt' is verplicht (true of false).";

    [GeneratedRegex(@"^\d{4}/\d{4}$")]
    private static partial Regex SeizoenNaamFormaatRegex();

    private static readonly Regex SeizoenNaamFormaat = SeizoenNaamFormaatRegex();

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
    /// Het seizoen waarvoor de snipperdag geldt: <paramref name="gevraagd"/> (vorm "jjjj/jjjj", getrimd) als dat een seizoen van de
    /// club is, anders 400 met een Nederlandse melding; leeg betekent het seizoen waarin <paramref name="vandaag"/> valt (of het
    /// eerstvolgende), en zonder seizoen 404. Lezen en schrijven gebruiken dezelfde seizoennaam als het teamrooster.
    /// </summary>
    public static (string? Seizoen, IActionResult? Fout) KiesSeizoen(
        string? gevraagd, IReadOnlyList<SeizoenPeriode> seizoenen, DateOnly vandaag)
    {
        var naam = gevraagd?.Trim();
        if (string.IsNullOrEmpty(naam))
            return Seizoenskeuze.Kies(seizoenen, vandaag)?.Naam is { } huidig
                ? (huidig, null)
                : (null, new NotFoundObjectResult(new { error = GeenSeizoenMelding }));
        if (!SeizoenNaamFormaat.IsMatch(naam))
            return (null, new BadRequestObjectResult(new { error = SeizoenFormaatMelding }));
        return seizoenen.FirstOrDefault(s => s.Naam == naam) is { } gevonden
            ? (gevonden.Naam, null)
            : (null, new BadRequestObjectResult(new { error = SeizoenOnbekendMelding }));
    }

    /// <summary>
    /// Valideert de body, kiest het seizoen via <see cref="KiesSeizoen"/> (de gevraagde of dat van vandaag; 400 of 404 bij een
    /// fout) en schrijft via <paramref name="zet"/> (false = onbekend team: 404).
    /// </summary>
    public static async Task<IActionResult> ZetSnipperdagAsync(
        TeamSnipperdagAanvraag? aanvraag, int teamId, Func<Task<IReadOnlyList<SeizoenPeriode>>> seizoenen, DateOnly vandaag,
        Func<string, bool, Task<bool>> zet)
    {
        if (ControleerSnipperdag(aanvraag, out var gebruikt) is { } fout) return fout;
        if (!string.IsNullOrWhiteSpace(aanvraag!.Seizoen) && !SeizoenNaamFormaat.IsMatch(aanvraag.Seizoen.Trim()))
            return new BadRequestObjectResult(new { error = SeizoenFormaatMelding });
        var (seizoen, seizoenFout) = KiesSeizoen(aanvraag.Seizoen, await seizoenen(), vandaag);
        if (seizoenFout is not null) return seizoenFout;
        return await zet(seizoen!, gebruikt)
            ? new OkObjectResult(new { teamId, seizoen, gebruikt })
            : new NotFoundObjectResult(new { error = TeamNietGevondenMelding });
    }
}
