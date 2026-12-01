using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using BlazorAdmin.Models;
using BlazorAdmin.Services;
using BlazorAdmin.Shared;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace BlazorAdmin.Tests;

public class PlanningVeldMutatieTests
{
    [Theory]
    [InlineData(true, false, false, 1)]
    [InlineData(false, false, false, 0)]
    [InlineData(true, true, false, 0)]
    [InlineData(true, false, true, 0)]
    public async Task AlleenEchteGeslaagdeVeldwijziging_VraagtPlanningTeVerversen(bool success, bool dryRun, bool forced, int verwacht)
    {
        var uitkomst = new SportlinkMutatieResultaatDto { IsSuccess = success, IsDryRun = dryRun, IsForcedDryRun = forced };
        var api = new SportlinkApiClient(new AdminApiTransport(new HttpClient(new Handler(uitkomst))
            { BaseAddress = new Uri("https://allstars-fc.test/") }));
        var panel = new SportlinkMatchPanel();
        typeof(SportlinkMatchPanel).GetProperty("Api", BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(panel, api);
        var verversingen = 0;
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            [nameof(SportlinkMatchPanel.OnVeldGewijzigd)] = EventCallback.Factory.Create(new object(), () => verversingen++),
        });
        parameters.SetParameterProperties(panel);
        await (Task)typeof(SportlinkMatchPanel).GetMethod("SaveFieldAsync", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(panel, null)!;
        Assert.Equal(verwacht, verversingen);
    }

    [Fact]
    public async Task GeweigerdePlanningMutatie_VraagtOmEenVernieuwdeStand()
    {
        using var http = new HttpClient(new PlanningContextHandler()) { BaseAddress = new Uri("https://allstars-fc.test/") };
        var api = new SportlinkApiClient(new AdminApiTransport(http));
        var hercontroles = 0;
        var terugmelding = EventCallback.Factory.Create(new object(), () => hercontroles++);
        var result = await SportlinkActieStatus.ControleerPlanningAsync(
            api.PutSportlinkFieldAsync("1", "veld", "heel", null, planningDatum: "2026-12-05"), terugmelding);

        Assert.Equal("PlanningNietActueel", result.Code);
        Assert.Equal(1, hercontroles);
    }

    [Fact]
    public async Task AllePlanningMutaties_SturenDeDagMee()
    {
        const string dag = "2026-12-05";
        using var http = new HttpClient(new PlanningContextHandler()) { BaseAddress = new Uri("https://allstars-fc.test/") };
        var api = new SportlinkApiClient(new AdminApiTransport(http));

        Assert.Equal(409, (await api.PutSportlinkDressingRoomsAsync("1", "a", "b", "c", dag)).StatusCode);
        Assert.Equal(409, (await api.PutSportlinkFieldAsync("1", "veld", "heel", null, dag)).StatusCode);
        Assert.Equal(409, (await api.PutSportlinkOfficialsAsync("1", [], dag)).StatusCode);
        Assert.Equal(409, (await api.PutSportlinkMatchChangeRequestAsync("1", null, null, null, "toelichting", dag)).StatusCode);
        Assert.Equal(409, (await api.PutSportlinkAuditNotitieAsync(1, "notitie", dag)).StatusCode);
        Assert.Equal(409, (await api.PostOefenwedstrijdAsync(new DateTime(2026, 12, 5), 60, "Team A", false,
            "Team B", null, null, planningDatum: dag)).StatusCode);
        Assert.Equal(409, (await api.DeleteOefenwedstrijdAsync("fixture", dag)).StatusCode);
    }

    private sealed class PlanningContextHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal("?planningDatum=2026-12-05", request.RequestUri?.Query);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Conflict)
            {
                Content = JsonContent.Create(new { error = "Uitval.", code = "PlanningNietActueel" })
            });
        }
    }

    private sealed class Handler(SportlinkMutatieResultaatDto uitkomst) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(uitkomst) });
    }
}
