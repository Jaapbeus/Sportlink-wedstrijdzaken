using Microsoft.Extensions.Logging;

namespace Planner.Shared.TeamResolution;

public sealed record CanoniekeTeamBron(string Teamnaam, string? BkTeams, string? LeeftijdsCategorie, string? Teamsoort);
public readonly record struct CanoniekeTeamUitkomst(int Teams, int SleutelsBijgewerkt, int DubbelenOpgeruimd, int Fouten);

/// <summary>Dezelfde teamkoppeling en volledigheidscontrole voor bronimport en de daaropvolgende faseverwerking.</summary>
public static class TeamCanonicalisatieRun
{
    public static async Task<CanoniekeTeamUitkomst> VerwerkAsync(IReadOnlyCollection<CanoniekeTeamBron> rijen, string clubCode,
        ILogger log, Func<Task<(int, int)>> migreerSleutels, Func<string, List<CanoniekeTeamBron>, Task> upsertTeam,
        Func<IEnumerable<string>, Task<int>> deactiveerOntbrekende, Func<Task<(int, int, int)>> registreerSchrijfwijzen)
    {
        var groepen = rijen.GroupBy(r => TeamNaamNormalisatie.NormaliseerVoorVergelijking(r.Teamnaam, clubCode), StringComparer.Ordinal)
            .Where(g => g.Key.Length > 0).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
        var (sleutels, dubbelen) = await migreerSleutels();
        var fouten = 0;
        foreach (var (sleutel, groep) in groepen)
        {
            try
            {
                await upsertTeam(sleutel, groep);
            }
            catch (Exception ex)
            {
                fouten++;
                log.LogError("TEAMS CANONICALISATIE - team overgeslagen na {Fouttype}", ex.GetType().Name);
            }
        }
        var gedeactiveerd = await deactiveerOntbrekende(groepen.Keys);
        var (aliassen, onbekend, aliasFouten) = await registreerSchrijfwijzen();
        var teams = groepen.Count - fouten;
        log.LogInformation("TEAMS CANONICALISATIE - {Teams} canonieke teams uit {Rijen} his.teams-rijen, "
            + "{Aliassen} bronschrijfwijzen gekoppeld, {Onbekend} niet herleidbaar "
            + "({Gedeactiveerd} gedeactiveerd, {Fouten} overgeslagen, {SleutelsBijgewerkt} sleutels "
            + "gemigreerd, {DubbelenOpgeruimd} dubbele schrijfwijzen samengevoegd) voor club {ClubCode}",
            teams, rijen.Count, aliassen, onbekend, gedeactiveerd, fouten + aliasFouten, sleutels, dubbelen, clubCode);
        return new(teams, sleutels, dubbelen, fouten + aliasFouten);
    }

    public static async Task<(int Gekoppeld, int Onbekend, int Fouten)> RegistreerSchrijfwijzenAsync(
        IEnumerable<string> schrijfwijzen, string clubCode, Func<string, string, Task<bool>> koppel, ILogger log)
    {
        int gekoppeld = 0, onbekend = 0, fouten = 0;
        foreach (var tekst in schrijfwijzen)
        {
            var sleutel = TeamNaamNormalisatie.NormaliseerVoorVergelijking(tekst, clubCode);
            if (sleutel.Length == 0) continue;
            try
            {
                if (await koppel(tekst, sleutel)) gekoppeld++;
                else onbekend++;
            }
            catch (Exception ex)
            {
                onbekend++;
                fouten++;
                log.LogError("TEAMS CANONICALISATIE - schrijfwijze overgeslagen na {Fouttype}", ex.GetType().Name);
            }
        }
        return (gekoppeld, onbekend, fouten);
    }
}
