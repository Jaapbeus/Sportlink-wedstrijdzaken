namespace Planner.Shared.Knvb;

/// <summary>Doelgroep van een leeftijdscategorie zoals Sportlink die aanlevert.</summary>
internal enum LeeftijdGroep { Onbekend, Jongens, Meiden, Mannen, Vrouwen }

/// <summary>
/// Leeftijdsgroep, leeftijd en O23-kenmerk, afgeleid met <see cref="LeeftijdNormalisatie"/> (geen eigen
/// teamnaamregex). Wat daar niet uit volgt blijft <see cref="LeeftijdGroep.Onbekend"/>.
/// </summary>
internal readonly record struct LeeftijdInfo(LeeftijdGroep Groep, int? Leeftijd, bool IsO23)
{
    public bool IsPupil => Leeftijd is > 0 and <= 12 && Groep is LeeftijdGroep.Jongens or LeeftijdGroep.Meiden;

    public static LeeftijdInfo Parse(string? leeftijdsCategorie, string? klasse, string? competitie)
    {
        var sleutel = SleutelUitCompetitie(competitie) ?? LeeftijdNormalisatie.Normaliseer(leeftijdsCategorie);
        var tekst = $"{klasse} {competitie}";
        var o23Tekst = tekst.Contains("O23", StringComparison.OrdinalIgnoreCase);
        if (sleutel == "1-99") return new(LeeftijdGroep.Mannen, null, o23Tekst);
        if (sleutel == "VR") return new(LeeftijdGroep.Vrouwen, null, false);
        if (sleutel.Length > 2 && (sleutel.StartsWith("JO") || sleutel.StartsWith("MO"))
            && int.TryParse(sleutel.AsSpan(2), out var leeftijd))
        {
            var groep = sleutel[0] == 'J' ? LeeftijdGroep.Jongens : LeeftijdGroep.Meiden;
            return new(groep, leeftijd, sleutel == LeeftijdNormalisatie.O23Sleutel);
        }
        return new(LeeftijdGroep.Onbekend, null, false);
    }

    /// <summary>
    /// Leest de groep uit de competitienaam ("Onder 12 ...", "MO17 (2e fase)", "Mannen ...", "Vrouwen ..."); die
    /// is betrouwbaarder dan de leeftijdscategorie (een MO20-team staat daar als "Senioren Vrouwen"). Een leeg
    /// resultaat betekent: terugvallen op de leeftijdscategorie.
    /// </summary>
    private static string? SleutelUitCompetitie(string? competitie)
    {
        var woorden = (competitie ?? "").Split([' ', '(', ')'], StringSplitOptions.RemoveEmptyEntries);
        var meiden = woorden.Any(w => w.Equals("Meiden", StringComparison.OrdinalIgnoreCase));
        for (var i = 0; i < woorden.Length; i++)
        {
            var woord = woorden[i];
            if (woord.Equals("Onder", StringComparison.OrdinalIgnoreCase) && i + 1 < woorden.Length
                && int.TryParse(woorden[i + 1], out var leeftijd))
                return LeeftijdNormalisatie.Normaliseer($"Onder {leeftijd}" + (meiden ? " Meiden" : ""));
            if (woord.Length > 2 && (woord.StartsWith("MO", StringComparison.OrdinalIgnoreCase)
                    || woord.StartsWith("JO", StringComparison.OrdinalIgnoreCase))
                && int.TryParse(woord.AsSpan(2), out _))
                return LeeftijdNormalisatie.Normaliseer(woord.ToUpperInvariant());
        }
        if (woorden.Any(w => w.Equals("Mannen", StringComparison.OrdinalIgnoreCase))) return "1-99";
        if (woorden.Any(w => w.Equals("Vrouwen", StringComparison.OrdinalIgnoreCase))) return "VR";
        return null;
    }
}

/// <summary>Niveau-indeling voor de regels van categorie A.</summary>
public enum KnvbNiveau
{
    Onbekend,
    JeugdDivisie,
    JeugdHoofdklasse,
    MannenStandaard,
    /// <summary>Reserve hoofdklasse t/m reserve 2e klasse en O23-divisie: twee weken.</summary>
    Reserve,
    /// <summary>Vrouwen topklasse, hoofdklasse en 1e klasse: twee weken.</summary>
    VrouwenTopTot1E,
    /// <summary>Vrouwen 2e klasse: drie weken.</summary>
    Vrouwen2E
}

public static class KnvbNiveaus
{
    public static KnvbNiveau Bepaal(string? klasse, string? competitie, string? leeftijdsCategorie)
    {
        var tekst = $"{klasse} {competitie}".ToLowerInvariant();
        var info = LeeftijdInfo.Parse(leeftijdsCategorie, klasse, competitie);
        if (info.IsO23)
            return tekst.Contains("divisie") ? KnvbNiveau.Reserve : KnvbNiveau.Onbekend;
        return info.Groep switch
        {
            LeeftijdGroep.Jongens or LeeftijdGroep.Meiden when info.Leeftijd is >= 13 and <= 20 => Jeugd(tekst),
            LeeftijdGroep.Mannen => tekst.Contains("reserve") ? Reserve(tekst) : Mannen(tekst),
            LeeftijdGroep.Vrouwen => Vrouwen(tekst),
            _ => KnvbNiveau.Onbekend
        };
    }

    private static KnvbNiveau Jeugd(string tekst)
        => tekst.Contains("divisie") ? KnvbNiveau.JeugdDivisie
            : tekst.Contains("hoofdklasse") ? KnvbNiveau.JeugdHoofdklasse
            : KnvbNiveau.Onbekend;

    private static KnvbNiveau Reserve(string tekst)
        => tekst.Contains("hoofdklasse") || KlasseNummer(tekst) is 1 or 2 ? KnvbNiveau.Reserve : KnvbNiveau.Onbekend;

    private static KnvbNiveau Mannen(string tekst)
    {
        if (tekst.Contains("divisie") && KlasseNummer(tekst) != 1 && !tekst.Contains("eredivisie")) return KnvbNiveau.MannenStandaard;
        if (tekst.Contains("hoofdklasse")) return KnvbNiveau.MannenStandaard;
        return KlasseNummer(tekst) is >= 1 and <= 5 ? KnvbNiveau.MannenStandaard : KnvbNiveau.Onbekend;
    }

    private static KnvbNiveau Vrouwen(string tekst)
    {
        if (tekst.Contains("topklasse") || tekst.Contains("hoofdklasse")) return KnvbNiveau.VrouwenTopTot1E;
        return KlasseNummer(tekst) switch
        {
            1 => KnvbNiveau.VrouwenTopTot1E,
            2 => KnvbNiveau.Vrouwen2E,
            _ => KnvbNiveau.Onbekend
        };
    }

    /// <summary>Het cijfer in "2e klasse" of "2e divisie"; null als dat er niet staat.</summary>
    internal static int? KlasseNummer(string tekst)
    {
        foreach (var woord in new[] { "e klasse", "e divisie" })
        {
            var index = tekst.IndexOf(woord, StringComparison.Ordinal);
            if (index > 0 && char.IsDigit(tekst[index - 1])) return tekst[index - 1] - '0';
        }
        return null;
    }
}
