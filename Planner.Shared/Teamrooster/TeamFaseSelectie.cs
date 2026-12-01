namespace Planner.Shared.Teamrooster;

public sealed record TeamFaseKandidaat(string DeelnameSleutel, int? Fase, string? Reeks, long? PouleCode,
    string? Competitie, string? Klasse, string? Poule, bool Definitief, DateOnly? EersteDuel, DateOnly? LaatsteDuel, bool ControleNodig = false);

/// <summary>Selecteert binnen één canoniek team en seizoen. Een dubbelzinnige indeling vraagt controle.</summary>
public static class TeamFaseSelectie
{
    public static T? Laatste<T>(IEnumerable<T> rijen, Func<T, TeamFaseKandidaat> projecteer) where T : class
    {
        var kandidaten = rijen.Select(r => (Rij: r, Indeling: projecteer(r))).Where(x => x.Indeling.Definitief || x.Indeling.ControleNodig).ToArray();
        if (kandidaten.Length == 0) return null;
        var fasen = kandidaten.Select(x => x.Indeling.Fase.HasValue ? "fase" : x.Indeling.Reeks ?? "jaar")
            .Select(s => s is "najaar" or "voorjaar" ? "reeks" : s).Distinct().Count();
        if (fasen > 1) return null; // Bijvoorbeeld gelijktijdige jaar- en fasecompetities zonder onderlinge volgorde.
        int Rang(TeamFaseKandidaat k) => k.Fase ?? (k.Reeks == "voorjaar" ? 2 : 1);
        var laatste = kandidaten.Max(x => Rang(x.Indeling));
        var actueel = kandidaten.Where(x => Rang(x.Indeling) == laatste).ToArray();
        return actueel.Length == 1 && actueel[0].Indeling.Definitief ? actueel[0].Rij : null;
    }

    public static T? VoorWedstrijd<T>(IEnumerable<T> rijen, Func<T, TeamFaseKandidaat> projecteer,
        long? pouleCode, string? competitie, string? klasse, string? poule, DateOnly datum) where T : class
    {
        var kandidaten = rijen.Select(r => (Rij: r, Indeling: projecteer(r))).Where(x => x.Indeling.Definitief);
        if (pouleCode is > 0)
        {
            // De programmanaam kan afwijken van de schrijfwijze in de teamlijst.
            // Alleen meerdere historische indelingen op dezelfde code vereisen aanvullend bewijs.
            var metCode = kandidaten.Where(x => x.Indeling.PouleCode == pouleCode).ToArray();
            if (metCode.Length == 1) return metCode[0].Rij;
            kandidaten = metCode;
        }
        else if (string.IsNullOrWhiteSpace(competitie))
            return null;
        else
        {
            var fase = FaseHerkenning.Herken(competitie, klasse, poule);
            kandidaten = kandidaten.Where(x => TekstGelijk(x.Indeling.Competitie, competitie)
                && x.Indeling.Fase == fase.Fase && x.Indeling.Reeks == fase.Reeks);
        }
        if (!string.IsNullOrWhiteSpace(klasse)) kandidaten = kandidaten.Where(x => TekstGelijk(x.Indeling.Klasse, klasse));
        if (!string.IsNullOrWhiteSpace(poule)) kandidaten = kandidaten.Where(x => PouleGelijk(x.Indeling.Poule, poule));
        var treffers = kandidaten.ToArray();
        if (treffers.Length == 1) return treffers[0].Rij;
        return Enige(treffers.Where(x => x.Indeling.EersteDuel <= datum && datum <= x.Indeling.LaatsteDuel).Select(x => x.Rij));
    }

    private static bool TekstGelijk(string? a, string? b) => TeamFaseBepaling.Normaliseer(a) == TeamFaseBepaling.Normaliseer(b);

    private static bool PouleGelijk(string? a, string? b) => TekstGelijk(a, b)
        || (int.TryParse(a, out var links) && int.TryParse(b, out var rechts) && links == rechts);

    private static T? Enige<T>(IEnumerable<T> opties) where T : class
    {
        using var iter = opties.GetEnumerator();
        if (!iter.MoveNext()) return null;
        var eerste = iter.Current;
        return iter.MoveNext() ? null : eerste;
    }
}
