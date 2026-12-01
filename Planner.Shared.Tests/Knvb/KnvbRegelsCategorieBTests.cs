using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

public class KnvbRegelsCategorieBTests
{
    private static readonly IReadOnlyList<ProgrammaPeriode> Perioden =
        SpoorPerioden.Bepaal(SpoorPeriodenTests.MetFasen("pupillen"), D("2026-08-01"), D("2027-06-20"));

    private static KnvbWedstrijdContext Pupillen() => Ctx(leeftijd: "JO9", klasse: "1e klasse", spoor: "pupillen", origineel: "2026-09-26", fase: 1);

    private static KnvbWedstrijdContext Junioren() => Ctx(leeftijd: "JO15", klasse: "1e klasse", spoor: "junioren-b", origineel: "2026-09-26", fase: 1);

    private static KnvbUitkomst Fasen(KnvbWedstrijdContext ctx, string kandidaat)
        => Beoordeel(ctx, kandidaat, "2026-09-01", SpoorPeriodenTests.MetFasen(ctx.Spoor!), Perioden);

    [Theory]
    [InlineData("2026-10-10", DatumOordeel.Past)]
    [InlineData("2026-10-13", DatumOordeel.Past)]
    [InlineData("2026-10-16", DatumOordeel.Past)]
    [InlineData("2026-10-17", DatumOordeel.PastNiet)]
    public void Ac20_Pupillen_NietNaDeStartVanDeVolgendeFase(string kandidaat, DatumOordeel verwacht)
        => Fasen(Pupillen(), kandidaat).Oordeel.Should().Be(verwacht);

    [Theory]
    [InlineData("2026-10-10", DatumOordeel.Past)]
    [InlineData("2026-10-11", DatumOordeel.Past)]
    [InlineData("2026-10-13", DatumOordeel.PastNiet)]
    [InlineData("2026-10-17", DatumOordeel.PastNiet)]
    public void Ac20_Junioren_TotHetEersteInhaalweekendNaDeFase(string kandidaat, DatumOordeel verwacht)
        => Fasen(Junioren(), kandidaat).Oordeel.Should().Be(verwacht);

    [Fact]
    public void Pupillen_FaseNietGevonden_Onbekend()
        => Fasen(Pupillen() with { Fase = 7 }, "2026-10-10").Oordeel.Should().Be(DatumOordeel.Onbekend);

    [Fact]
    public void Junioren_ZonderInhaalDatum_Onbekend()
    {
        var kalender = SpoorPeriodenTests.MetFasen() with { Dagen = SpoorPeriodenTests.MetFasen().Dagen.Where(d => d.Dagtype != KalenderDagtype.Inhaal).ToList() };
        var perioden = SpoorPerioden.Bepaal(kalender, D("2026-08-01"), D("2027-06-20"));

        Beoordeel(Junioren(), "2026-10-10", "2026-09-01", kalender, perioden).Oordeel.Should().Be(DatumOordeel.Onbekend);
    }

    [Theory]
    [InlineData("2027-01-23", DatumOordeel.Past)]
    [InlineData("2027-01-30", DatumOordeel.Past)]
    [InlineData("2027-01-31", DatumOordeel.Onbekend)]
    [InlineData("2027-02-06", DatumOordeel.PastNiet)]
    public void SeniorenNajaar_VoorEenendertigJanuari(string kandidaat, DatumOordeel verwacht)
        => Beoordeel(Ctx(origineel: "2026-11-21"), kandidaat, "2026-11-01").Oordeel.Should().Be(verwacht);

    [Fact]
    public void SeniorenNajaar_EenendertigJanuari_NoemtBeideBronnen()
        => Beoordeel(Ctx(), "2027-01-31", "2026-11-01").Reden.Should().Contain("vóór 31 januari").And.Contain("uiterlijk 31 januari");

    [Theory]
    [InlineData("2027-05-22", DatumOordeel.Past)]
    [InlineData("2027-06-21", DatumOordeel.PastNiet)]
    public void SeniorenVoorjaar_VoorEenentwintigJuni(string kandidaat, DatumOordeel verwacht)
        => Beoordeel(Ctx(origineel: "2027-03-20"), kandidaat, "2027-03-01").Oordeel.Should().Be(verwacht);

    [Theory]
    [InlineData("2027-05-08", DatumOordeel.Past)]
    [InlineData("2027-05-15", DatumOordeel.PastNiet)]
    public void Vrouwen3eKlasse_UiterlijkNegenMei(string kandidaat, DatumOordeel verwacht)
    {
        var ctx = Ctx(leeftijd: "Senioren Vrouwen", klasse: "3e klasse", origineel: "2027-03-20");

        Beoordeel(ctx, kandidaat, "2027-03-01").Oordeel.Should().Be(verwacht);
    }

