using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

public class KnvbRegelsetTests
{
    [Fact]
    public void Ac23_VoorSeizoen_AlleenTweeduizendzesentwintigBestaat()
    {
        KnvbRegelsets.VoorSeizoen("2026/2027").Should().NotBeNull();
        KnvbRegelsets.VoorSeizoen("2027/2028").Should().BeNull();
        KnvbRegelsets.VoorSeizoen("2026/'27").Should().BeNull();
    }

    [Theory]
    [InlineData(KalenderStatus.Concept)]
    [InlineData(KalenderStatus.AlleenStartdatum)]
    [InlineData(KalenderStatus.Ontbreekt)]
    public void Ac23_Ac24_KalenderNietGecontroleerd_Onbekend(KalenderStatus status)
        => Beoordeel(Ctx(), "2026-12-05", "2026-11-01", Kalender(status: status)).Oordeel.Should().Be(DatumOordeel.Onbekend);

    [Fact]
    public void AlleenStartdatum_ZegtDatDeRegelsNogOnbekendZijn()
        => Beoordeel(Ctx(), "2026-12-05", "2026-11-01", Kalender(status: KalenderStatus.AlleenStartdatum)).Reden
            .Should().Contain("Startdatum bekend");

    [Fact]
    public void GeenKalender_Onbekend()
        => Regels.Beoordeel(Ctx(), D("2026-12-05"), null, [], D("2026-11-01")).Oordeel.Should().Be(DatumOordeel.Onbekend);

    [Fact]
    public void KandidaatOpOfVoorVandaag_PastNiet()
        => Beoordeel(Ctx(), "2026-11-01", "2026-11-01").Oordeel.Should().Be(DatumOordeel.PastNiet);

    [Fact]
    public void Oefenwedstrijd_PastMetAkkoordTegenstander()
    {
        var uitkomst = Beoordeel(Ctx(soort: WedstrijdSoort.Oefenwedstrijd), "2026-11-28", "2026-11-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Past);
        uitkomst.Akkoord.Should().Be(AkkoordNodig.Tegenstander);
    }

    [Theory]
    [InlineData("2026-12-19")]
    [InlineData("2026-12-20")]
    public void KnvbVrijWeekend_ZondagGebruiktDeZaterdagRij_Onbekend(string kandidaat)
        => Beoordeel(Ctx(), kandidaat, "2026-11-01").Reden.Should().Contain("KNVB-vrij weekend");

    [Fact]
    public void ZaterdagZonderRijInKalender_Onbekend()
        => Beoordeel(Ctx(), "2027-07-03", "2026-11-01").Oordeel.Should().Be(DatumOordeel.Onbekend);

    [Fact]
    public void DoordeweekseKandidaatHeeftGeenRijEnGaatDoor()
    {
        var uitkomst = Beoordeel(Ctx(), "2026-12-02", "2026-11-01");

        uitkomst.Oordeel.Should().Be(DatumOordeel.Past);
        uitkomst.IsInhaaldag.Should().BeFalse();
    }

    [Fact]
    public void Inhaaldag_WordtGemeld()
    {
        var kalender = Kalender() with { Dagen = [new SpoorDag(D("2026-12-05"), KalenderDagtype.InhaalOfBeker, null), .. Kalender().Dagen.Where(d => d.Datum != D("2026-12-05"))] };

        Beoordeel(Ctx(), "2026-12-06", "2026-11-01", kalender).IsInhaaldag.Should().BeTrue();
        Beoordeel(Ctx(), "2026-12-12", "2026-11-01", kalender).IsInhaaldag.Should().BeFalse();
    }

    [Fact]
    public void Ac18_Beker_AlleenVoorDeOorspronkelijkeDatum_MetKnvbAkkoord()
    {
        var ctx = Ctx(soort: WedstrijdSoort.Beker, origineel: "2026-10-10");

        var eerder = Beoordeel(ctx, "2026-10-03", "2026-09-25");
        eerder.Oordeel.Should().Be(DatumOordeel.Past);
        eerder.Akkoord.Should().Be(AkkoordNodig.Tegenstander | AkkoordNodig.Knvb);
        Beoordeel(ctx, "2026-10-17", "2026-09-25").Oordeel.Should().Be(DatumOordeel.PastNiet);
        Beoordeel(ctx with { Situatie = Situatie.Inhalen }, "2026-10-17", "2026-09-25").Oordeel.Should().Be(DatumOordeel.Onbekend);
    }

    [Fact]
    public void ElkeRegelHeeftBronnen_JeugdEnSeniorenHebbenTweeWaarden()
    {
        var regelset = (KnvbRegelset2026_2027)Regels;

        regelset.Regels.Should().OnlyContain(r => r.Bronnen.Count >= 1 && r.Bronnen.All(b => b.Document != "" && b.Vindplaats != "" && b.Waarde != ""));
        regelset.Regels.Single(r => r.Id == "A-jeugd-voorjaar").Bronnen.Select(b => b.Waarde).Should().BeEquivalentTo("15 mei 2027", "16 mei 2027");
        regelset.Regels.Single(r => r.Id == "B-senioren-najaar").Bronnen.Should().HaveCount(2);
    }

    [Fact]
    public void Ac19_Aanvangstijd_AlleenAanwijzingBuitenDeUitzonderingenEnVoorAchtDagen()
    {
        var b = Ctx();
        Regels.AanvangstijdAanwijzing(b, D("2026-11-01")).Should().Contain("aanvangstijd").And.Contain("13 november 2026");
        Regels.AanvangstijdAanwijzing(b, D("2026-11-14")).Should().BeNull();
        Regels.AanvangstijdAanwijzing(MannenA(), D("2026-11-01")).Should().BeNull();
        Regels.AanvangstijdAanwijzing(Ctx(TeamCategorie.A, "Senioren Vrouwen", "Hoofdklasse"), D("2026-11-01")).Should().BeNull();
        Regels.AanvangstijdAanwijzing(JeugdA(klasse: "Divisie"), D("2026-11-01")).Should().BeNull();
        Regels.AanvangstijdAanwijzing(Ctx(TeamCategorie.A, klasse: "Onbekend"), D("2026-11-01")).Should().BeNull();
    }
}
