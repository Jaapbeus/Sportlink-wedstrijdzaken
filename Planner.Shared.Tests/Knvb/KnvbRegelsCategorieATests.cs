using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

public class KnvbRegelsCategorieATests
{
    private const AkkoordNodig TegenstanderEnKnvb = AkkoordNodig.Tegenstander | AkkoordNodig.Knvb;

    [Theory]
    [InlineData("2026-12-12", DatumOordeel.Past)]
    [InlineData("2026-12-05", DatumOordeel.Past)]
    [InlineData("2026-12-13", DatumOordeel.Onbekend)]
    [InlineData("2027-01-16", DatumOordeel.PastNiet)]
    public void JeugdNajaar_Ac15_RondOmTwaalfEnDertienDecember(string kandidaat, DatumOordeel verwacht)
    {
        var uitkomst = Beoordeel(JeugdA(), kandidaat, "2026-11-01");

        uitkomst.Oordeel.Should().Be(verwacht);
        uitkomst.Akkoord.Should().Be(TegenstanderEnKnvb);
    }

    [Theory]
    [InlineData("2027-05-15", DatumOordeel.Past)]
    [InlineData("2027-05-16", DatumOordeel.Onbekend)]
    [InlineData("2027-05-22", DatumOordeel.PastNiet)]
    public void JeugdVoorjaar_Ac15_RondOmVijftienEnZestienMei(string kandidaat, DatumOordeel verwacht)
        => Beoordeel(JeugdA("2027-04-24"), kandidaat, "2027-04-01").Oordeel.Should().Be(verwacht);

    [Fact]
    public void Jeugd_TegenspraakNoemtBeideBronnen()
    {
        var reden = Beoordeel(JeugdA(), "2026-12-13", "2026-11-01").Reden;

        reden.Should().Contain("12 december 2026").And.Contain("13 december 2026")
            .And.Contain("Handboek").And.Contain("Assist");
    }

    [Fact]
    public void JeugdDivisie_WerktOokMetDivisie()
        => Beoordeel(JeugdA(klasse: "Divisie"), "2026-12-05", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Past);