    [Fact]
    public void Senioren_OorspronkelijkeDatumBuitenDeVensters_Onbekend()
        => Beoordeel(Ctx(origineel: "2026-09-19"), "2026-10-03", "2026-09-01").Oordeel.Should().Be(DatumOordeel.Onbekend);

    [Fact]
    public void Verplaatsen_AfspraakMoetVoorDeOorspronkelijkeDatumZijn()
        => Beoordeel(Ctx(), "2026-12-05", "2026-11-21").Oordeel.Should().Be(DatumOordeel.PastNiet);

    [Fact]
    public void Ac19_BinnenAchtDagenKomtDeKnvbBijHetAkkoord()
    {
        Beoordeel(Ctx(), "2026-12-05", "2026-11-01").Akkoord.Should().Be(AkkoordNodig.Tegenstander);
        Beoordeel(Ctx(), "2026-12-05", "2026-11-13").Akkoord.Should().Be(AkkoordNodig.Tegenstander);
        Beoordeel(Ctx(), "2026-12-05", "2026-11-14").Akkoord.Should().Be(AkkoordNodig.Tegenstander | AkkoordNodig.Knvb);
    }

    [Fact]
    public void Ac17_AfgelasteWedstrijdB_TegenstanderEnMeldenBijKnvb_ZonderVoorOorspronkelijkeRegel()
    {
        var ctx = Ctx(situatie: Situatie.Inhalen);

        Regels.WieBeslist(ctx).Should().Be(WieBeslist.ClubsOnderling);
        var uitkomst = Beoordeel(ctx, "2026-12-05", "2026-11-25");
        uitkomst.Oordeel.Should().Be(DatumOordeel.Past);
        uitkomst.Akkoord.Should().Be(AkkoordNodig.Tegenstander | AkkoordNodig.MeldenBijKnvb);
    }

    [Theory]
    [InlineData("2026-11-21")] // de eigen, afgelaste datum zelf
    [InlineData("2026-11-14")] // een datum vóór de oorspronkelijke datum
    public void AfgelasteWedstrijd_WordtNooitOpOfVoorDeOorspronkelijkeDatumVoorgesteld(string kandidaat)
    {
        var uitkomst = Beoordeel(Ctx(situatie: Situatie.Inhalen, origineel: "2026-11-21"), kandidaat, "2026-11-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.PastNiet);
        uitkomst.Reden.Should().Contain("na de oorspronkelijke datum");
    }

    [Fact]
    public void UitwedstrijdVoegtThuisclubToeBijPast()
        => Beoordeel(Ctx(thuisUit: ThuisUit.Uit), "2026-12-05", "2026-11-01").Akkoord
            .Should().Be(AkkoordNodig.Tegenstander | AkkoordNodig.ThuisclubVeldEnTijd);

    [Fact]
    public void Ac21_OnbekendSpoorGeeftOnbekend()
    {
        Beoordeel(Ctx(spoor: null), "2026-12-05", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Onbekend);
        Beoordeel(Ctx(spoor: "iets-anders"), "2026-12-05", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Onbekend);
    }

    [Theory]
    [InlineData("2027-05-08", "2027-05-15", DatumOordeel.PastNiet)]
    [InlineData("2027-05-08", "2027-05-12", DatumOordeel.PastNiet)]
    [InlineData("2027-05-08", "2027-05-01", DatumOordeel.Past)]
    [InlineData("2027-05-01", "2027-05-08", DatumOordeel.Onbekend)]
    [InlineData("2027-05-01", "2027-04-24", DatumOordeel.Past)]
    [InlineData("2027-04-20", "2027-05-09", DatumOordeel.Past)]
    [InlineData("2027-04-20", "2027-05-10", DatumOordeel.PastNiet)]
    public void Vrouwen3eKlasse_RondEersteMei_PuntZevenEnAcht(string origineel, string kandidaat, DatumOordeel verwacht)
    {
        var ctx = Ctx(leeftijd: "Senioren Vrouwen", klasse: "3e klasse", origineel: origineel);

        var uitkomst = Beoordeel(ctx, kandidaat, "2027-04-10");

        uitkomst.Oordeel.Should().Be(verwacht);
        if (verwacht == DatumOordeel.Onbekend)
            uitkomst.Reden.Should().Contain("punt 7").And.Contain("punt 8").And.Contain("Handboek");
    }
}
