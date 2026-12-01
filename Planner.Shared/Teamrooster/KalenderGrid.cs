using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

public sealed record KalenderTeamPoule(int TeamId, long? Poulecode, string? Competitiesoort,
    string? Competitie, string? Klasse, int? Speelschema);

public sealed record KalenderBronRij(string Regio, string Spoor, string Status, DateOnly? Startdatum,
    DateOnly? Datum, string? Dagtype, int? Fase);

public static class KalenderGrid
{
    /// <summary>Koppel reguliere poules via unieke club-eigen schrijfwijzen; dubbele aliassen binnen één team mogen.</summary>
    public static List<KalenderTeamPoule> KoppelPoules(IEnumerable<(int TeamId, string Naam)> namen,
        IEnumerable<(string? Naam, long? Poulecode, string? Competitiesoort, string? Competitie, string? Klasse, int? Speelschema)> poules)
    {
        var perNaam = namen.Where(n => !string.IsNullOrWhiteSpace(n.Naam))
            .ToLookup(n => n.Naam.Trim(), n => n.TeamId, StringComparer.OrdinalIgnoreCase);
        var uniek = perNaam.Where(g => g.Distinct().Count() == 1)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var resultaat = new List<KalenderTeamPoule>();
        foreach (var p in poules.Where(p => PouleSpeelschema.IsReguliereCompetitie(p.Competitiesoort)))
        {
            if (p.Naam is not null && uniek.TryGetValue(p.Naam.Trim(), out var id))
                resultaat.Add(new(id, p.Poulecode, p.Competitiesoort, p.Competitie, p.Klasse, p.Speelschema));
        }
        return resultaat;
    }

    public static List<KalenderGridTeam> Teams(IEnumerable<TeamKenmerkDto> teams, string? clubRegio,
        IEnumerable<KalenderTeamPoule> poules)
    {
        var perTeam = poules.ToLookup(p => p.TeamId);
        return teams.Select(t => new KalenderGridTeam
        {
            TeamId = t.TeamId, Teamnaam = t.Teamnaam, Regio = t.KalenderRegio ?? clubRegio,
            Spoor = BepaalSpoor(t, perTeam[t.TeamId])
        }).ToList();
    }

    private static string? BepaalSpoor(TeamKenmerkDto team, IEnumerable<KalenderTeamPoule> poules)
    {
        var regulier = poules.Where(p => p.Poulecode.HasValue && PouleSpeelschema.IsReguliereCompetitie(p.Competitiesoort)).ToList();
        if (regulier.Select(p => p.Poulecode).Distinct().Count() != 1) return null;
        // Meerdere schrijfwijzen mogen dezelfde poule bevestigen, maar geen tegenstrijdig schema opleveren.
        var sporen = regulier.Select(p =>
        {
            var (categorie, _) = KnvbCategorieBepaling.Bepaal(team.Categorie, p.Competitie, p.Klasse);
            if (KnvbSporen.IsSenioren(team.LeeftijdsCategorie, p.Competitie, p.Klasse)
                && PouleSpeelschema.NaarSchema(p.Speelschema) is null) return null;
            return KnvbSporen.Bepaal(team.LeeftijdsCategorie, categorie, p.Competitie, p.Klasse, p.Speelschema);
        }).Distinct().ToList();
        return sporen.Count == 1 ? sporen[0] : null;
    }

    public static List<KalenderGridKolom> Kolommen(string seizoen, List<KalenderGridTeam> teams, List<KalenderBronRij> bron)
    {
        var versies = bron.ToLookup(r => (r.Regio, Spoor: (string?)r.Spoor));
        var sleutels = versies.Select(g => g.Key).ToHashSet();
        foreach (var t in teams.Where(t => t.Regio is not null))
            sleutels.Add((t.Regio!, t.Spoor));

        // Ook zonder gepubliceerde dagrij of team blijft een regio-PDF bereikbaar.
        var sporen = sleutels.Select(k => k.Spoor).OfType<string>().Append("senioren-b-schema12").Distinct().ToList();
        foreach (var spoor in sporen)
        {
            sleutels.Add(("West", spoor));
            sleutels.Add(("Oost", spoor));
        }

        return sleutels.OrderBy(k => k.Spoor, StringComparer.Ordinal).ThenBy(k => k.Regio == "West" ? 0 : 1)
            .ThenBy(k => k.Regio, StringComparer.Ordinal)
            .Select(k => Kolom(seizoen, k.Regio, k.Spoor, versies[k])).ToList();
    }

    private static KalenderGridKolom Kolom(string seizoen, string regio, string? spoor, IEnumerable<KalenderBronRij> versie)
    {
        var kop = versie.FirstOrDefault();
        return new KalenderGridKolom
        {
            Regio = regio, Spoor = spoor, Status = kop?.Status ?? "ontbreekt", Startdatum = kop?.Startdatum,
            PdfUrl = KnvbKalenderBronnen.PdfUrl(seizoen, regio),
            Dagen = versie.Where(r => r.Datum.HasValue && r.Dagtype is not null).OrderBy(r => r.Datum)
                .Select(r => new KalenderGridDag { Datum = r.Datum!.Value, Dagtype = r.Dagtype!, Fase = r.Fase }).ToList()
        };
    }
}
