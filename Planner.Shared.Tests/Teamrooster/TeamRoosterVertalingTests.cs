using AwesomeAssertions;
using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.Teamrooster;

/// <summary>De vertaalhulpen die beide databasetiers delen (#2032).</summary>
public class TeamRoosterVertalingTests
{
    [Theory]
    [InlineData("Afgelast", WedstrijdStatus.Afgelast)]
    [InlineData("AFGELAST", WedstrijdStatus.Afgelast)]
    [InlineData("  afgelast ", WedstrijdStatus.Afgelast)]
    [InlineData("Gestaakt", WedstrijdStatus.Gestaakt)]
    [InlineData("gestaakt", WedstrijdStatus.Gestaakt)]
    [InlineData("Uitgespeeld", WedstrijdStatus.Gespeeld)]
    [InlineData(" UITGESPEELD", WedstrijdStatus.Gespeeld)]
    [InlineData("Te spelen", WedstrijdStatus.Gepland)]
    [InlineData("", WedstrijdStatus.Gepland)]
    [InlineData(null, WedstrijdStatus.Gepland)]
    [InlineData("iets onbekends", WedstrijdStatus.Gepland)]
    public void Status(string? tekst, WedstrijdStatus verwacht) =>
        SportlinkWedstrijdVertaling.Status(tekst).Should().Be(verwacht);

    [Theory]
    [InlineData("Oefenwedstrijd", WedstrijdSoort.Oefenwedstrijd)]
    [InlineData("OEFEN", WedstrijdSoort.Oefenwedstrijd)]
    [InlineData("beker", WedstrijdSoort.Beker)]
    [InlineData("Bekerwedstrijd", WedstrijdSoort.Beker)]
    [InlineData("regulier", WedstrijdSoort.Competitie)]
    [InlineData("Toernooi", WedstrijdSoort.Competitie)]
    [InlineData("", WedstrijdSoort.Competitie)]
    [InlineData("  ", WedstrijdSoort.Competitie)]
    [InlineData(null, WedstrijdSoort.Competitie)]
    public void Soort(string? tekst, WedstrijdSoort verwacht) =>
        SportlinkWedstrijdVertaling.Soort(tekst).Should().Be(verwacht);

    [Theory]
    [InlineData("zaterdag", DayOfWeek.Saturday)]
    [InlineData("zondag", DayOfWeek.Sunday)]
    public void Speeldag_TekstEnDagZijnWederzijds(string tekst, DayOfWeek dag)
    {
        SpeeldagInstelling.IsGeldig(tekst).Should().BeTrue();
        SpeeldagInstelling.NaarDag(tekst).Should().Be(dag);
        SpeeldagInstelling.NaarTekst(dag).Should().Be(tekst);
    }

    [Theory]
    [InlineData("Zaterdag")]
    [InlineData("maandag")]
    [InlineData("")]
    [InlineData(null)]
    public void Speeldag_OngeldigeTekst(string? tekst)
    {
        SpeeldagInstelling.IsGeldig(tekst).Should().BeFalse();
        SpeeldagInstelling.NaarDag(tekst).Should().BeNull();
    }

    [Fact]
    public void Speeldag_AndereWeekdagBestaatNiet() =>
        FluentActions.Invoking(() => SpeeldagInstelling.NaarTekst(DayOfWeek.Monday)).Should().Throw<ArgumentOutOfRangeException>();

    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero); // 13:00 Nederlandse tijd
    private static readonly DateTimeOffset Klaar = Start.AddMinutes(10);

    [Fact]
    public void DekkingJob_BereikIsDeVolleDagenVanDeVensters()
    {
        // Vensters van 8 dagen vanaf start + 7·w voor w = -1..2: van 23 nov 13:00 t/m 22 dec 13:00.
        var job = DekkingJobVertaling.Van(Start, Klaar, -1, 2, "succeeded");

        job.BereikVan.Should().Be(new DateOnly(2026, 11, 24), "de dag van het beginmoment is maar deels opgehaald");
        job.BereikTotEnMet.Should().Be(new DateOnly(2026, 12, 21), "de dag van het eindmoment is maar deels opgehaald");
        job.Geslaagd.Should().BeTrue();
        job.AfgerondOpUtc.Should().Be(Klaar);
    }

    [Fact]
    public void DekkingJob_EenEnkeleWeekDektAchtDagen()
    {
        var job = DekkingJobVertaling.Van(Start, Klaar, 0, 0, "succeeded");

        job.BereikVan.Should().Be(new DateOnly(2026, 12, 1));
        job.BereikTotEnMet.Should().Be(new DateOnly(2026, 12, 7));
    }

    [Fact]
    public void DekkingJob_GebruiktNederlandseKalenderdagen()
    {
        // 23:30 UTC op 30 nov is al 1 dec 00:30 in Nederland.
        var laat = new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero);

        var job = DekkingJobVertaling.Van(laat, laat.AddMinutes(5), 0, 0, "succeeded");

        job.BereikVan.Should().Be(new DateOnly(2026, 12, 2));
    }

    [Fact]
    public void DekkingJob_VensterlengteIsInstelbaar()
    {
        var job = DekkingJobVertaling.Van(Start, Klaar, 0, 0, "succeeded", vensterDagen: 15);

        job.BereikTotEnMet.Should().Be(new DateOnly(2026, 12, 14));
    }

    [Theory]
    [InlineData("succeeded", true)]
    [InlineData("Succeeded", true)]
    [InlineData(" succeeded ", true)]
    [InlineData("partial", false)]
    [InlineData("failed", false)]
    [InlineData("running", false)]
    [InlineData("pending", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void DekkingJob_AlleenSucceededTelt(string? status, bool geslaagd) =>
        DekkingJobVertaling.Van(Start, Klaar, 0, 1, status).Geslaagd.Should().Be(geslaagd);

    [Fact]
    public void DekkingJob_DeelsMislukteJobDektNiets()
    {
        var job = DekkingJobVertaling.Van(Start, Klaar, -1, 2, "partial");

        DekkingRegel.Beoordeel([job], new DateOnly(2026, 12, 5), Klaar.AddHours(1), TimeSpan.FromHours(48)).Gedekt.Should().BeFalse();
    }

    [Fact]
    public void DekkingJob_GeslaagdeJobDektEenDatumBinnenHetBereik()
    {
        var job = DekkingJobVertaling.Van(Start, Klaar, -1, 2, "succeeded");

        DekkingRegel.Beoordeel([job], new DateOnly(2026, 12, 5), Klaar.AddHours(1), TimeSpan.FromHours(48)).Gedekt.Should().BeTrue();
        DekkingRegel.Beoordeel([job], new DateOnly(2026, 12, 22), Klaar.AddHours(1), TimeSpan.FromHours(48)).Gedekt.Should().BeFalse();
    }
}
