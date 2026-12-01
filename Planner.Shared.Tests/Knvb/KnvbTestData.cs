using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Shared.Tests.KnvbRegels;

/// <summary>Vaste testgegevens voor de KNVB-regels: vaste datums, nooit de klok.</summary>
internal static class KnvbTestData
{
    public static DateOnly D(string datum) => DateOnly.Parse(datum, System.Globalization.CultureInfo.InvariantCulture);

    public static readonly IKnvbRegelset Regels = new KnvbRegelset2026_2027();

    /// <summary>Zaterdagen 2026/2027: najaar t/m 12 december, winterstop (vrij), voorjaar t/m 29 mei 2027.</summary>
    public static SpoorKalender Kalender(string spoor = "senioren-b", KalenderStatus status = KalenderStatus.Gecontroleerd)
    {
        var dagen = new List<SpoorDag>();
        for (var d = D("2026-09-19"); d <= D("2027-05-29"); d = d.AddDays(7))
        {
            var vrij = d >= D("2026-12-19") && d <= D("2027-01-09");
            dagen.Add(new SpoorDag(d, vrij ? KalenderDagtype.Vrij : KalenderDagtype.Competitie, null));
        }
        return new SpoorKalender("2026/2027", "regio", spoor, status, D("2026-09-19"), "test", dagen);
    }

    public static KnvbWedstrijdContext Ctx(
        TeamCategorie categorie = TeamCategorie.B, string leeftijd = "Senioren", string? klasse = "3e klasse",
        string? competitie = "Standaard", string? spoor = "senioren-b", string origineel = "2026-11-21",
        Situatie situatie = Situatie.Verplaatsen, WedstrijdSoort soort = WedstrijdSoort.Competitie,
        ThuisUit thuisUit = ThuisUit.Thuis, int? fase = null, DayOfWeek speeldag = DayOfWeek.Saturday)
        => new(situatie, soort, D(origineel), thuisUit, categorie, false, leeftijd, competitie, klasse, spoor, fase,
            "2026/2027", D("2027-06-20"), speeldag);

    public static KnvbUitkomst Beoordeel(
        KnvbWedstrijdContext ctx, string kandidaat, string vandaag, SpoorKalender? kalender = null,
        IReadOnlyList<ProgrammaPeriode>? perioden = null)
    {
        kalender ??= Kalender(ctx.Spoor ?? "senioren-b");
        return Regels.Beoordeel(ctx, D(kandidaat), kalender, perioden ?? [], D(vandaag));
    }

    /// <summary>Categorie A: jeugd hoofdklasse.</summary>
    public static KnvbWedstrijdContext JeugdA(string origineel = "2026-11-21", string klasse = "Hoofdklasse")
        => Ctx(TeamCategorie.A, "JO15", klasse, "JO15 " + klasse, "junioren-a", origineel);

    /// <summary>Categorie A: mannen standaardteam.</summary>
    public static KnvbWedstrijdContext MannenA(string origineel = "2026-11-21")
        => Ctx(TeamCategorie.A, "Senioren", "3e klasse", "Standaard", "senioren-a", origineel);
}
