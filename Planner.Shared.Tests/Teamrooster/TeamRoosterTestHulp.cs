using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Shared.Tests.Teamrooster;

/// <summary>Vaste testgegevens voor de teamroosterkern (#2032). Alleen vaste datums, nooit "vandaag".</summary>
internal static class TeamRoosterTestHulp
{
    public static readonly DateOnly Vandaag = new(2026, 11, 30); // maandag
    public static readonly DateTimeOffset Nu = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);
    public static readonly SeizoenPeriode Seizoen = new("2026/2027", new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30));

    public static DekkingJob Job(DateOnly van, DateOnly tot, bool geslaagd = true, int urenGeleden = 2) =>
        new(van, tot, geslaagd, Nu.AddHours(-urenGeleden));

    public static DekkingJob AllesGedekt() => Job(new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30));

    public static RoosterWedstrijd Wedstrijd(
        DateOnly datum, long? code = 1, ThuisUit thuisUit = ThuisUit.Thuis, WedstrijdSoort soort = WedstrijdSoort.Competitie,
        WedstrijdStatus status = WedstrijdStatus.Gepland, string? competitie = "Competitie 1e fase", string tegenstander = "ALLSTARS JO11-2") =>
        new(code, datum, new TimeOnly(10, 0), thuisUit, tegenstander, soort, status, competitie, null, null,
            null, null, null, false);

    public static TeamRoosterInvoer Invoer(
        IReadOnlyList<RoosterWedstrijd> wedstrijden, IReadOnlyList<DekkingJob>? jobs = null,
        long? gekozen = null, IKnvbRegelset? regelset = null, SpoorKalender? kalender = null,
        IReadOnlyList<ProgrammaPeriode>? perioden = null, bool doordeweeks = false,
        IReadOnlyDictionary<DateOnly, VeldUitkomst>? veld = null, DayOfWeek speeldag = DayOfWeek.Saturday,
        DateOnly? vandaag = null, SeizoenPeriode? seizoen = null) => new()
    {
        Team = "ALLSTARS JO11-1",
        Wedstrijden = wedstrijden,
        Seizoen = seizoen ?? Seizoen,
        Speeldag = speeldag,
        Vandaag = vandaag ?? Vandaag,
        NuUtc = Nu,
        Jobs = jobs ?? [AllesGedekt()],
        GekozenWedstrijdcode = gekozen,
        Regelset = regelset,
        Kalender = kalender,
        Perioden = perioden ?? [],
        DoordeweeksToegestaan = doordeweeks,
        VeldUitkomsten = veld ?? new Dictionary<DateOnly, VeldUitkomst>(),
    };

    public static SpoorKalender Gecontroleerd() =>
        new("2026/2027", "regio", "junioren-b", KalenderStatus.Gecontroleerd, null, null, []);

    public static VeldUitkomst Slot(int uur = 10) =>
        new(VeldOordeel.Slot, new VeldSlot("Veld 1", new TimeOnly(uur, 0), uur != 10), false, null);
}

/// <summary>Regelset met vaste uitkomsten, zodat de kern los van de echte KNVB-regels getest wordt.</summary>
internal sealed class FakeRegelset : IKnvbRegelset
{
    public Knvb.WieBeslist Wie { get; init; } = Knvb.WieBeslist.ClubsOnderling;
    public DatumOordeel Oordeel { get; init; } = DatumOordeel.Past;
    public HashSet<DateOnly> Inhaaldagen { get; init; } = [];
    public int Beoordeeld { get; private set; }

    public string Seizoen => "2026/2027";
    public string Bronversie => "test";
    public Knvb.WieBeslist WieBeslist(KnvbWedstrijdContext context) => Wie;

    public KnvbUitkomst Beoordeel(KnvbWedstrijdContext context, DateOnly kandidaat, SpoorKalender? kalender,
        IReadOnlyList<ProgrammaPeriode> perioden, DateOnly vandaag)
    {
        Beoordeeld++;
        return new KnvbUitkomst(Oordeel, Wie, AkkoordNodig.Tegenstander, null, "Test.", Inhaaldagen.Contains(kandidaat));
    }

    public SnipperdagUitkomst Snipperdag(KnvbWedstrijdContext context, bool gebruikt) =>
        new(false, gebruikt, null, null, "Test");

    public string? AanvangstijdAanwijzing(KnvbWedstrijdContext context, DateOnly vandaag) => null;
}
