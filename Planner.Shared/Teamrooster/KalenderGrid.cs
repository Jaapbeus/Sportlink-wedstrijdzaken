using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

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
        IEnumerable<KalenderTeamPoule>? actuelePoules)
    {
        var perTeam = actuelePoules?.ToLookup(p => p.TeamId);
        return teams.Select(team =>
        {
            TeamFaseKenmerkbeleid.BepaalActueel(team, clubRegio);
            return new KalenderGridTeam
            {
                TeamId = team.TeamId, Teamnaam = team.Teamnaam, Regio = team.EffectieveRegio,
                Spoor = BepaalSpoor(team, perTeam?[team.TeamId])
            };
        }).ToList();
    }

    private static string? BepaalSpoor(TeamKenmerkDto team, IEnumerable<KalenderTeamPoule>? poules)
    {
        if (team.ActieveIndeling is { } fase)
        {
            // Klasse, competitie en categorie horen bij deze indeling. De seizoenloze schemacache
            // mag alleen tijdens het lopende seizoen bewijs voor exact dezelfde poule leveren.
            var schemas = poules?.Where(p => fase.PouleCode.HasValue && p.Poulecode == fase.PouleCode
                    && PouleSpeelschema.IsReguliereCompetitie(p.Competitiesoort))
                .Select(p => p.Speelschema).Distinct().ToList();
            return SpoorVan(poules is null ? null : team.LeeftijdsCategorie, team.EffectieveCategorie,
                fase.Competitie, fase.Klasse, schemas is { Count: 1 } ? schemas[0] : null);
        }
        if (team.Historie.Count != 0 || poules is null) return null;

        // Zonder fasehistorie blijven de bestaande kalenderregels voor de actuele poulekopie gelden.
        var categorie = team.EffectieveCategorie ?? (team.CategorieKeuze is null ? "B" : null);
        var regulier = poules.Where(p => PouleSpeelschema.IsReguliereCompetitie(p.Competitiesoort)).ToList();
        if (regulier.Count == 0) return SpoorVan(team.LeeftijdsCategorie, categorie, null, null, null);

        // Alleen senioren hebben één eenduidige poule met schema 12 of 14 nodig. Bij jeugd
        // kunnen opeenvolgende poules hetzelfde spoor bevestigen, ook zonder bekend speelschema.
        var eenPoule = regulier.Where(p => p.Poulecode.HasValue).Select(p => p.Poulecode).Distinct().Count() == 1;
        var sporen = regulier.Select(p => SpoorVan(team.LeeftijdsCategorie, categorie, p.Competitie, p.Klasse,
            eenPoule && p.Poulecode.HasValue ? p.Speelschema : null)).Distinct().ToList();
        return sporen.Count == 1 ? sporen[0] : null;
    }

    private static string? SpoorVan(string? leeftijd, string? categorie, string? competitie, string? klasse, int? schema)
    {
        if (KnvbSporen.IsSenioren(leeftijd, competitie, klasse) && PouleSpeelschema.NaarSchema(schema) is null) return null;
        var (indeling, bron) = KnvbCategorieBepaling.Bepaal(categorie, competitie, klasse);
        var spoor = KnvbSporen.Bepaal(leeftijd, indeling, competitie, klasse, schema);
        // Een ontbrekende categorie kan wel een eenduidig spoor geven, zoals bij de pupillen.
        return bron == CategorieBron.Standaard && spoor != KnvbSporen.Bepaal(leeftijd, TeamCategorie.A, competitie, klasse, schema)
            ? null : spoor;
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
