using Microsoft.Extensions.Logging;

namespace Planner.Shared.TeamResolution;

public readonly record struct SleutelMigratieDoel(
    int TeamId, string Teamnaam, string OudeSleutel, int? OudeLeeftijd, int? OudTeamNummer,
    string NieuweSleutel, int? NieuweLeeftijd, int? NieuwTeamNummer)
{
    public bool Ongewijzigd => OudeSleutel == NieuweSleutel && OudeLeeftijd == NieuweLeeftijd && OudTeamNummer == NieuwTeamNummer;
}

public static class TeamSleutelMigratie
{
    public static async Task<(int Bijgewerkt, int Opgeruimd)> VerwerkAsync(
        IEnumerable<(int TeamId, string Teamnaam, string OudeSleutel, int? OudeLeeftijd, int? OudTeamNummer)> teams,
        string clubCode, ILogger log, Func<int, int, Task> voegSamen, Func<SleutelMigratieDoel, Task> werkBij,
        Func<Task<int>> migreerAliassen)
    {
        var doelen = teams.Select(r =>
        {
            var componenten = TeamNaamNormalisatie.Parse(r.Teamnaam, clubCode);
            return new SleutelMigratieDoel(r.TeamId, r.Teamnaam, r.OudeSleutel, r.OudeLeeftijd, r.OudTeamNummer,
                TeamNaamNormalisatie.NormaliseerVoorVergelijking(r.Teamnaam, clubCode), componenten?.LeeftijdNummer, componenten?.TeamNummer);
        }).Where(r => r.NieuweSleutel.Length > 0).ToArray();
        if (doelen.All(r => r.Ongewijzigd)) return (0, 0);

        int bijgewerkt = 0, opgeruimd = 0;
        foreach (var groep in doelen.GroupBy(r => r.NieuweSleutel, StringComparer.Ordinal))
        {
            // Behoud de rij die de sleutel al had en anders de oudste rij.
            var winnaar = groep.FirstOrDefault(r => r.OudeSleutel == r.NieuweSleutel, groep.MinBy(r => r.TeamId));
            foreach (var verliezer in groep.Where(r => r.TeamId != winnaar.TeamId))
            {
                await voegSamen(verliezer.TeamId, winnaar.TeamId);
                opgeruimd++;
            }
            if (winnaar.Ongewijzigd) continue;
            await werkBij(winnaar);
            bijgewerkt++;
        }
        var aliassen = await migreerAliassen();
        if (aliassen > 0) log.LogInformation("TEAMS CANONICALISATIE - {Aantal} aliassleutels gemigreerd", aliassen);
        return (bijgewerkt, opgeruimd);
    }
}
