using AwesomeAssertions;
using Planner.Shared.Email;
using Xunit;

namespace Planner.Shared.Tests.Email;

/// <summary>#2112: een proefrun rekent vanaf de ontvangst van het bericht, zonder andere verwerkingen te raken.</summary>
public class NederlandseBedrijfsKlokPeilmomentTests
{
    private static readonly DateTimeOffset Ontvangst = new(2026, 11, 20, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public void RekenVanaf_GeldtTotOpruimen_InNederlandseTijd()
    {
        using (NederlandseBedrijfsKlok.RekenVanaf(Ontvangst))
        {
            NederlandseBedrijfsKlok.NuUtc().Should().Be(Ontvangst);
            NederlandseBedrijfsKlok.Vandaag().Should().Be(new DateOnly(2026, 11, 21));
        }

        NederlandseBedrijfsKlok.NuUtc().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task RekenVanaf_LektNietNaarEenGelijktijdigeVerwerking()
    {
        var gezet = new TaskCompletionSource();
        var gelezen = new TaskCompletionSource();

        async Task ProefrunAsync()
        {
            using var _ = NederlandseBedrijfsKlok.RekenVanaf(Ontvangst);
            gezet.SetResult();
            await gelezen.Task;
            NederlandseBedrijfsKlok.NuUtc().Should().Be(Ontvangst, "het peilmoment blijft over een await heen staan");
        }

        var proefrun = ProefrunAsync();
        await gezet.Task;
        NederlandseBedrijfsKlok.NuUtc().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        gelezen.SetResult();
        await proefrun;
    }

    [Fact]
    public void DoordeweeksVerzoek_RekentVanafDeOntvangst()
    {
        using var _ = NederlandseBedrijfsKlok.RekenVanaf(new DateTimeOffset(2026, 11, 20, 9, 0, 0, TimeSpan.Zero));

        var datums = BerichtDatumHeuristiek.ExpandDoordeweeksDatums([], "Oefenwedstrijd", "Kan het volgende week doordeweeks?");

        datums.Should().Equal("2026-11-23", "2026-11-24", "2026-11-25", "2026-11-26");
    }
}
