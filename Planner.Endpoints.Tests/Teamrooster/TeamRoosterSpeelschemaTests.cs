using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>Het speelschema van de poule kiest het kalenderspoor van een seniorenteam (#2045); zonder schema "kalender ontbreekt".</summary>
public class TeamRoosterSpeelschemaTests
{
    /// <summary>Alleen de schemasporen hebben een kalender, zoals in de seed; het kale seniorenspoor niet.</summary>
    private static FakeTeamRoosterPoort Poort(int? speelschema, string leeftijd = "Senioren")
        => new()
        {
            Team = new RoosterTeam(7, "ALLSTARS 1", leeftijd, null),
            Wedstrijden = Programma().Select(w => w with { PouleCode = 20 }).ToList(),
            Speelschema = speelschema,
            Kalender = (_, _, spoor) => spoor.Contains("-schema") || !spoor.StartsWith("senioren") ? TeamRoosterTestData.Kalender(spoor) : null,
        };

    private static Task<TeamRoosterUitkomst> Haal(FakeTeamRoosterPoort poort)
        => TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(), Vandaag, Nu);

    [Theory]
    [InlineData(12, "senioren-b-schema12")]
    [InlineData(14, "senioren-b-schema14")]
    public async Task SeniorenMetBekendSchema_KrijgenHetSchemaspoorEnEenKalender(int speelschema, string verwachtSpoor)
    {
        var poort = Poort(speelschema);

        var uitkomst = await Haal(poort);

        uitkomst.Resultaat!.Spoor.Should().Be(verwachtSpoor);
        uitkomst.Resultaat.KalenderStatus.Should().Be(KalenderStatus.Gecontroleerd);
        poort.KalenderVragen.Should().ContainSingle().Which.Spoor.Should().Be(verwachtSpoor);
        uitkomst.Resultaat.Dagen.Should().Contain(d => d.Knvb != null);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(8)]
    [InlineData(13)]
    public async Task SeniorenZonderBekendSchema_BlijvenOpHetKaleSpoor_ZonderKalender(int? speelschema)
    {
        var poort = Poort(speelschema);

        var uitkomst = await Haal(poort);

        uitkomst.Resultaat!.Spoor.Should().Be("senioren-b");
        uitkomst.Resultaat.KalenderStatus.Should().Be(KalenderStatus.Ontbreekt, "kalender ontbreekt tot het schema bekend is; nooit raden");
        poort.KalenderVragen.Should().ContainSingle().Which.Spoor.Should().Be("senioren-b");
    }

    [Theory]
    [InlineData(null, 12, false, "West", false)]
    [InlineData("Oost", 12, false, "Oost", true)]
    [InlineData("Oost", 12, true, "Oost", false)]
    [InlineData("Oost", 14, false, "Oost", false)]
    public async Task VoorstellenVolgenDeTeamkalenderEnBezetting(string? teamRegio, int schema,
        bool bezet, string verwachteRegio, bool voorstelbaar)
    {
        var datum = D("2026-12-19");
        var poort = Poort(schema);
        poort.Team = poort.Team! with { HandmatigeCategorie = "B" };
        poort.TeamRegio = (_, _) => teamRegio;
        poort.Kalender = (_, regio, spoor) =>
        {
            if (spoor != "senioren-b-schema12") return null;
            var west = Kalender(spoor);
            if (regio == "West") return west;
            var dagen = west.Dagen.Select(d => d.Datum == datum ? d with { Dagtype = KalenderDagtype.InhaalOfBeker } : d).ToList();
            return west with { Regio = "Oost", Dagen = dagen };
        };
        if (bezet) poort.Wedstrijden.Add(Wedstrijd(datum, 2052));

        var uitkomst = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(poort, Vraag(), Vandaag, Nu, 3, 12, true);

        poort.KalenderVragen.Should().Equal((Seizoen.Naam, verwachteRegio, $"senioren-b-schema{schema}"));
        uitkomst.Resultaat!.Regio.Should().Be(verwachteRegio);
        uitkomst.Resultaat.KalenderStatus.Should().Be(schema == 12 ? KalenderStatus.Gecontroleerd : KalenderStatus.Ontbreekt);
        uitkomst.Resultaat.Dagen.Single(d => d.Datum == datum).Status.Should().Be(bezet ? DagStatus.Bezet : DagStatus.Vrij);
        uitkomst.Voorstellen.Any(d => d.Datum == datum).Should().Be(voorstelbaar);
    }

    [Fact]
    public async Task GekozenSeniorenwedstrijdZonderPoule_NeemtHetHuidigeTeamschemaNietOver()
    {
        var poort = Poort(14);
        poort.Wedstrijden = Programma();
        var uitkomst = await Haal(poort);
        uitkomst.Resultaat!.Spoor.Should().Be("senioren-b");
        poort.Aanroepen.Should().NotContain("HaalSpeelschemaOpAsync");
    }

    [Fact]
    public async Task Jeugdteam_VraagHetSpeelschemaNooitOp()
    {
        var poort = Poort(12, "JO19");
        poort.Wedstrijden = Programma().Select(w => w with { Competitie = "Onder 19", Klasse = "Hoofdklasse" }).ToList();

        var uitkomst = await Haal(poort);

        uitkomst.Resultaat!.Spoor.Should().Be("junioren-b");
        poort.Aanroepen.Should().NotContain("HaalSpeelschemaOpAsync");
    }

    [Fact]
    public async Task Senioren_VragenHetSpeelschemaOp()
    {
        var poort = Poort(12);

        await Haal(poort);

        poort.Aanroepen.Count(a => a == "HaalSpeelschemaOpAsync").Should().Be(1);
    }
}
