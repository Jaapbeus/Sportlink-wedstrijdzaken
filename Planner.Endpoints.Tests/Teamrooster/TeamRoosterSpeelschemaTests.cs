using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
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
            Wedstrijden = Programma(),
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
