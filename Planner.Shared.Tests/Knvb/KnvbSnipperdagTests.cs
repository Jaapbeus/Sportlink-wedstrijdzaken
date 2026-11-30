using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

public class KnvbSnipperdagTests
{
    [Fact]
    public void InAanmerking_GeeftGrensEnDeadlineEnNoemtBeideDatums()
    {
        var uitkomst = Regels.Snipperdag(Ctx(origineel: "2027-03-06"), false);

        uitkomst.InAanmerking.Should().BeTrue();
        uitkomst.SeizoensGrens.Should().Be(D("2027-03-06"));
        uitkomst.AanvraagDeadline.Should().Be(new DateTime(2027, 3, 2, 23, 59, 0));
        uitkomst.Melding.Should().Contain("2 maart 2027").And.Contain("6 maart 2027");
    }

    [Fact]
    public void Deadline_IsDeLaatsteDinsdagStriktVoorDeWedstrijd()
        => Regels.Snipperdag(Ctx(origineel: "2027-03-02"), false).AanvraagDeadline.Should().Be(new DateTime(2027, 2, 23, 23, 59, 0));

    [Theory]
    [InlineData(DayOfWeek.Saturday, "2027-03-06", true)]
    [InlineData(DayOfWeek.Saturday, "2027-03-07", false)]
    [InlineData(DayOfWeek.Sunday, "2027-03-07", true)]
    [InlineData(DayOfWeek.Sunday, "2027-03-13", false)]
    public void Ac22_SeizoensGrensIsZesOfZevenMaart(DayOfWeek speeldag, string origineel, bool verwacht)
        => Regels.Snipperdag(Ctx(origineel: origineel, speeldag: speeldag), false).InAanmerking.Should().Be(verwacht);

    [Fact]
    public void Ac22_Gebruikt_KomtNietInAanmerking()
    {
        var uitkomst = Regels.Snipperdag(Ctx(origineel: "2027-02-20"), true);

        uitkomst.InAanmerking.Should().BeFalse();
        uitkomst.Gebruikt.Should().BeTrue();
        uitkomst.Melding.Should().Contain("gebruikt");
    }

    [Theory]
    [InlineData("JO9", null, "pupillen")]
    [InlineData("MO12", null, "pupillen")]
    [InlineData("MO13", null, "meiden")]
    [InlineData("MO20", null, "meiden")]
    [InlineData("JO15", 1, "junioren-b")]
    public void Ac22_Uitsluitingen(string leeftijd, int? fase, string spoor)
        => Regels.Snipperdag(Ctx(leeftijd: leeftijd, spoor: spoor, fase: fase, origineel: "2027-02-20"), false)
            .InAanmerking.Should().BeFalse();

    [Fact]
    public void Ac22_JuniorenInFaseTwee_KomenWelInAanmerking()
        => Regels.Snipperdag(Ctx(leeftijd: "JO15", spoor: "junioren-b", fase: 2, origineel: "2027-02-20"), false)
            .InAanmerking.Should().BeTrue();

    [Fact]
    public void Ac22_BekerCategorieAEnInhalenKomenNietInAanmerking()
    {
        Regels.Snipperdag(Ctx(soort: WedstrijdSoort.Beker, origineel: "2027-02-20"), false).InAanmerking.Should().BeFalse();
        Regels.Snipperdag(MannenA("2027-02-20"), false).InAanmerking.Should().BeFalse();
        Regels.Snipperdag(Ctx(situatie: Situatie.Inhalen, origineel: "2027-02-20"), false).InAanmerking.Should().BeFalse();
    }

    [Fact]
    public void Melding_IsAltijdGevuld()
    {
        Regels.Snipperdag(Ctx(leeftijd: "JO9", origineel: "2027-02-20"), false).Melding.Should().NotBeNullOrWhiteSpace();
        Regels.Snipperdag(Ctx(leeftijd: "Onbekend", origineel: "2027-02-20"), false).Melding.Should().NotBeNullOrWhiteSpace();
    }
}
