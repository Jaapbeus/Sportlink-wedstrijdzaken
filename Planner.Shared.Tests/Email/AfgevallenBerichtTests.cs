using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;
using Xunit;

namespace Planner.Shared.Tests.Email;

/// <summary>Wat er van een in fase 1 afgevallen bericht wordt opgeslagen (#2107).</summary>
public sealed class AfgevallenBerichtTests
{
    private sealed class Bericht : InkomendBerichtBasis;

    private static Bericht Maak(string onderwerp = "Vraag over zaterdag") => new()
    {
        MessageId = "m1", Afzender = "coach@allstars-fc.test", Onderwerp = onderwerp,
        OntvangstDatum = new DateTime(2026, 7, 1, 8, 0, 0, DateTimeKind.Utc)
    };

    [Theory]
    [InlineData(AfvalReden.AutomatischeAfzender, AutomatischeAfzenderHerkenning.Reden)]
    [InlineData(AfvalReden.UitgeslotenAdres, AfgevallenBericht.UitgeslotenAdresTekst)]
    public void ZonderClassificatie_AlleenDeVasteReden(AfvalReden reden, string tekst)
    {
        var resultaat = AfgevallenBericht.Van(Maak(), "c1", "De tekst", reden, null);

        resultaat.VerzoekType.Should().Be(reden.ToString());
        resultaat.ClassificatieJson.Should().BeNull();
        resultaat.Body.Should().Be("De tekst");
        var stap = resultaat.Trace.VoorOpslag().Stappen.Should().ContainSingle(s => s.Code == TraceCodes.Tak).Which;
        stap.Details["reden"].Should().Be(tekst);
        resultaat.Trace.Stappen.Should().NotContain(s => s.Code == TraceCodes.Classificatie);
    }

    [Fact]
    public void BuitenScope_BewaartDeClassificatie()
    {
        var classificatie = new BerichtClassificatie { Type = VerzoekType.BuitenScope, Samenvatting = "Reclame" };

        var resultaat = AfgevallenBericht.Van(Maak(), null, null, AfvalReden.BuitenScope, classificatie);

        resultaat.VerzoekType.Should().Be("BuitenScope");
        resultaat.ClassificatieJson.Should().Contain("Reclame");
        resultaat.Trace.Stappen.Select(s => s.Code).Should().Contain(new[] { TraceCodes.Classificatie, TraceCodes.Tak });
    }

    [Fact]
    public void TeLangeWaarden_WordenOpDeKolombreedteAfgekapt()
    {
        var resultaat = AfgevallenBericht.Van(Maak(new string('x', 900)), null, null, AfvalReden.UitgeslotenAdres, null);

        resultaat.Onderwerp.Should().HaveLength(500);
    }

    [Fact]
    public async Task VeiligeRegistratie_GeeftDeFoutNietDoor()
    {
        var act = () => AfgevallenRegistratie.VeiligAsync(
            () => throw new InvalidOperationException("database weg"), "m1", NullLogger.Instance);

        await act.Should().NotThrowAsync();
    }
}
