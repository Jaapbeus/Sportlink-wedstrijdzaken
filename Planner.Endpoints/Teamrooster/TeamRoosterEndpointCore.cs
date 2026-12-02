using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Planner.Shared;
using Planner.Shared.Email;

namespace Planner.Endpoints.Teamrooster;

/// <summary>Body van <c>PUT api/beheer/teams/{teamId}/categorie</c>: "A", "B" of null/leeg (niet ingesteld).</summary>
public sealed class TeamCategorieAanvraag
{
    public string? Categorie { get; set; }
}

/// <summary>Body van <c>PUT api/beheer/teams/{teamId}/snipperdag</c>; <c>gebruikt</c> is verplicht.</summary>
public sealed class TeamSnipperdagAanvraag
{
    public bool? Gebruikt { get; set; }

    /// <summary>Seizoen in de vorm "2026/2027" dat de pagina toont; leeg = het seizoen waarin vandaag valt.</summary>
    public string? Seizoen { get; set; }
}

/// <summary>
/// HTTP-vertaling van <c>GET api/planner/team-schedule?weergave=speeldagen</c> (#2032), voor beide databasetiers:
/// de queryparameters lezen en de uitkomst van <see cref="TeamRoosterOrkestratie"/> naar een statuscode en JSON
/// zetten. Autorisatie en databasetoegang blijven bij de tier.
/// </summary>
public static class TeamRoosterEndpointCore
{
    public const string WeergaveSpeeldagen = "speeldagen";
    public const string GeenSeizoenMelding = "Er is geen seizoen bekend voor deze club. Synchroniseer eerst de seizoenen.";

    /// <summary>Vraagt de aanvrager het rooster per speeldag (<c>weergave=speeldagen</c>)?</summary>
    public static bool IsSpeeldagenWeergave(IQueryCollection query)
        => string.Equals(query["weergave"].ToString().Trim(), WeergaveSpeeldagen, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Leest <c>teamId</c> of <c>team</c> (een geldige <c>teamId</c> wint), <c>wedstrijdcode</c>, <c>veldVanaf</c>
    /// (strikt jjjj-MM-dd) en <c>veldAantal</c> (hele getal; de orkestratie begrenst op 1 t/m 12). Een fout geeft 400.
    /// </summary>
    public static (TeamRoosterVraag? Vraag, IActionResult? Fout) LeesVraag(IQueryCollection query)
    {
        int? teamId = null;
        var teamIdTekst = query["teamId"].ToString().Trim();
        if (teamIdTekst.Length > 0)
        {
            if (!int.TryParse(teamIdTekst, out var id) || id <= 0)
                return (null, Fout("Query parameter 'teamId' moet een positief geheel getal zijn."));
            teamId = id;
        }

        var team = query["team"].ToString().Trim();
        if (teamId is null && team.Length == 0)
            return (null, Fout("Query parameter 'teamId' of 'team' is verplicht."));

        long? wedstrijdcode = null;
        var codeTekst = query["wedstrijdcode"].ToString().Trim();
        if (codeTekst.Length > 0)
        {
            if (!long.TryParse(codeTekst, out var code) || code <= 0)
                return (null, Fout("Query parameter 'wedstrijdcode' moet een positief geheel getal zijn."));
            wedstrijdcode = code;
        }

        DateOnly? veldVanaf = null;
        var vanafTekst = query["veldVanaf"].ToString().Trim();
        if (vanafTekst.Length > 0)
        {
            if (!ModelDatum.TryParse(vanafTekst, out var vanaf))
                return (null, Fout("Query parameter 'veldVanaf' moet een datum in de vorm jjjj-MM-dd zijn."));
            veldVanaf = vanaf;
        }

        var aantal = TeamRoosterOrkestratie.StandaardVeldAantal;
        var aantalTekst = query["veldAantal"].ToString().Trim();
        if (aantalTekst.Length > 0 && !int.TryParse(aantalTekst, out aantal))
            return (null, Fout("Query parameter 'veldAantal' moet een geheel getal zijn."));

        return (new TeamRoosterVraag(teamId, team.Length == 0 ? null : team, wedstrijdcode, veldVanaf, aantal), null);
    }

    /// <summary>
    /// De hele aanroep voor een tier die alleen zijn poort levert: vraag lezen (400 bij een fout), rooster ophalen
    /// met de Nederlandse datum van vandaag en de uitkomst vertalen. Tier-onafhankelijk; geen databasetoegang hier.
    /// </summary>
    public static async Task<IActionResult> VerwerkAsync(IQueryCollection query, ITeamRoosterPoort poort)
    {
        var (vraag, fout) = LeesVraag(query);
        if (fout is not null) return fout;

        var uitkomst = await TeamRoosterOrkestratie.HaalOpAsync(
            poort, vraag!, NederlandseBedrijfsKlok.Vandaag(), DateTimeOffset.UtcNow);
        return Vertaal(uitkomst, vraag!);
    }

    /// <summary>404 bij een onbekend team of een club zonder seizoen, anders 200 met het rooster.</summary>
    public static IActionResult Vertaal(TeamRoosterUitkomst uitkomst, TeamRoosterVraag vraag) => uitkomst.Soort switch
    {
        TeamRoosterUitkomstSoort.TeamNietGevonden => new NotFoundObjectResult(new
        {
            error = vraag.TeamId is { } id && vraag.TeamNaam is null ? $"Team met id {id} niet gevonden." : $"Team '{vraag.TeamNaam}' niet gevonden.",
        }),
        TeamRoosterUitkomstSoort.WedstrijdNietEenduidig => new ConflictObjectResult(new
        {
            error = "De gekozen wedstrijd hoort niet eenduidig bij een seizoen of competitie-indeling."
        }),
        TeamRoosterUitkomstSoort.GeenSeizoen => new NotFoundObjectResult(new { error = GeenSeizoenMelding }),
        _ => new OkObjectResult(TeamRoosterResponseMapping.Van(uitkomst.Resultaat!)),
    };

    private static IActionResult Fout(string melding) => new BadRequestObjectResult(new { error = melding });
}
