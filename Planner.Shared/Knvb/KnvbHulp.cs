using Planner.Shared.Teamrooster;

namespace Planner.Shared.Knvb;

/// <summary>Kleine, pure datumhulpjes voor de KNVB-regels. Geen klok, geen cultuurafhankelijke opmaak.</summary>
internal static class KnvbHulp
{
    private static readonly string[] Maanden =
        ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december"];

    /// <summary>"15 mei 2027" in gewone taal, onafhankelijk van de cultuurinstelling.</summary>
    public static string Tekst(DateOnly datum) => $"{datum.Day} {Maanden[datum.Month - 1]} {datum.Year}";

    /// <summary>De kalender draagt per weekend de zaterdagdatum; een zondag hoort bij de dag ervoor.</summary>
    public static DateOnly WeekendSleutel(DateOnly datum)
        => datum.DayOfWeek == DayOfWeek.Sunday ? datum.AddDays(-1) : datum;

    /// <summary>Eerste en tweede kalenderjaar uit "2026/2027", of null als het label niet te lezen is.</summary>
    public static (int Eerste, int Tweede)? SeizoenJaren(string? seizoen)
    {
        var delen = seizoen?.Split('/');
        if (delen is { Length: 2 }
            && int.TryParse(delen[0], out var eerste) && int.TryParse(delen[1], out var tweede)
            && tweede == eerste + 1)
            return (eerste, tweede);
        return null;
    }

    /// <summary>Laatste dinsdag strikt vóór de datum.</summary>
    public static DateOnly LaatsteDinsdagVoor(DateOnly datum)
    {
        var dag = datum.AddDays(-1);
        while (dag.DayOfWeek != DayOfWeek.Tuesday) dag = dag.AddDays(-1);
        return dag;
    }
}

/// <summary>
/// Bouwt de uitkomst van één kandidaatdatum. Bij een uitwedstrijd komt het akkoord van de thuisclub
/// (veld en tijd) bij elke uitkomst "past" erbij.
/// </summary>
internal sealed class KnvbBeoordeling(KnvbWedstrijdContext context, WieBeslist wie, bool isInhaaldag)
{
    public KnvbBeoordeling MetInhaaldag(bool inhaaldag) => new(context, wie, inhaaldag);

    public KnvbUitkomst Past(AkkoordNodig akkoord, DateOnly? uiterste, string reden)
    {
        if (context.ThuisUit == ThuisUit.Uit) akkoord |= AkkoordNodig.ThuisclubVeldEnTijd;
        return new KnvbUitkomst(DatumOordeel.Past, wie, akkoord, uiterste, reden, isInhaaldag);
    }

    public KnvbUitkomst PastNiet(AkkoordNodig akkoord, DateOnly? uiterste, string reden)
        => new(DatumOordeel.PastNiet, wie, akkoord, uiterste, reden, isInhaaldag);

    public KnvbUitkomst Onbekend(AkkoordNodig akkoord, DateOnly? uiterste, string reden)
        => new(DatumOordeel.Onbekend, wie, akkoord, uiterste, reden, isInhaaldag);
}
