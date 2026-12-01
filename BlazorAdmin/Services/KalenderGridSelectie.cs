using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Services;

public static class KalenderGridSelectie
{
    public const string SeniorenB12 = "senioren-b-schema12";

    public static List<string> VergelijkbareSporen(KalenderGridDto grid) => grid.Kolommen
        .Where(k => k.Regio is "West" or "Oost")
        .Select(k => k.Spoor).OfType<string>().Distinct().OrderBy(SpoorTekst).ToList();

    // De lege selectiewaarde staat voor alle gebruikte teamschema’s en blijft ook bij een nieuw seizoen geldig.
    public static string? SpoorVoorSeizoen(string? gekozen, IReadOnlyList<string> beschikbaar) =>
        string.IsNullOrEmpty(gekozen) || beschikbaar.Contains(gekozen) ? gekozen : beschikbaar.FirstOrDefault();

    public static List<KalenderGridKolom> Kolommen(KalenderGridDto grid, int? teamId, string? spoor)
    {
        IEnumerable<KalenderGridKolom> gekozen;
        if (teamId.HasValue)
        {
            var team = grid.Teams.FirstOrDefault(t => t.TeamId == teamId);
            gekozen = grid.Kolommen.Where(k => team is not null && k.Regio == team.Regio && k.Spoor == team.Spoor);
        }
        else if (!string.IsNullOrEmpty(spoor))
        {
            gekozen = grid.Kolommen.Where(k => k.Spoor == spoor && k.Regio is "West" or "Oost");
        }
        else
        {
            var gebruikt = grid.Teams.Select(t => (t.Regio, t.Spoor)).ToHashSet();
            gekozen = grid.Kolommen.Where(k => gebruikt.Contains((k.Regio, k.Spoor)));
        }

        return gekozen.OrderBy(k => SpoorTekst(k.Spoor)).ThenBy(k => k.Regio switch
            { "West" => 0, "Oost" => 1, _ => 2 }).ThenBy(k => k.Regio).ToList();
    }

    public static string SpoorTekst(string? spoor) => spoor switch
    {
        SeniorenB12 => "Senioren B · schema 12",
        "senioren-b-schema14" => "Senioren B · schema 14",
        "senioren-a-schema12" => "Senioren A · schema 12",
        "senioren-a-schema14" => "Senioren A · schema 14",
        "senioren-b" => "Senioren B · schema onbekend",
        "senioren-a" => "Senioren A · schema onbekend",
        "junioren-a-divisie" => "Junioren A · divisie",
        "junioren-a" => "Junioren A",
        "junioren-b" => "Junioren B",
        "meiden-a" => "Meiden A",
        "meiden" => "Meiden",
        "o23-a" => "O23 A",
        "o23-b" => "O23 B",
        "pupillen" => "Pupillen",
        null or "" => "Schema onbekend",
        _ => spoor
    };
}
