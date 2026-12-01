using BlazorAdmin.Models;
using BlazorAdmin.Pages;
using BlazorAdmin.Services;
using Xunit;

namespace BlazorAdmin.Tests;

public sealed partial class ClubBoundLoadRaceMeerPaginasTests
{
    [Fact]
    public async Task Planning_BewaartGeslaagdeStandPerClubEnDagEnOntdooitNaHerstel()
    {
        var (club, _, transport) = await CreateContextAsync();
        var page = new Planning();
        Set(page, "ClubSelector", club);
        Set(page, "PlanningApi", new PlanningApiClient(transport));
        var dag = new DateTime(2026, 12, 5);
        var geslaagd = true;
        string? team = "Team A";
        using var cache = new PlanningVoorlaadCache((_, _) => Task.FromResult(geslaagd ? VeldbezettingOk(team) : VeldbezettingUitval()),
            haalVooraf: (_, _) => Task.FromResult(VeldbezettingUitval()));
        SetField(page, "_voorladen", cache);
        SetField(page, "_datumDt", dag);

        await CallAsync(page, "LoadVeldbezettingAsync");
        geslaagd = false;
        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.True(Get<bool>(page, "_bevroren"));
        Assert.Equal("Team A", Get<List<VeldbezettingItemDto>>(page, "_veldbezetting").Single().TeamNaam);

        SetField(page, "_datumDt", dag.AddDays(1));
        await CallAsync(page, "OnDatumChanged");
        Assert.True(Get<bool>(page, "_bevroren"));
        Assert.Empty(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));

        SetField(page, "_datumDt", dag);
        await club.SelectClubAsync("B", "Club B");
        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.Empty(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));

        await club.SelectClubAsync("A", "Club A");
        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.Equal("Team A", Get<List<VeldbezettingItemDto>>(page, "_veldbezetting").Single().TeamNaam);

        team = null;
        geslaagd = true;
        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.False(Get<bool>(page, "_bevroren"));
        Assert.Empty(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));
    }

    [Fact]
    public async Task Planning_LateGeslaagdeDagHeftUitvalOpAndereDatumNietOp()
    {
        var (club, _, transport) = await CreateContextAsync();
        var page = new Planning();
        Set(page, "ClubSelector", club);
        Set(page, "PlanningApi", new PlanningApiClient(transport));
        var dag = new DateTime(2026, 12, 5);
        var laatAntwoord = new TaskCompletionSource<ApiResult<VeldbezettingAntwoordDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cache = new PlanningVoorlaadCache((datum, _) =>
            datum == "2026-12-05" ? laatAntwoord.Task : Task.FromResult(VeldbezettingUitval()));
        SetField(page, "_voorladen", cache);
        SetField(page, "_datumDt", dag);

        var oud = CallAsync(page, "OnDatumChanged");
        SetField(page, "_datumDt", dag.AddDays(1));
        await CallAsync(page, "OnDatumChanged");
        laatAntwoord.SetResult(VeldbezettingOk("Team A"));
        await oud;

        Assert.True(Get<bool>(page, "_bevroren"));
        Assert.Empty(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));
    }

    [Fact]
    public async Task Planning_BehoudtDeBestaandeWeergaveTijdensVerversenVanEenConfiguratiestatus()
    {
        var (club, _, transport) = await CreateContextAsync();
        var page = new Planning();
        Set(page, "ClubSelector", club);
        Set(page, "PlanningApi", new PlanningApiClient(transport));
        var antwoord = ApiResult<VeldbezettingAntwoordDto>.Ok(new()
        {
            Sportlink = new() { Reden = "GeenAccommodatie" },
            Wedstrijden = [new() { TeamNaam = "Team A" }]
        });
        var volgende = new TaskCompletionSource<ApiResult<VeldbezettingAntwoordDto>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var aanvragen = 0;
        using var cache = new PlanningVoorlaadCache((_, _) => aanvragen++ == 0 ? Task.FromResult(antwoord) : volgende.Task);
        SetField(page, "_voorladen", cache);

        await CallAsync(page, "LoadVeldbezettingAsync");
        var verversen = CallAsync(page, "LoadVeldbezettingAsync");
        Assert.Equal("Team A", Get<List<VeldbezettingItemDto>>(page, "_veldbezetting").Single().TeamNaam);
        Assert.True(Get<bool>(page, "_veldbezettingVernieuwen"));

        volgende.SetResult(antwoord);
        await verversen;
        Assert.False(Get<bool>(page, "_bevroren"));
    }

    [Theory]
    [InlineData(401)]
    [InlineData(403)]
    public async Task Planning_VerwijdertClubkopieBijGeweigerdeToegang(int status)
    {
        var (club, _, transport) = await CreateContextAsync();
        var page = new Planning();
        Set(page, "ClubSelector", club);
        Set(page, "PlanningApi", new PlanningApiClient(transport));
        var antwoord = VeldbezettingOk("Team A");
        using var cache = new PlanningVoorlaadCache((_, _) => Task.FromResult(antwoord),
            haalVooraf: (_, _) => Task.FromResult(VeldbezettingUitval()));
        SetField(page, "_voorladen", cache);

        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.Single(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));

        antwoord = ApiResult<VeldbezettingAntwoordDto>.Fail("Toegang geweigerd.", status);
        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.Empty(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));

        antwoord = VeldbezettingUitval();
        await CallAsync(page, "LoadVeldbezettingAsync");
        Assert.Empty(Get<List<VeldbezettingItemDto>>(page, "_veldbezetting"));
    }

    private static ApiResult<VeldbezettingAntwoordDto> VeldbezettingOk(string? team)
        => ApiResult<VeldbezettingAntwoordDto>.Ok(new()
        {
            Sportlink = new() { Geraadpleegd = true, GeraadpleegdOpUtc = new DateTime(2026, 12, 5, 9, 0, 0, DateTimeKind.Utc) },
            Wedstrijden = team is null ? [] : [new() { TeamNaam = team }]
        });

    private static ApiResult<VeldbezettingAntwoordDto> VeldbezettingUitval()
        => ApiResult<VeldbezettingAntwoordDto>.Ok(new()
        {
            Sportlink = new() { Reden = "NetwerkFout" },
            Wedstrijden = [new() { TeamNaam = "Vervangende regel" }]
        });
}
