using System.Text.RegularExpressions;
using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;

namespace FunctionApp.Tests.Planner;

/// <summary>
/// Bewaakt de kalender per spoor 2026/2027 regio West (#2032): beide tiers zaaien precies dezelfde cellen, en de
/// negentien eenduidige cellen uit de Codex-broncontrole (ronde 4 op PR #2042) staan erin. Tekstueel, zonder
/// database, zodat een afwijking vóór de merge faalt. Daarnaast drie gedragsproeven met de echte geseede rijen en
/// een gecontroleerde status: een KNVB-vrije feestdag mag geen positief oordeel geven.
/// </summary>
public class KnvbKalenderSeedConformiteitTests
{
    private const string Seizoen = "2026/2027";

    private static readonly Regex PostgresRij = new(
        @"\('2026/2027', 'West', '(?<spoor>[a-z0-9-]+)', '(?<datum>\d{4}-\d{2}-\d{2})', '(?<type>[A-Za-z]+)', (?<fase>NULL|\d)\)",
        RegexOptions.Compiled);

    private static readonly Regex SqlServerRij = new(
        @"\('2026/2027','West','(?<spoor>[a-z0-9-]+)','(?<datum>\d{4}-\d{2}-\d{2})','(?<type>[A-Za-z]+)',(?<fase>NULL|\d)\)",
        RegexOptions.Compiled);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "sportlink-wedstrijdzaken.sln")))
            dir = dir.Parent;
        dir.Should().NotBeNull("de testrunner moet ergens onder de repository-root draaien");
        return dir!.FullName;
    }

    private static string Lees(string relatiefPad)
    {
        var pad = Path.Combine(RepoRoot(), relatiefPad);
        File.Exists(pad).Should().BeTrue($"{relatiefPad} moet bestaan");
        return File.ReadAllText(pad);
    }

    private static List<string> Rijen(Regex patroon, string tekst)
        => patroon.Matches(tekst)
            .Select(m => $"{m.Groups["spoor"].Value}|{m.Groups["datum"].Value}|{m.Groups["type"].Value}|{m.Groups["fase"].Value}")
            .ToList();

    private static List<string> PostgresRijen()
        => Rijen(PostgresRij, Lees("Database.Postgres/migrations/058_knvbkalenderspoor_seed.sql"))
            .Concat(Rijen(PostgresRij, Lees("Database.Postgres/migrations/059_knvbkalenderspoor_aanvulling.sql")))
            .Concat(Rijen(PostgresRij, Lees("Database.Postgres/migrations/062_knvbkalender_nacompetitie.sql")))
            .ToList();

    private static List<string> SqlServerRijen() => Rijen(SqlServerRij, Lees("Database/Script.PostDeployment1.sql"));

    [Fact]
    public void OostSeniorenBSchema12_BeideTiersZaaienDezelfde43Datums()
    {
        const string spoor = "senioren-b-schema12";
        var patroon = new Regex(@"\('2026/2027', 'Oost', 'senioren-b-schema12', '(?<datum>[\d-]+)', '(?<type>[A-Za-z]+)'(?:, NULL)?\)");
        Dictionary<string, string> Oost(string pad) => patroon.Matches(Lees(pad))
            .ToDictionary(m => m.Groups["datum"].Value, m => m.Groups["type"].Value);

        var postgres = Oost("Database.Postgres/migrations/063_teamkalenderregio.sql");
        postgres.Should().HaveCount(43);
        Oost("Database/Script.PostDeployment1.sql").Should().BeEquivalentTo(postgres);
        postgres["2026-12-19"].Should().Be("InhaalOfBeker");
        postgres["2027-01-09"].Should().Be("Vrij");
        postgres["2027-04-24"].Should().Be("Competitie");
        postgres["2027-05-17"].Should().Be("InhaalOfBeker");
        PostgresRijen().Should().Contain($"{spoor}|2026-12-19|Vrij|NULL");
    }

    [Fact]
    public void BeideTiers_ZaaienDezelfde481CellenZonderDubbeleSleutel()
    {
        var postgres = PostgresRijen();
        var sqlServer = SqlServerRijen();

        postgres.Should().HaveCount(481, "450 cellen uit 058, 19 uit 059 en 12 nacompetitiedagen uit 062");
        sqlServer.Should().BeEquivalentTo(postgres, "beide gebouwde tiers zijn gelijkwaardig");
        postgres.Select(r => string.Join('|', r.Split('|').Take(2))).Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("junioren-a-divisie", "2026-10-10", "Competitie", "NULL")]
    [InlineData("senioren-b-schema14", "2027-05-01", "InhaalOfBeker", "NULL")]
    [InlineData("senioren-b-schema12", "2027-05-01", "InhaalOfBeker", "NULL")]
    [InlineData("o23-a", "2027-05-01", "InhaalOfBeker", "NULL")]
    [InlineData("o23-b", "2027-05-01", "InhaalOfBeker", "NULL")]
    [InlineData("meiden", "2027-05-01", "Inhaal", "3")]
    [InlineData("junioren-a-divisie", "2027-05-01", "InhaalOfBeker", "NULL")]
    [InlineData("junioren-a", "2027-05-01", "InhaalOfBeker", "3")]
    [InlineData("junioren-b", "2027-05-01", "InhaalOfBeker", "3")]
    [InlineData("pupillen", "2027-05-01", "Vrij", "NULL")]
    [InlineData("senioren-b-schema14", "2027-05-06", "Vrij", "NULL")]
    [InlineData("senioren-b-schema12", "2027-05-06", "Vrij", "NULL")]
    [InlineData("o23-a", "2027-05-06", "Vrij", "NULL")]
    [InlineData("o23-b", "2027-05-06", "Vrij", "NULL")]
    [InlineData("meiden", "2027-05-06", "Vrij", "NULL")]
    [InlineData("junioren-a-divisie", "2027-05-06", "Vrij", "NULL")]
    [InlineData("junioren-a", "2027-05-06", "Vrij", "NULL")]
    [InlineData("junioren-b", "2027-05-06", "Vrij", "NULL")]
    [InlineData("pupillen", "2027-05-06", "Vrij", "NULL")]
    public void AanvullingUitBroncontrole_StaatOpBeideTiers(string spoor, string datum, string type, string fase)
    {
        var verwacht = $"{spoor}|{datum}|{type}|{fase}";
        PostgresRijen().Should().Contain(verwacht);
        SqlServerRijen().Should().Contain(verwacht);
    }

    [Fact]
    public void HemelvaartsdagIsKnvbVrij_GeenPositiefOordeelMetGecontroleerdeKalender()
    {
        var uitkomst = Beoordeel("pupillen", TeamCategorie.B, "Onder 11", null, null, fase: 4,
            origineel: "2027-05-08", kandidaat: "2027-05-06", vandaag: "2026-12-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Onbekend);
        uitkomst.Akkoord.Should().HaveFlag(AkkoordNodig.Knvb);
    }

    [Fact]
    public void EenMei_IsInhaaldagVoorJuniorenB()
    {
        var uitkomst = Beoordeel("junioren-b", TeamCategorie.B, "Onder 15", null, null, fase: 3,
            origineel: "2027-05-08", kandidaat: "2027-05-01", vandaag: "2026-12-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Past);
        uitkomst.IsInhaaldag.Should().BeTrue();
    }

    [Fact]
    public void TienOktober_IsSpeeldagVoorJuniorenADivisie()
    {
        var uitkomst = Beoordeel("junioren-a-divisie", TeamCategorie.A, "Onder 17", "Onder 17 2e divisie", "2e divisie",
            fase: null, origineel: "2026-10-03", kandidaat: "2026-10-10", vandaag: "2026-09-01");

        uitkomst.Oordeel.Should().NotBe(DatumOordeel.Onbekend,
            "met de cel uit 059 staat 10 oktober in de kalender; zonder die cel was het oordeel onbekend");
    }

    [Theory]
    [InlineData("senioren-a-schema14", "2027-06-01")]
    [InlineData("senioren-a-schema14", "2027-06-02")]
    [InlineData("senioren-a-schema14", "2027-06-03")]
    [InlineData("senioren-a-schema14", "2027-06-08")]
    [InlineData("senioren-a-schema14", "2027-06-09")]
    [InlineData("senioren-a-schema14", "2027-06-10")]
    [InlineData("senioren-a-schema12", "2027-06-01")]
    [InlineData("senioren-a-schema12", "2027-06-02")]
    [InlineData("senioren-a-schema12", "2027-06-03")]
    [InlineData("senioren-a-schema12", "2027-06-08")]
    [InlineData("senioren-a-schema12", "2027-06-09")]
    [InlineData("senioren-a-schema12", "2027-06-10")]
    public void NacompetitieblokSeniorenA_GeeftNooitEenPositiefOordeel(string spoor, string kandidaat)
    {
        // #2045 (Codex ronde 1 op PR #2048): de meerdaagse NC-blokken staan per dag in 062.
        var uitkomst = Beoordeel(spoor, TeamCategorie.A, "Senioren", "Reserve", "Reserve 1e klasse", fase: null,
            origineel: "2027-06-12", kandidaat: kandidaat, vandaag: "2026-12-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Onbekend);
        uitkomst.Reden.Should().Be("KNVB-vrij weekend; alleen in overleg.");
    }

    [Fact]
    public void GewoneDoordeweekseDagNaHetNacompetitieblok_ValtNietOnderDeNacompetitieregel()
    {
        var uitkomst = Beoordeel("senioren-a-schema14", TeamCategorie.A, "Senioren", "Reserve", "Reserve 1e klasse", fase: null,
            origineel: "2027-06-12", kandidaat: "2027-06-16", vandaag: "2026-12-01");

        uitkomst.Reden.Should().NotBe("KNVB-vrij weekend; alleen in overleg.");
    }

    private static KnvbUitkomst Beoordeel(
        string spoor, TeamCategorie categorie, string leeftijd, string? competitie, string? klasse, int? fase,
        string origineel, string kandidaat, string vandaag)
    {
        var dagen = PostgresRijen()
            .Select(r => r.Split('|'))
            .Where(d => d[0] == spoor)
            .Select(d => new SpoorDag(
                DateOnly.Parse(d[1], System.Globalization.CultureInfo.InvariantCulture),
                d[2] == "NC" ? KalenderDagtype.Nacompetitie : Enum.Parse<KalenderDagtype>(d[2]),
                d[3] == "NULL" ? null : int.Parse(d[3], System.Globalization.CultureInfo.InvariantCulture)))
            .OrderBy(d => d.Datum)
            .ToList();
        var seizoenVan = new DateOnly(2026, 7, 1);
        var seizoenEinde = new DateOnly(2027, 6, 30);
        var kalender = new SpoorKalender(Seizoen, "West", spoor, KalenderStatus.Gecontroleerd, dagen[0].Datum, "test", dagen);
        var perioden = SpoorPerioden.Bepaal(kalender, seizoenVan, seizoenEinde);
        var context = new KnvbWedstrijdContext(
            Situatie.Verplaatsen, WedstrijdSoort.Competitie, DateOnly.Parse(origineel, System.Globalization.CultureInfo.InvariantCulture),
            ThuisUit.Thuis, categorie, false, leeftijd, competitie, klasse, spoor, fase, Seizoen, seizoenEinde, DayOfWeek.Saturday);
        return new KnvbRegelset2026_2027().Beoordeel(
            context, DateOnly.Parse(kandidaat, System.Globalization.CultureInfo.InvariantCulture), kalender, perioden,
            DateOnly.Parse(vandaag, System.Globalization.CultureInfo.InvariantCulture));
    }
}
