namespace Planner.Shared.Knvb;

/// <summary>
/// Leidt het spoor (kalendergroep) van een wedstrijd af uit leeftijdscategorie en categorie A/B (#2032).
/// Voor senioren kiest het speelschema van de poule het spoor (<c>senioren-a-schema12|14</c>); het schema komt uit
/// <see cref="PouleSpeelschema"/> (#2045). Is het onbekend (<c>null</c>, of een andere waarde dan 12 of 14), dan blijft
/// het spoor <c>senioren-a|b</c> zonder kalender en dus het oordeel "kalender ontbreekt". Nooit raden.
/// </summary>
public static class KnvbSporen
{
    public static string? Bepaal(
        string? leeftijdsCategorie, TeamCategorie categorie, string? competitie, string? klasse, int? speelschema = null)
    {
        var info = LeeftijdInfo.Parse(leeftijdsCategorie, klasse, competitie);
        var letter = categorie == TeamCategorie.A ? "a" : "b";
        if (info.IsO23) return $"o23-{letter}";
        if (info.IsPupil) return "pupillen";
        return info.Groep switch
        {
            LeeftijdGroep.Jongens when info.Leeftijd is >= 13 and <= 19 => Junioren(categorie, letter, competitie, klasse),
            LeeftijdGroep.Meiden when info.Leeftijd is >= 13 and <= 20 => categorie == TeamCategorie.A ? "meiden-a" : "meiden",
            LeeftijdGroep.Mannen or LeeftijdGroep.Vrouwen => Senioren(letter, speelschema),
            _ => null
        };
    }

    /// <summary>Alleen 12 en 14 hebben een schemaspoor; elke andere waarde laat het kale spoor staan.</summary>
    private static string Senioren(string letter, int? speelschema)
        => PouleSpeelschema.NaarSchema(speelschema) is { } schema ? $"senioren-{letter}-schema{schema}" : $"senioren-{letter}";

    /// <summary>Is dit een seniorenteam (mannen of vrouwen, niet O23)? Bepaalt voor welke poules de sync het speelschema ophaalt.</summary>
    public static bool IsSenioren(string? leeftijdsCategorie, string? competitie, string? klasse)
    {
        var info = LeeftijdInfo.Parse(leeftijdsCategorie, klasse, competitie);
        return !info.IsO23 && info.Groep is LeeftijdGroep.Mannen or LeeftijdGroep.Vrouwen;
    }

    /// <summary>Categorie A met "divisie" in de naam: jeugddivisie zonder fasen; anders het districtsspoor in fasen.</summary>
    private static string Junioren(TeamCategorie categorie, string letter, string? competitie, string? klasse)
        => categorie == TeamCategorie.A && $"{competitie} {klasse}".Contains("divisie", StringComparison.OrdinalIgnoreCase)
            ? "junioren-a-divisie"
            : $"junioren-{letter}";
}
