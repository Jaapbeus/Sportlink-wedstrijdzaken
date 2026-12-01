using AwesomeAssertions;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Endpoints.Tests.Teamrooster.TeamRoosterTestData;

namespace Planner.Endpoints.Tests.Teamrooster;

/// <summary>De keuzelijst van te verzetten wedstrijden (#2032, §5.5): elke weekdag, ook afgelast, zonder zelf geplande oefenwedstrijden.</summary>
public class TeamRoosterKiesbareWedstrijdenTests
{
    private static readonly DateOnly Woensdag = D("2026-12-09");

    private static FakeTeamRoosterPoort Poort()
    {
        var poort = new FakeTeamRoosterPoort { Wedstrijden = Programma() };
        poort.Wedstrijden.Add(Wedstrijd(Woensdag, 150));
        poort.Wedstrijden.Add(Wedstrijd(D("2026-12-02"), 151, status: WedstrijdStatus.Afgelast));
        poort.Wedstrijden.Add(Wedstrijd(D("2026-12-16"), null, WedstrijdSoort.Oefenwedstrijd, zelfGepland: true));
        poort.Wedstrijden.Add(Wedstrijd(D("2026-12-23"), 152, WedstrijdSoort.Oefenwedstrijd));
        return poort;
    }

    private static async Task<TeamRoosterResponse> Antwoord(FakeTeamRoosterPoort poort, long? code)
    {
        var u = await TeamRoosterOrkestratie.HaalOpAsync(poort, Vraag(code: code), Vandaag, Nu);
        return TeamRoosterResponseMapping.Van(u.Resultaat!);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(GekozenCode)]
    public async Task WoensdagwedstrijdStaatNaastZaterdagwedstrijdenInDeKeuzelijst(long? gekozen)
    {
        var r = await Antwoord(Poort(), gekozen);

        var datums = r.KiesbareWedstrijden.Select(w => w.Datum).ToList();
        datums.Should().Contain("2026-12-09", "een wedstrijd buiten de vaste speeldag is ook kiesbaar");
        datums.Should().Contain(["2026-12-05", "2026-12-12", "2027-01-16"]);
        datums.Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task AfgelasteWedstrijdStaatInDeKeuzelijst_GespeeldeEnZelfGeplandeNiet()
    {
        var r = await Antwoord(Poort(), null);

        r.KiesbareWedstrijden.Should().Contain(w => w.Wedstrijdcode == 151 && w.Status == "afgelast");
        r.KiesbareWedstrijden.Should().NotContain(w => w.Wedstrijdcode == 99, "een gespeelde wedstrijd valt af");
        r.KiesbareWedstrijden.Should().NotContain(w => w.ZelfGepland, "een zelf geplande oefenwedstrijd zonder code valt af");
        r.KiesbareWedstrijden.Should().Contain(w => w.Wedstrijdcode == 152, "een oefenwedstrijd uit Sportlink heeft wel een code");
    }

    [Fact]
    public async Task WedstrijdOpVandaagOfEerderBlijftBuitenDeKeuzelijstTenzijAfgelast()
    {
        var poort = Poort();
        poort.Wedstrijden.Add(Wedstrijd(Vandaag, 153));

        var r = await Antwoord(poort, null);

        r.KiesbareWedstrijden.Should().NotContain(w => w.Wedstrijdcode == 153);
    }
}
