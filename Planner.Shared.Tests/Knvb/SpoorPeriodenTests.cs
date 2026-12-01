using AwesomeAssertions;
using Planner.Shared.Knvb;
using Xunit;
using static Planner.Shared.Tests.KnvbRegels.KnvbTestData;

namespace Planner.Shared.Tests.KnvbRegels;

public class SpoorPeriodenTests
{
    /// <summary>Fase 1: 19 sep t/m 3 okt, inhaal 10 okt (zonder fase); fase 2 start 17 okt; inhaal-of-beker 14 nov.</summary>
    internal static SpoorKalender MetFasen(string spoor = "junioren-b") => new(
        "2026/2027", "regio", spoor, KalenderStatus.Gecontroleerd, D("2026-09-19"), "test",
        [
            new(D("2026-09-19"), KalenderDagtype.Competitie, 1),
            new(D("2026-09-26"), KalenderDagtype.Competitie, 1),
            new(D("2026-10-03"), KalenderDagtype.Competitie, 1),
            new(D("2026-10-10"), KalenderDagtype.Inhaal, null),
            new(D("2026-10-17"), KalenderDagtype.Competitie, 2),
            new(D("2026-10-24"), KalenderDagtype.Competitie, 2),
            new(D("2026-11-14"), KalenderDagtype.InhaalOfBeker, null)
        ]);

    [Fact]
    public void Bepaal_MetFasen_GeeftEenPeriodePerFase()
    {
        var perioden = SpoorPerioden.Bepaal(MetFasen(), D("2026-08-01"), D("2027-06-20"));

        perioden.Should().HaveCount(2);
        perioden[0].Should().Be(new ProgrammaPeriode(1, D("2026-09-19"), D("2026-10-16"), D("2026-10-10")));
        perioden[1].Should().Be(new ProgrammaPeriode(2, D("2026-10-17"), D("2027-06-20"), D("2026-11-14")));
    }

    [Fact]
    public void Bepaal_InhaalweekendNaFaseHoortBijDeEerdereFase()
    {
        var perioden = SpoorPerioden.Bepaal(MetFasen(), D("2026-08-01"), D("2027-06-20"));

        perioden[0].TotEnMet.Should().Be(D("2026-10-16"));
        perioden[0].EersteInhaalNaFase.Should().Be(D("2026-10-10"));
    }

    [Fact]
    public void Bepaal_FaseZonderInhaal_HeeftGeenEersteInhaal()
    {
        var kalender = MetFasen() with { Dagen = MetFasen().Dagen.Where(d => d.Dagtype != KalenderDagtype.Inhaal).ToList() };

        SpoorPerioden.Bepaal(kalender, D("2026-08-01"), D("2027-06-20"))[0].EersteInhaalNaFase.Should().BeNull();
    }

    [Fact]
    public void Bepaal_ZonderFasen_GeeftEenPeriodeBegrensdDoorHetSeizoen()
    {
        var perioden = SpoorPerioden.Bepaal(Kalender(), D("2026-10-01"), D("2027-05-01"));

        perioden.Should().ContainSingle();
        perioden[0].Fase.Should().BeNull();
        perioden[0].Van.Should().Be(D("2026-10-01"));
        perioden[0].TotEnMet.Should().Be(D("2027-05-01"));
    }

    [Fact]
    public void Bepaal_LegeKalender_GeeftGeenPerioden()
        => SpoorPerioden.Bepaal(Kalender() with { Dagen = [] }, D("2026-08-01"), D("2027-06-20")).Should().BeEmpty();
}
