using AwesomeAssertions;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;
using Xunit;
using static Planner.Shared.Tests.Teamrooster.TeamRoosterTestHulp;

namespace Planner.Shared.Tests.Teamrooster;

/// <summary>Kerntests voor <see cref="TeamRoosterBouwer"/> (#2032), met vaste datums.</summary>
public class TeamRoosterBouwerTests
{
    private static readonly DateOnly Za1 = new(2026, 12, 5);
    private static readonly DateOnly Za2 = new(2026, 12, 12);
    private static readonly DateOnly Za3 = new(2026, 12, 19);

    private static RoosterDag Dag(TeamRoosterResultaat r, DateOnly d) => r.Dagen.Single(x => x.Datum == d);

    private static List<RoosterWedstrijd> Programma() =>
    [
        Wedstrijd(new DateOnly(2026, 11, 28), code: 10, status: WedstrijdStatus.Gespeeld),
        Wedstrijd(Za2, code: 11),
        Wedstrijd(new DateOnly(2027, 1, 16), code: 12),
    ];

    [Fact]
    public void Ac01_AlleSpeeldagenVanVandaagTotSeizoenseinde()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma()));

        r.Dagen.Should().OnlyContain(d => d.Datum.DayOfWeek == DayOfWeek.Saturday);
        r.Dagen.First().Datum.Should().Be(Za1);
        r.Dagen.Last().Datum.Should().Be(new DateOnly(2027, 6, 26));
        r.Dagen.Should().BeInAscendingOrder(d => d.Datum);
    }

    [Fact]
    public void Ac01_ThuisEnUitWedstrijdBeidenBezet()
    {
        var w = new List<RoosterWedstrijd>
        {
            Wedstrijd(Za1, code: 1, thuisUit: ThuisUit.Thuis),
            Wedstrijd(Za2, code: 2, thuisUit: ThuisUit.Uit),
        };
        var r = TeamRoosterBouwer.Bouw(Invoer(w));

        Dag(r, Za1).Status.Should().Be(DagStatus.Bezet);
        Dag(r, Za2).Status.Should().Be(DagStatus.Bezet);
    }

    [Fact]
    public void Ac03_MeerdereWedstrijdenOpEenDagZijnAllemaalZichtbaar()
    {
        var w = new List<RoosterWedstrijd> { Wedstrijd(Za1, code: 1), Wedstrijd(Za1, code: 2, soort: WedstrijdSoort.Beker) };
        var r = TeamRoosterBouwer.Bouw(Invoer(w));

        Dag(r, Za1).Wedstrijden.Should().HaveCount(2);
        Dag(r, Za1).Status.Should().Be(DagStatus.Bezet);
    }

    [Fact]
    public void Ac04_WeekZonderDekkingIsProgrammaOnbekend()
    {
        var jobs = new[] { Job(new DateOnly(2026, 8, 1), new DateOnly(2026, 12, 6)), Job(new DateOnly(2026, 12, 21), new DateOnly(2027, 6, 30)) };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), jobs));

        Dag(r, Za2).Status.Should().Be(DagStatus.Bezet);
        Dag(r, Za3).Status.Should().Be(DagStatus.ProgrammaOnbekend);
        Dag(r, Za3).StatusReden.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Ac04_MislukteOfOudeJobDektNiet()
    {
        var mislukt = TeamRoosterBouwer.Bouw(Invoer(Programma(), [Job(new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30), geslaagd: false)]));
        var oud = TeamRoosterBouwer.Bouw(Invoer(Programma(), [Job(new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30), urenGeleden: 49)]));

        Dag(mislukt, Za3).Status.Should().Be(DagStatus.ProgrammaOnbekend);
        Dag(oud, Za3).Status.Should().Be(DagStatus.ProgrammaOnbekend);
    }

    [Fact]
    public void ZonderKalender_DatumTussenTweeWedstrijdenVanDezelfdeCompetitieIsVrij()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma()));

        Dag(r, Za1).Status.Should().Be(DagStatus.Vrij);
        Dag(r, Za3).Status.Should().Be(DagStatus.Vrij);
        Dag(r, new DateOnly(2027, 1, 23)).Status.Should().Be(DagStatus.ProgrammaOnbekend);
    }

    [Fact]
    public void Ac05_LeegInhaalweekendBinnenGepubliceerdeFaseIsVrij()
    {
        var inhaal = new DateOnly(2026, 12, 19);
        var perioden = new[]
        {
            new ProgrammaPeriode(1, new DateOnly(2026, 8, 29), new DateOnly(2026, 12, 31), inhaal),
            new ProgrammaPeriode(2, new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30), null),
        };
        var w = new List<RoosterWedstrijd> { Wedstrijd(Za1, 1), Wedstrijd(Za2, 2) };
        var r = TeamRoosterBouwer.Bouw(Invoer(w, kalender: Gecontroleerd(), perioden: perioden));

        Dag(r, inhaal).Status.Should().Be(DagStatus.Vrij);
    }

    [Fact]
    public void Ac06_DatumInFaseZonderWedstrijdenIsProgrammaOnbekend()
    {
        var perioden = new[]
        {
            new ProgrammaPeriode(1, new DateOnly(2026, 8, 29), new DateOnly(2026, 12, 31), null),
            new ProgrammaPeriode(2, new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30), null),
        };
        var w = new List<RoosterWedstrijd> { Wedstrijd(Za1, 1), Wedstrijd(Za2, 2) };
        var r = TeamRoosterBouwer.Bouw(Invoer(w, kalender: Gecontroleerd(), perioden: perioden));

        Dag(r, new DateOnly(2027, 1, 9)).Status.Should().Be(DagStatus.ProgrammaOnbekend);
    }

    [Fact]
    public void Ac06_FasenummerMoetOvereenkomenAlsBeideBekendZijn()
    {
        var perioden = new[] { new ProgrammaPeriode(2, new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30), null) };
        var w = new List<RoosterWedstrijd> { Wedstrijd(new DateOnly(2027, 1, 9), 1, competitie: "Competitie 1e fase") };
        var r = TeamRoosterBouwer.Bouw(Invoer(w, kalender: Gecontroleerd(), perioden: perioden));

        Dag(r, new DateOnly(2027, 1, 16)).Status.Should().Be(DagStatus.ProgrammaOnbekend);
    }

    [Fact]
    public void Ac06_TeamZonderWedstrijdenIsNergensVrij()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer([]));

        r.Dagen.Should().NotBeEmpty().And.OnlyContain(d => d.Status == DagStatus.ProgrammaOnbekend);
    }

    [Fact]
    public void Ac07_AlleenOefenwedstrijdIsVrijMetMelding()
    {
        var w = Programma();
        var oefen = Wedstrijd(Za1, code: null, soort: WedstrijdSoort.Oefenwedstrijd, competitie: null);
        w.Add(oefen);
        var r = TeamRoosterBouwer.Bouw(Invoer(w));

        Dag(r, Za1).Status.Should().Be(DagStatus.Vrij);
        Dag(r, Za1).Oefenwedstrijd.Should().Be(oefen);
        Dag(r, Za1).StatusReden.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Ac08_ZondagClubKrijgtZondagen()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), speeldag: DayOfWeek.Sunday));

        r.Dagen.Should().OnlyContain(d => d.Datum.DayOfWeek == DayOfWeek.Sunday);
        r.Dagen.First().Datum.Should().Be(new DateOnly(2026, 12, 6));
    }

    [Fact]
    public void GekozenWedstrijd_VrijeThuisdagKrijgtVeldEnKnvbEnWordtVoorgesteld()
    {
        var regels = new FakeRegelset();
        var veld = new Dictionary<DateOnly, VeldUitkomst> { [Za1] = Slot(), [Za3] = Slot(12) };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, regelset: regels, veld: veld));

        r.Situatie.Should().Be(Situatie.Verplaatsen);
        Dag(r, Za1).Voorstelbaar.Should().BeTrue();
        Dag(r, Za1).Rang.Should().Be(1);
        Dag(r, Za3).Rang.Should().Be(2);
        Dag(r, Za2).Voorstelbaar.Should().BeFalse();
        Dag(r, Za2).Veld.Should().BeNull();
        regels.Beoordeeld.Should().BeGreaterThan(0);
    }

    [Fact]
    public void GekozenWedstrijd_DatumZonderVelduitkomstWordtNogTeControleren()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, regelset: new FakeRegelset()));

        Dag(r, Za1).Veld!.Oordeel.Should().Be(VeldOordeel.NietGecontroleerd);
        Dag(r, Za1).Voorstelbaar.Should().BeFalse();
        r.VeldNogTeControleren.Should().Contain(Za1).And.BeInAscendingOrder();
    }

    [Fact]
    public void GekozenUitwedstrijd_KrijgtGeenVeldcheckMaarWelVoorstel()
    {
        var w = Programma();
        w[1] = Wedstrijd(Za2, 11, thuisUit: ThuisUit.Uit);
        var r = TeamRoosterBouwer.Bouw(Invoer(w, gekozen: 11, regelset: new FakeRegelset()));

        Dag(r, Za1).Veld!.Oordeel.Should().Be(VeldOordeel.Uitwedstrijd);
        Dag(r, Za1).Voorstelbaar.Should().BeTrue();
        r.VeldNogTeControleren.Should().BeEmpty();
    }

    [Fact]
    public void ZonderRegelset_KnvbIsOnbekendEnNietVoorstelbaar()
    {
        var veld = new Dictionary<DateOnly, VeldUitkomst> { [Za1] = Slot() };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, veld: veld));

        Dag(r, Za1).Knvb!.Oordeel.Should().Be(DatumOordeel.Onbekend);
        Dag(r, Za1).Voorstelbaar.Should().BeFalse();
        Dag(r, Za1).NietVoorstelbaarReden.Should().Contain("verplaatsingsregels");
    }

    [Fact]
    public void KnvbPastNiet_IsNietVoorstelbaarMetReden()
    {
        var veld = new Dictionary<DateOnly, VeldUitkomst> { [Za1] = Slot() };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, regelset: new FakeRegelset { Oordeel = DatumOordeel.PastNiet }, veld: veld));

        Dag(r, Za1).Voorstelbaar.Should().BeFalse();
        Dag(r, Za1).NietVoorstelbaarReden.Should().Be("Test.");
    }

    [Fact]
    public void Ac16_KnvbPlantOpnieuwIn_GeenEnkeleDagVoorstelbaar()
    {
        var w = Programma();
        w[1] = Wedstrijd(Za2, 11, status: WedstrijdStatus.Afgelast);
        var regels = new FakeRegelset { Wie = WieBeslist.Knvb };
        var veld = new Dictionary<DateOnly, VeldUitkomst> { [Za1] = Slot() };
        var r = TeamRoosterBouwer.Bouw(Invoer(w, gekozen: 11, regelset: regels, veld: veld));

        r.Situatie.Should().Be(Situatie.Inhalen);
        r.WieBeslist.Should().Be(WieBeslist.Knvb);
        r.Melding.Should().Be("De KNVB plant deze wedstrijd opnieuw in.");
        r.Dagen.Should().OnlyContain(d => !d.Voorstelbaar && d.Veld == null && d.Knvb == null);
        regels.Beoordeeld.Should().Be(0);
        r.AfgelastZonderNieuweDatum.Should().ContainSingle();
    }

    [Fact]
    public void AlleenStartdatum_GeeftMelding()
    {
        var kalender = Gecontroleerd() with { Status = KalenderStatus.AlleenStartdatum };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), kalender: kalender));

        r.KalenderStatus.Should().Be(KalenderStatus.AlleenStartdatum);
        r.Melding.Should().Be("Startdatum bekend, verplaatsingsregels nog onbekend.");
    }

    [Fact]
    public void OnbekendeOfGespeeldeWedstrijdKiezen_GeeftMeldingEnGeenKeuze()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 10, regelset: new FakeRegelset()));

        r.GekozenWedstrijd.Should().BeNull();
        r.Melding.Should().NotBeNullOrWhiteSpace();
        r.WieBeslist.Should().BeNull();
    }

    [Fact]
    public void Rang_InhaaldagEerstBijGelijkeDatumEnGebruikelijkeTijdVoorAfwijkend()
    {
        var veld = new Dictionary<DateOnly, VeldUitkomst> { [Za1] = Slot(12), [Za3] = Slot(10) };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, regelset: new FakeRegelset(), veld: veld));

        r.Dagen.Where(d => d.Rang.HasValue).Select(d => d.Datum).Should().Equal(Za1, Za3);
        Dag(r, Za1).Rang.Should().Be(1);
    }

    [Fact]
    public void Ac33_DoordeweeksAlleenMetInstellingAan()
    {
        var w = Programma();
        var veld = new Dictionary<DateOnly, VeldUitkomst>();
        for (var d = new DateOnly(2026, 12, 1); d < new DateOnly(2027, 1, 20); d = d.AddDays(1))
            veld[d] = Slot();
        var uit = TeamRoosterBouwer.Bouw(Invoer(w, gekozen: 11, regelset: new FakeRegelset(), veld: veld));
        var aan = TeamRoosterBouwer.Bouw(Invoer(w, gekozen: 11, regelset: new FakeRegelset(), veld: veld, doordeweeks: true));

        uit.Dagen.Should().NotContain(d => d.Doordeweeks);
        // Week van 30 nov: speeldag (5 dec) is voorstelbaar, dus geen doordeweekse rijen. Week van 7 dec: speeldag 12 dec is bezet.
        aan.Dagen.Where(d => d.Doordeweeks).Should().NotBeEmpty();
        aan.Dagen.Where(d => d.Doordeweeks).Should().OnlyContain(d =>
            d.Datum > Vandaag && d.Datum.DayOfWeek >= DayOfWeek.Monday && d.Datum.DayOfWeek <= DayOfWeek.Thursday);
        aan.Dagen.Should().NotContain(d => d.Doordeweeks && d.Datum >= new DateOnly(2026, 11, 30) && d.Datum <= new DateOnly(2026, 12, 6));
        aan.Dagen.Should().BeInAscendingOrder(d => d.Datum);
        aan.Dagen.Where(d => d.Doordeweeks && d.Voorstelbaar).Should().OnlyContain(d => d.Knvb!.Akkoord.HasFlag(AkkoordNodig.Tegenstander));
    }

    [Fact]
    public void Ac33_ZonderKeuzeOfBijKnvbGeenDoordeweekseRijen()
    {
        var zonderKeuze = TeamRoosterBouwer.Bouw(Invoer(Programma(), doordeweeks: true));
        var knvb = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, regelset: new FakeRegelset { Wie = WieBeslist.Knvb }, doordeweeks: true));

        zonderKeuze.Dagen.Should().NotContain(d => d.Doordeweeks);
        knvb.Dagen.Should().NotContain(d => d.Doordeweeks);
    }

    [Fact]
    public void Kop_DekkingBijgewerktOpIsLaatsteGeslaagdeJob()
    {
        var jobs = new[] { Job(new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30), urenGeleden: 5), Job(new DateOnly(2026, 8, 1), new DateOnly(2027, 6, 30), geslaagd: false, urenGeleden: 1) };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), jobs));

        r.DekkingBijgewerktOpUtc.Should().Be(Nu.AddHours(-5));
        r.KalenderStatus.Should().Be(KalenderStatus.Ontbreekt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RijFase_VolgtDePeriodeVanDeDatum(bool metKeuze)
    {
        var perioden = new[]
        {
            new ProgrammaPeriode(1, new DateOnly(2026, 8, 29), new DateOnly(2026, 12, 31), null),
            new ProgrammaPeriode(2, new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30), null),
        };
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: metKeuze ? 11 : null,
            regelset: metKeuze ? new FakeRegelset() : null, kalender: Gecontroleerd(), perioden: perioden));

        Dag(r, Za1).Fase.Should().Be(1);
        Dag(r, Za2).Fase.Should().Be(1); // bezet
        Dag(r, new DateOnly(2026, 12, 26)).Fase.Should().Be(1);
        Dag(r, new DateOnly(2027, 1, 2)).Fase.Should().Be(2);
        Dag(r, new DateOnly(2027, 6, 26)).Fase.Should().Be(2);
    }

    [Fact]
    public void RijFase_ZonderPeriodenIsNull()
    {
        var r = TeamRoosterBouwer.Bouw(Invoer(Programma(), gekozen: 11, regelset: new FakeRegelset()));

        r.Dagen.Should().OnlyContain(d => d.Fase == null);
    }
}
