using System.Text.RegularExpressions;
using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

/// <summary>De KNVB-tabel veldvoetbal en landelijke speeldagenkalenders voor 2026/2027. Onbekende vormen blijven open.</summary>
internal static partial class TeamFaseRegels
{
    [GeneratedRegex(@"^(?:RESERVE\s+)?(?:(?<n>\d{1,2})(?:E|DE|STE)?\s+(?<type>KLASSE|DIVISIE)|(?<type>DIVISIE|KLASSE)\s+(?<n>\d{1,2})|(?<type>HOOFDKLASSE|TOPKLASSE))(?=\s|\(|$)", RegexOptions.CultureInvariant)]
    private static partial Regex KlassePatroon();

    [GeneratedRegex(@"^(?:KNVB\s+)?(?:DISTRICT\s*[:\-]?\s*)?(?<regio>WEST|ZUID)(?:[\s\-]*(?:II?|[12]))?$", RegexOptions.CultureInvariant)]
    private static partial Regex DistrictMetDeel();

    private static (string Soort, int Nummer) Niveau(string? klasse)
    {
        var match = KlassePatroon().Match(TeamFaseBepaling.Normaliseer(klasse));
        int.TryParse(match.Groups["n"].Value, out var nummer);
        var soort = match.Groups["type"].Value;
        return nummer == 0 && soort is "DIVISIE" or "KLASSE" ? (string.Empty, 0) : (soort, nummer);
    }

    private static bool BekendSeizoen(TeamFaseBron bron) => bron.Seizoen is "2026/2027" or "2026/27";

    internal static string? Categorie(TeamFaseBron bron, int? fase)
    {
        if (!BekendSeizoen(bron) || TeamFaseBepaling.Normaliseer(bron.Spelsoort) is not ("VE" or "VELD" or "VELDVOETBAL")) return null;
        var (soort, nummer) = Niveau(bron.Klasse);
        if (soort.Length == 0) return null;
        var competitie = TeamFaseBepaling.Normaliseer(bron.Competitie);
        var info = LeeftijdInfo.Parse(bron.Leeftijd, bron.Klasse, bron.Competitie);
        if (competitie.Contains("7X7") || competitie.Contains("35+") || competitie.Contains("30+") || competitie.Contains("VOETBAL+"))
            return null; // Andere wedstrijdvorm; een passend wedstrijddetail kan wel uitsluitsel geven.
        if (info.IsO23) return soort switch { "DIVISIE" => "A", "KLASSE" => "B", _ => null };
        if (info.IsPupil) return "B";
        return info.Groep switch
        {
            LeeftijdGroep.Jongens when info.Leeftijd is >= 13 and <= 19 =>
                soort switch { "DIVISIE" or "HOOFDKLASSE" => "A", "KLASSE" => "B", _ => null },
            LeeftijdGroep.Meiden when info.Leeftijd is 13 or 15 or 17 or 20 => Meiden(soort, nummer, info.Leeftijd, fase),
            LeeftijdGroep.Vrouwen when competitie.Contains("VROUWEN") =>
                soort switch { "HOOFDKLASSE" or "TOPKLASSE" => "A", "KLASSE" => nummer <= 2 ? "A" : "B", _ => null },
            LeeftijdGroep.Mannen when competitie.Contains("MANNEN") => Mannen(soort, nummer, competitie),
            _ => null
        };
    }

    private static string? Meiden(string soort, int nummer, int? leeftijd, int? fase) => soort switch
    {
        "HOOFDKLASSE" => "A",
        "KLASSE" => "B",
        "DIVISIE" when nummer == 1 && leeftijd is 17 or 20 && fase >= 2 => "A",
        _ => null
    };

    private static string? Mannen(string soort, int nummer, string competitie)
    {
        if (competitie.Contains("RESERVE"))
            return soort switch { "HOOFDKLASSE" => "A", "KLASSE" => nummer <= 2 ? "A" : "B", _ => null };
        if (competitie.Contains("STANDAARD"))
            return soort switch { "DIVISIE" when nummer is >= 2 and <= 4 => "A", "KLASSE" when nummer is >= 1 and <= 5 => "A", _ => null };
        return null;
    }

    internal static (string?, string) Kalender(TeamFaseBron bron, string? district)
    {
        var naam = TeamFaseBepaling.Normaliseer(district);
        var deel = DistrictMetDeel().Match(naam);
        if (deel.Success) return (deel.Groups["regio"].Value == "WEST" ? "West" : "Zuid", "sportlink");
        if (naam is "NOORD" or "DISTRICT NOORD" or "KNVB DISTRICT NOORD") return ("Noord", "sportlink");
        if (naam is "OOST" or "DISTRICT OOST" or "KNVB DISTRICT OOST") return ("Oost", "sportlink");
        if (!BekendSeizoen(bron)) return (null, "onbekend");
        var competitie = TeamFaseBepaling.Normaliseer(bron.Competitie);
        var explicietLandelijk = naam is "LANDELIJK" or "KNVB LANDELIJK" or "KNVB DISTRICT LANDELIJK";
        var o23Landelijk = competitie.StartsWith("O23 LANDELIJK ONDER 23", StringComparison.Ordinal);
        if (!explicietLandelijk && !(naam.Length == 0 && o23Landelijk)) return (null, "onbekend");
        var leeftijd = LeeftijdInfo.Parse(bron.Leeftijd, bron.Klasse, bron.Competitie);
        var (soort, nummer) = Niveau(bron.Klasse);
        if (leeftijd.IsO23 && soort == "DIVISIE" && nummer is 1 or 2) return ("Landelijk", "knvb");
        if (leeftijd.Groep == LeeftijdGroep.Mannen && soort == "DIVISIE" && nummer is >= 2 and <= 4) return ("Landelijk", "knvb");
        if (leeftijd.Groep == LeeftijdGroep.Vrouwen && (soort is "TOPKLASSE" or "HOOFDKLASSE" || (soort == "KLASSE" && nummer == 1))) return ("Landelijk", "knvb");
        if (soort == "DIVISIE" && leeftijd.Groep == LeeftijdGroep.Jongens)
        {
            var max = leeftijd.Leeftijd switch { 13 => 2, >= 14 and <= 17 => 3, 19 or 21 => 4, _ => 0 };
            if (nummer > 0 && nummer <= max) return ("LandelijkJeugd", "knvb");
        }
        return (null, "onbekend");
    }
}
