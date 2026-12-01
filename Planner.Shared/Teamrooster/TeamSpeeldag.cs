using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

/// <summary>Een teamrij uit <c>his.teams</c> (Sportlink <c>/teams</c>) zoals het teamrooster hem nodig heeft.</summary>
public sealed record HisTeamRij(string? Teamnaam, string? Competitiesoort, long? Poulecode, string? Speeldag);

/// <summary>
/// De speeldag van een team in Sportlink tegenover de clubinstelling Speeldag (#2045). Een team met een andere
/// speeldag (bijvoorbeeld 35+ op vrijdag, of "Week") staat niet in de teamkeuze van het teamrooster en krijgt in het
/// e-mailantwoord geen voorgestelde datums, omdat het rooster de verkeerde dag zou tonen. Een lege of onbekende speeldag
/// verbergt een team nooit.
/// </summary>
public static class TeamSpeeldag
{
    /// <summary>De niet-lege speeldagteksten van de reguliere competitie van het team, gevonden via zijn schrijfwijzen.</summary>
    public static IReadOnlyList<string> Speeldagen(IEnumerable<HisTeamRij> rijen, IEnumerable<string> schrijfwijzen)
    {
        var namen = new HashSet<string>(schrijfwijzen.Select(s => s.Trim()), StringComparer.OrdinalIgnoreCase);
        return rijen
            .Where(r => PouleSpeelschema.IsReguliereCompetitie(r.Competitiesoort) && r.Teamnaam is not null
                && namen.Contains(r.Teamnaam.Trim()) && !string.IsNullOrWhiteSpace(r.Speeldag))
            .Select(r => r.Speeldag!.Trim())
            .ToList();
    }

    /// <summary>
    /// Waar als er herkenbare speeldagen zijn en geen ervan de clubspeeldag is (hoofdletterongevoelig; "Week" telt als een
    /// andere dag). Een onbekende waarde telt niet mee (Codex-review #2048): zonder herkenbare speeldag blijft het team
    /// zichtbaar en krijgt het voorstellen. Heeft een team meerdere vermeldingen, dan verbergt alleen het ontbreken van
    /// de clubdag in al die herkenbare vermeldingen.
    /// </summary>
    public static bool IsAndereDag(IReadOnlyCollection<string> speeldagen, DayOfWeek clubSpeeldag)
    {
        var herkend = speeldagen.Select(s => s.Trim().ToLowerInvariant()).Where(IsHerkend).ToList();
        return herkend.Count > 0 && !herkend.Any(s => Weekdagen.TryGetValue(s, out var dag) && dag == clubSpeeldag);
    }

    /// <summary>"Week" staat in Sportlink voor doordeweeks: herkend, maar nooit de (zaterdag- of zondag)clubdag.</summary>
    private const string Doordeweeks = "week";

    private static readonly Dictionary<string, DayOfWeek> Weekdagen = new()
    {
        ["maandag"] = DayOfWeek.Monday,
        ["dinsdag"] = DayOfWeek.Tuesday,
        ["woensdag"] = DayOfWeek.Wednesday,
        ["donderdag"] = DayOfWeek.Thursday,
        ["vrijdag"] = DayOfWeek.Friday,
        ["zaterdag"] = DayOfWeek.Saturday,
        ["zondag"] = DayOfWeek.Sunday,
    };

    private static bool IsHerkend(string speeldag) => speeldag == Doordeweeks || Weekdagen.ContainsKey(speeldag);

    /// <summary>De teams uit <paramref name="teams"/> die een andere speeldag hebben dan de club (voor de teamkeuze van het rooster).</summary>
    public static HashSet<int> TeamIdsMetAndereDag(
        IEnumerable<(int TeamId, string Teamnaam)> teams, IEnumerable<(int TeamId, string Alias)> aliassen,
        IEnumerable<HisTeamRij> rijen, DayOfWeek clubSpeeldag)
    {
        var lijst = rijen.ToList();
        var aliasPerTeam = aliassen.ToLookup(a => a.TeamId, a => a.Alias);
        return teams
            .Where(t => IsAndereDag(Speeldagen(lijst, aliasPerTeam[t.TeamId].Append(t.Teamnaam)).ToList(), clubSpeeldag))
            .Select(t => t.TeamId)
            .ToHashSet();
    }
}
