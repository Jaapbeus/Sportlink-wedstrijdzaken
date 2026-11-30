namespace Planner.Shared.Knvb;

/// <summary>
/// Leidt het spoor (kalendergroep) van een wedstrijd af uit leeftijdscategorie en categorie A/B (#2032).
/// Spoorcodes met schema- of niveau-achtervoegsel (bijvoorbeeld <c>senioren-a-schema14</c>) zijn nog niet
/// af te leiden; daardoor blijft voor senioren de kalender "ontbreekt" tot dat bekend is. Nooit raden.
/// </summary>
public static class KnvbSporen
{
    public static string? Bepaal(string? leeftijdsCategorie, TeamCategorie categorie, string? competitie, string? klasse)
    {
        var info = LeeftijdInfo.Parse(leeftijdsCategorie, klasse, competitie);
        var letter = categorie == TeamCategorie.A ? "a" : "b";
        if (info.IsO23) return $"o23-{letter}";
        if (info.IsPupil) return "pupillen";
        return info.Groep switch
        {
            LeeftijdGroep.Jongens when info.Leeftijd is >= 13 and <= 19 => $"junioren-{letter}",
            LeeftijdGroep.Meiden when info.Leeftijd is >= 13 and <= 20 => "meiden",
            LeeftijdGroep.Mannen or LeeftijdGroep.Vrouwen => $"senioren-{letter}",
            _ => null
        };
    }
}
