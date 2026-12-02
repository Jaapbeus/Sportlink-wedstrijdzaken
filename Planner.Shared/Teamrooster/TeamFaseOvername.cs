namespace Planner.Shared.Teamrooster;

/// <summary>De gekozen, reeds overeenkomende velden uit de voorvertoning. Null laat het veld buiten de overname.</summary>
public sealed record TeamFaseOvernameRij(int TeamId, string DeelnameSleutel, int Versie, string? Categorie, string? KalenderRegio);
public sealed record TeamFaseOvernameAanvraag(string Seizoen, List<TeamFaseOvernameRij> Teams);
public sealed record TeamFaseOvernameResultaat(int GewijzigdeTeams);

public static class TeamFaseOvername
{
    public static TeamFaseOvernameRij? Voorstel(TeamKenmerkDto team)
    {
        var fase = team.ActieveIndeling;
        if (fase?.Definitief != true || fase.Vervangen) return null;
        var cat = team.CategorieKeuze is null && fase.Categorie == team.Categorie && fase.CategorieBron is "knvb" or "sportlink"
            ? team.Categorie : null;
        var regio = team.RegioKeuze is null && fase.KalenderRegio == team.KalenderRegio && fase.RegioBron is "knvb" or "sportlink"
            ? team.KalenderRegio : null;
        return cat is null && regio is null ? null : new(team.TeamId, fase.DeelnameSleutel, fase.Versie, cat, regio);
    }

    public static bool IsGeldig(TeamFaseOvernameAanvraag? aanvraag) => aanvraag is { Seizoen.Length: 9, Teams.Count: > 0 and <= 500 }
        && aanvraag.Teams.All(r => r is { TeamId: > 0, Versie: > 0, DeelnameSleutel.Length: 64 }
            && (r.Categorie is not null || r.KalenderRegio is not null) && r.Categorie is null or "A" or "B"
            && (r.KalenderRegio is null || KnvbKalenderRegios.Alle.Contains(r.KalenderRegio)))
        && aanvraag.Teams.Select(r => r.TeamId).Distinct().Count() == aanvraag.Teams.Count;

    /// <summary>Een verouderde voorvertoning levert null op. Bij herhaling telt een al uitgevoerde keuze als voltooid.</summary>
    public static List<TeamFaseOvernameRij>? Controleer(TeamFaseOvernameAanvraag aanvraag, IEnumerable<TeamKenmerkDto> opgeslagen)
    {
        var teams = opgeslagen.ToDictionary(t => t.TeamId);
        var wijzigingen = new List<TeamFaseOvernameRij>();
        foreach (var rij in aanvraag.Teams)
        {
            if (!teams.TryGetValue(rij.TeamId, out var team) || team.ActieveIndeling is not { Definitief: true, Vervangen: false } fase
                || fase.DeelnameSleutel != rij.DeelnameSleutel || fase.Versie != rij.Versie) return null;
            if (!KomtOvereen(rij.Categorie, team.Categorie, fase.Categorie, team.CategorieKeuze, fase.CategorieBron)
                || !KomtOvereen(rij.KalenderRegio, team.KalenderRegio, fase.KalenderRegio, team.RegioKeuze, fase.RegioBron)) return null;
            var cat = team.CategorieKeuze == "sportlink" ? null : rij.Categorie;
            var regio = team.RegioKeuze == "sportlink" ? null : rij.KalenderRegio;
            if (cat is not null || regio is not null) wijzigingen.Add(rij with { Categorie = cat, KalenderRegio = regio });
        }
        return wijzigingen;
    }

    private static bool KomtOvereen(string? verwacht, string? bewaard, string? bronwaarde, string? keuze, string? bron)
        => verwacht is null || (keuze is null or "sportlink" && bron is "sportlink" or "knvb" && verwacht == bewaard && verwacht == bronwaarde);
}