    [Fact]
    public void LaatsteSpeeldagVerplaatstNiet()
    {
        var uitkomst = Beoordeel(JeugdA("2027-05-29"), "2027-05-22", "2027-05-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.PastNiet);
        uitkomst.Reden.Should().Contain("laatste speeldag");
    }

    [Fact]
    public void DrieDagenRegel_TeLaatDoorgegeven_PastNiet()
    {
        Beoordeel(MannenA(), "2026-11-25", "2026-11-19").Oordeel.Should().Be(DatumOordeel.PastNiet);
        Beoordeel(MannenA(), "2026-11-25", "2026-11-18").Oordeel.Should().Be(DatumOordeel.Past);
    }

    [Theory]
    [InlineData("2026-11-25", DatumOordeel.Past)]
    [InlineData("2026-11-27", DatumOordeel.Past)]
    [InlineData("2026-11-28", DatumOordeel.PastNiet)]
    [InlineData("2026-11-29", DatumOordeel.PastNiet)]
    public void MannenStandaard_MoetVoorDeEerstvolgendeSpeelronde(string kandidaat, DatumOordeel verwacht)
    {
        var uitkomst = Beoordeel(MannenA(), kandidaat, "2026-11-01");

        uitkomst.Oordeel.Should().Be(verwacht);
        uitkomst.UitersteDatum.Should().Be(D("2026-11-27"));
    }

    [Theory]
    [InlineData("2026-12-05", DatumOordeel.Past)]
    [InlineData("2026-12-12", DatumOordeel.PastNiet)]
    public void ReserveHoofdklasse_TweeWekenNaDeOorspronkelijkeDatum(string kandidaat, DatumOordeel verwacht)
    {
        var ctx = Ctx(TeamCategorie.A, "Senioren", "Hoofdklasse", "Reserve Hoofdklasse", "senioren-a");

        Beoordeel(ctx, kandidaat, "2026-11-01").Oordeel.Should().Be(verwacht);
    }

    [Fact]
    public void Reserve_VanafEersteMeiNietNaarLater()
    {
        var ctx = Ctx(TeamCategorie.A, "Senioren", "Hoofdklasse", "Reserve Hoofdklasse", "senioren-a", "2027-05-01");

        Beoordeel(ctx, "2027-05-08", "2027-04-10").Oordeel.Should().Be(DatumOordeel.PastNiet);
        Beoordeel(ctx, "2027-04-17", "2027-04-10").Oordeel.Should().Be(DatumOordeel.Past);
    }

    [Theory]
    [InlineData("2026-12-12", DatumOordeel.Past)]
    [InlineData("2026-12-13", DatumOordeel.PastNiet)]
    public void Vrouwen2eKlasse_DrieWeken(string kandidaat, DatumOordeel verwacht)
    {
        var ctx = Ctx(TeamCategorie.A, "Senioren Vrouwen", "2e klasse", "Standaard", "senioren-a");

        Beoordeel(ctx, kandidaat, "2026-11-01").Oordeel.Should().Be(verwacht);
    }

    [Fact]
    public void VrouwenEersteKlasse_TweeWeken()
    {
        var ctx = Ctx(TeamCategorie.A, "Senioren Vrouwen", "1e klasse", "Standaard", "senioren-a");

        Beoordeel(ctx, "2026-12-05", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Past);
        Beoordeel(ctx, "2026-12-06", "2026-11-01").Oordeel.Should().Be(DatumOordeel.PastNiet);
    }

    [Fact]
    public void O23Divisie_TweeWeken()
    {
        var ctx = Ctx(TeamCategorie.A, "JO23", "Divisie", "O23 Divisie", "o23-a");

        Beoordeel(ctx, "2026-12-05", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Past);
    }

    [Fact]
    public void Ac16_AfgelasteCompetitiewedstrijdA_KnvbPlantOpnieuwIn()
    {
        var ctx = MannenA() with { Situatie = Situatie.Inhalen };

        Regels.WieBeslist(ctx).Should().Be(WieBeslist.Knvb);
        var uitkomst = Beoordeel(ctx, "2026-12-05", "2026-11-25");
        uitkomst.Oordeel.Should().Be(DatumOordeel.Onbekend);
        uitkomst.WieBeslist.Should().Be(WieBeslist.Knvb);
        uitkomst.Akkoord.Should().Be(AkkoordNodig.Knvb);
        uitkomst.Reden.Should().Be("De KNVB plant deze wedstrijd opnieuw in.");
    }

    [Fact]
    public void Verplaatsen_WordtNietDoorDeKnvbIngepland()
        => Regels.WieBeslist(MannenA()).Should().Be(WieBeslist.ClubsOnderling);

    [Fact]
    public void Ac21_OnbekendNiveauGeeftOnbekend()
    {
        var ctx = Ctx(TeamCategorie.A, "Senioren", "Gewestelijk", "Standaard", "senioren-a");

        Beoordeel(ctx, "2026-11-25", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Onbekend);
    }

    [Fact]
    public void UitwedstrijdVoegtThuisclubToeBijPast()
    {
        var ctx = MannenA() with { ThuisUit = ThuisUit.Uit };

        Beoordeel(ctx, "2026-11-25", "2026-11-01").Akkoord.Should().Be(TegenstanderEnKnvb | AkkoordNodig.ThuisclubVeldEnTijd);
        Beoordeel(ctx, "2026-12-05", "2026-11-01").Akkoord.Should().Be(TegenstanderEnKnvb);
    }

    public static TheoryData<string, string, string, string> HandboekGroepen => new()
    {
        { "Senioren", "3e klasse", "Standaard", "senioren-a" },
        { "Senioren", "Hoofdklasse", "Reserve Hoofdklasse", "senioren-a" },
        { "JO23", "Divisie", "O23 Divisie", "o23-a" },
        { "Senioren Vrouwen", "1e klasse", "Standaard", "senioren-a" },
        { "Senioren Vrouwen", "2e klasse", "Standaard", "senioren-a" },
        { "JO15", "Hoofdklasse", "JO15 Hoofdklasse", "junioren-a" },
        { "JO15", "Divisie", "JO15 Divisie", "junioren-a" }
    };

    [Theory]
    [MemberData(nameof(HandboekGroepen))]
    public void LaatsteSpeeldag_PastNiet_EenNaLaatste_OnbekendMetBeideBronnen(
        string leeftijd, string klasse, string competitie, string spoor)
    {
        var laatste = Beoordeel(Ctx(TeamCategorie.A, leeftijd, klasse, competitie, spoor, "2027-05-29"), "2027-05-22", "2027-05-01");
        var eenNaLaatste = Beoordeel(Ctx(TeamCategorie.A, leeftijd, klasse, competitie, spoor, "2027-05-22"), "2027-05-15", "2027-05-01");

        laatste.Oordeel.Should().Be(DatumOordeel.PastNiet);
        eenNaLaatste.Oordeel.Should().Be(DatumOordeel.Onbekend);
        eenNaLaatste.Reden.Should().Contain("Handboek").And.Contain("Assist").And.Contain("een-na-laatste");
    }

    [Theory]
    [InlineData("2027-05-08", "2027-05-12", DatumOordeel.Onbekend)]
    [InlineData("2027-05-08", "2027-05-15", DatumOordeel.PastNiet)]
    [InlineData("2027-05-08", "2027-05-04", DatumOordeel.Past)]
    [InlineData("2027-04-30", "2027-05-01", DatumOordeel.PastNiet)]
    [InlineData("2027-04-30", "2027-05-04", DatumOordeel.PastNiet)] // vrijdag: volgende ronde is 1 mei; 4 mei en niet de feestdag 5 mei (#2045)
    [InlineData("2027-04-30", "2027-04-28", DatumOordeel.Past)]
    [InlineData("2027-05-01", "2027-05-04", DatumOordeel.Past)]
    [InlineData("2027-05-01", "2027-05-08", DatumOordeel.PastNiet)]
    [InlineData("2027-05-01", "2027-04-28", DatumOordeel.Past)]
    [InlineData("2027-05-02", "2027-05-04", DatumOordeel.Onbekend)]
    [InlineData("2027-05-02", "2027-05-08", DatumOordeel.PastNiet)]
    [InlineData("2027-05-02", "2027-04-28", DatumOordeel.Past)]
    public void MannenStandaard_AlleenNaEersteMeiTegenspraak_AndersHandboek(string origineel, string kandidaat, DatumOordeel verwacht)
    {
        var uitkomst = Beoordeel(MannenA(origineel), kandidaat, "2027-04-20");

        uitkomst.Oordeel.Should().Be(verwacht);
        if (verwacht == DatumOordeel.Onbekend)
            uitkomst.Reden.Should().Contain("Handboek").And.Contain("Assist");
    }
}
