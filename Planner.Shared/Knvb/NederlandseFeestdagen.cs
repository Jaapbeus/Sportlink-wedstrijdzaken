namespace Planner.Shared.Knvb;

/// <summary>
/// De Nederlandse nationale feestdagen die voor de KNVB-speeldagenkalender tellen. De KNVB-kalenders (PDF's in
/// <c>docs/knvb-speeldagenkalenders/</c>) markeren deze dagen als vrij of voorwaardelijk speelbaar, bijvoorbeeld
/// Tweede Paasdag "Vrij / Bek." en Hemelvaartsdag "Evt. bekerfinale". Een doordeweekse kandidaat zonder rij in de
/// kalender die op zo'n dag valt, mag daarom niet als gewone weekdag worden beoordeeld (zie
/// <see cref="KnvbRegelset2026_2027"/>). Zuivere functies, geen klok en geen configuratie.
/// </summary>
public static class NederlandseFeestdagen
{
    /// <summary>Eerste Paasdag volgens het anonieme Gregoriaanse algoritme (Meeus/Jones/Butcher).</summary>
    public static DateOnly Pasen(int jaar)
    {
        var a = jaar % 19;
        var b = jaar / 100;
        var c = jaar % 100;
        var d = b / 4;
        var e = b % 4;
        var f = (b + 8) / 25;
        var g = (b - f + 1) / 3;
        var h = (19 * a + b - d - g + 15) % 30;
        var i = c / 4;
        var k = c % 4;
        var l = (32 + 2 * e + 2 * i - h - k) % 7;
        var m = (a + 11 * h + 22 * l) / 451;
        var maand = (h + l - 7 * m + 114) / 31;
        var dag = (h + l - 7 * m + 114) % 31 + 1;
        return new DateOnly(jaar, maand, dag);
    }

    /// <summary>Koningsdag: 27 april, of 26 april wanneer 27 april een zondag is.</summary>
    public static DateOnly Koningsdag(int jaar)
    {
        var dag = new DateOnly(jaar, 4, 27);
        return dag.DayOfWeek == DayOfWeek.Sunday ? dag.AddDays(-1) : dag;
    }

    /// <summary>Alle feestdagen van een kalenderjaar, oplopend.</summary>
    public static IReadOnlyList<DateOnly> VanJaar(int jaar)
    {
        var pasen = Pasen(jaar);
        return
        [
            new DateOnly(jaar, 1, 1),   // Nieuwjaarsdag
            pasen.AddDays(-2),          // Goede Vrijdag
            pasen.AddDays(1),           // Tweede Paasdag
            Koningsdag(jaar),
            new DateOnly(jaar, 5, 5),   // Bevrijdingsdag
            pasen.AddDays(39),          // Hemelvaartsdag
            pasen.AddDays(50),          // Tweede Pinksterdag
            new DateOnly(jaar, 12, 25), // Eerste Kerstdag
            new DateOnly(jaar, 12, 26), // Tweede Kerstdag
        ];
    }

    public static bool IsFeestdag(DateOnly datum) => VanJaar(datum.Year).Contains(datum);

    /// <summary>Een feestdag op maandag t/m vrijdag; in het weekend beslist de weekendregel van de kalender.</summary>
    public static bool IsDoordeweekseFeestdag(DateOnly datum)
        => datum.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && IsFeestdag(datum);
}
