namespace Planner.Shared.Teamrooster;

/// <summary>Past de seizoenskeuze toe op de gepubliceerde indeling of de indeling die bij een wedstrijd hoort.</summary>
public static class TeamFaseKenmerkbeleid
{
    public static TeamFaseKandidaat Kandidaat(TeamFaseIndelingDto f) =>
        new(f.DeelnameSleutel, f.Fase, f.Reeks, f.PouleCode, f.Competitie, f.Klasse, f.Poule,
            f.Definitief, f.EersteDuel, f.LaatsteDuel, !f.Definitief && f.CategorieBron == "conflict");

    public static void BepaalActueel(TeamKenmerkDto team, string? clubRegio)
    {
        var fase = TeamFaseSelectie.Laatste(team.Historie.Where(f => !f.Vervangen), Kandidaat);
        PasIndelingToe(team, fase, clubRegio);
    }

    public static void PasIndelingToe(TeamKenmerkDto team, TeamFaseIndelingDto? fase, string? clubRegio)
    {
        team.ActieveIndeling = fase;
        var categorieKeuze = team.CategorieKeuze ?? (team.Categorie is null ? "sportlink" : "handmatig");
        var regioKeuze = team.RegioKeuze ?? (team.KalenderRegio is null ? null : "handmatig");
        var regioBewezen = fase is { Definitief: true, KalenderRegio: not null, RegioBron: "sportlink" or "knvb" };
        (team.EffectieveCategorie, team.CategorieBron) = categorieKeuze == "handmatig"
            ? (team.Categorie, "handmatig") : (fase?.Categorie, fase?.CategorieBron ?? "onbekend");
        (team.EffectieveRegio, team.RegioBron) = regioKeuze switch
        {
            "handmatig" => (team.KalenderRegio, "handmatig"),
            "clubstandaard" => (clubRegio, "clubstandaard"),
            _ when regioBewezen => (fase!.KalenderRegio, fase.RegioBron),
            null when !string.IsNullOrWhiteSpace(clubRegio) => (clubRegio, "clubstandaard"),
            _ => (null, "onbekend"),
        };
        team.TeControleren = fase?.Categorie is null || !regioBewezen
            || team.EffectieveCategorie != fase.Categorie || team.EffectieveRegio != fase.KalenderRegio;
    }

    public static TeamFaseIndelingDto? VoorRooster(TeamKenmerkDto team, long? code, RoosterWedstrijd? referentie)
    {
        if (code is null)
            return TeamFaseSelectie.Laatste(team.Historie.Where(f => !f.Vervangen), Kandidaat);
        if (referentie is null || referentie.Wedstrijdcode != code || referentie.Soort != WedstrijdSoort.Competitie)
            return null;
        // Gebruik de versie die bekend was op de wedstrijddag. Bij een import achteraf geldt het eerste
        // beschikbare bewijs. Een vervangen poule of klasse blijft eigen wedstrijden bedienen.
        var indelingen = team.Historie.GroupBy(f => (f.DeelnameSleutel, f.PouleCode, f.Competitie, f.Klasse, f.Poule))
            .Select(g => VersieOpWedstrijddag(g, referentie.Datum)).OfType<TeamFaseIndelingDto>();
        return TeamFaseSelectie.VoorWedstrijd(indelingen, Kandidaat, referentie.PouleCode,
            referentie.Competitie, referentie.Klasse, referentie.Poule, referentie.Datum);
    }

    private static TeamFaseIndelingDto? VersieOpWedstrijddag(IEnumerable<TeamFaseIndelingDto> versies, DateOnly datum)
    {
        static DateOnly Kalenderdag(DateTimeOffset utc) =>
            DateOnly.FromDateTime(NederlandseBedrijfsKlok.NaarNederland(utc.ToUniversalTime()).DateTime);
        var eerste = versies.MinBy(f => f.Versie)!;
        if (datum < Kalenderdag(eerste.GeldigVanafUtc)) return eerste;
        return versies.Where(f => Kalenderdag(f.GeldigVanafUtc) <= datum
                && (f.GeldigTotUtc is null || datum <= Kalenderdag(f.GeldigTotUtc.Value)))
            .MaxBy(f => f.Versie);
    }
}
