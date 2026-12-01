using BlazorAdmin.Models;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Services;

/// <summary>
/// Filteren, fasescheiding, samenvoegen van velduitkomsten en wedstrijdkeuze van het teamrooster (#2032).
/// Pure functies zonder Blazor of HTTP.
/// </summary>
public static class TeamroosterRaster
{
    /// <summary>Eén zichtbare rij; <see cref="FaseScheiding"/> is gezet als de fase hier wisselt.</summary>
    public sealed record Rij(TeamRoosterDagDto Dag, int? FaseScheiding);

    /// <summary>
    /// Filtert de dagen. "Voorstelbaar" werkt alleen met een gekozen wedstrijd (zonder wedstrijd is er niets
    /// beoordeeld); de overige dagen blijven met hun reden bereikbaar zodra het filter uit staat.
    /// </summary>
    public static IReadOnlyList<TeamRoosterDagDto> Filter(
        IEnumerable<TeamRoosterDagDto> dagen, bool alleenVoorstelbaar, bool alleenVrij, bool wedstrijdGekozen)
    {
        var resultaat = dagen;
        if (alleenVoorstelbaar && wedstrijdGekozen) resultaat = resultaat.Where(d => d.Voorstelbaar);
        if (alleenVrij) resultaat = resultaat.Where(d => d.Status == "vrij");
        return resultaat.ToList();
    }

    /// <summary>Zet de gefilterde dagen om in rijen en markeert waar de fase wisselt.</summary>
    public static IReadOnlyList<Rij> Rijen(IReadOnlyList<TeamRoosterDagDto> dagen)
    {
        var rijen = new List<Rij>(dagen.Count);
        for (var i = 0; i < dagen.Count; i++)
        {
            var dag = dagen[i];
            var wisselt = i > 0 && dag.Fase.HasValue && dag.Fase != dagen[i - 1].Fase;
            rijen.Add(new Rij(dag, wisselt ? dag.Fase : null));
        }
        return rijen;
    }

    /// <summary>
    /// Voegt de velduitkomsten van een vervolgportie ("Meer velden controleren") samen met het bestaande raster.
    /// Een nieuwe rij met een echte velduitkomst vervangt de bestaande rij van dezelfde datum; al gecontroleerde
    /// rijen blijven staan. Zo gaat een eerdere portie nooit verloren, ook als het antwoord die niet herhaalt.
    /// </summary>
    public static List<TeamRoosterDagDto> VoegVeldUitkomstenSamen(
        IReadOnlyList<TeamRoosterDagDto> bestaand, IReadOnlyList<TeamRoosterDagDto> nieuw)
    {
        var perDatum = nieuw.Where(d => HeeftVeldUitkomst(d) && d.Datum is not null)
            .GroupBy(d => d.Datum!)
            .ToDictionary(g => g.Key, g => g.Last());
        var samengevoegd = bestaand
            .Select(d => d.Datum is not null && perDatum.TryGetValue(d.Datum, out var nieuweRij) && !HeeftVeldUitkomst(d)
                ? nieuweRij
                : d)
            .ToList();

        // Een datum die alleen in het nieuwe antwoord staat blijft niet verloren.
        var bekend = samengevoegd.Select(d => d.Datum).ToHashSet();
        samengevoegd.AddRange(nieuw.Where(d => d.Datum is not null && !bekend.Contains(d.Datum)));
        return samengevoegd.OrderBy(d => d.Datum, StringComparer.Ordinal).ToList();
    }

    private static bool HeeftVeldUitkomst(TeamRoosterDagDto dag) =>
        dag.Veld?.Oordeel is not null and not "niet-gecontroleerd";

    /// <summary>Eerste datum van de lijst die nog gecontroleerd moet worden; de ingang van de vervolgportie.</summary>
    public static string? VolgendeVeldVanaf(IReadOnlyList<string>? veldNogTeControleren) =>
        veldNogTeControleren is { Count: > 0 } ? veldNogTeControleren[0] : null;

    /// <summary>
    /// Datums die de server nog als ongecontroleerd meldt min de datums waarvan de client al een veldoordeel heeft.
    /// De server onthoudt eerdere porties niet; de client houdt dus zelf bij wat al klaar is. Oplopend gesorteerd.
    /// </summary>
    public static List<string> RestVeldDatums(IEnumerable<string>? serverLijst, IEnumerable<TeamRoosterDagDto> dagen)
    {
        var klaar = dagen.Where(d => d.Datum is not null && HeeftVeldUitkomst(d)).Select(d => d.Datum!).ToHashSet();
        return (serverLijst ?? []).Where(d => !klaar.Contains(d)).Distinct().Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Verwerkt een vervolgportie: voegt de uitkomsten samen en berekent opnieuw wat er nog rest.
    /// Het antwoord van de server is de lijst "nog te controleren" uit zijn eigen gezichtspunt.
    /// </summary>
    public static (List<TeamRoosterDagDto> Dagen, List<string> Restant) VerwerkVeldPortie(
        IReadOnlyList<TeamRoosterDagDto> bestaand, TeamRoosterResponse portie)
    {
        var dagen = VoegVeldUitkomstenSamen(bestaand, portie.Speeldagen);
        return (dagen, RestVeldDatums(portie.VeldNogTeControleren, dagen));
    }

    /// <summary>Een keuze in de wedstrijdlijst van het team.</summary>
    public sealed record WedstrijdKeuze(long Wedstrijdcode, string Label, string? Datum);

    /// <summary>
    /// Wedstrijden die als uitgangspunt kunnen dienen: de lijst <c>KiesbareWedstrijden</c> van de server (ook
    /// doordeweekse wedstrijden naast zaterdagwedstrijden) plus de gekozen wedstrijd als die ontbreekt. Alleen
    /// wedstrijden met een wedstrijdcode.
    /// </summary>
    public static IReadOnlyList<WedstrijdKeuze> WedstrijdKeuzes(TeamRoosterResponse antwoord)
    {
        IEnumerable<TeamRoosterWedstrijdDto> kandidaten = antwoord.KiesbareWedstrijden;
        if (antwoord.GekozenWedstrijd is not null) kandidaten = kandidaten.Append(antwoord.GekozenWedstrijd);

        return kandidaten
            .Where(w => w.Wedstrijdcode.HasValue)
            .GroupBy(w => w.Wedstrijdcode!.Value)
            .Select(g => g.First())
            .OrderBy(w => w.Datum, StringComparer.Ordinal)
            .Select(w => new WedstrijdKeuze(w.Wedstrijdcode!.Value, TeamroosterWeergave.KeuzeTekst(w), w.Datum))
            .ToList();
    }

    /// <summary>Zoekfilter voor de teamkeuze: hoofdletterongevoelig op een deel van de naam.</summary>
    public static IReadOnlyList<TeamKeuzeDto> FilterTeams(IEnumerable<TeamKeuzeDto> teams, string? zoek)
    {
        var lijst = teams.OrderBy(t => t.Teamnaam, StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(zoek)) return lijst.ToList();
        var term = zoek.Trim();
        return lijst.Where(t => t.Teamnaam.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
    }
}
