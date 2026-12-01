using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Planner.Endpoints.Sportlink;
using Planner.Shared.Planning;
using Xunit;

namespace Planner.Endpoints.Tests.Sportlink;

public sealed class PlanningMutatieCoreTests
{
    [Theory]
    [InlineData("", true, false, 204)]
    [InlineData("?planningDatum=ongeldig", false, false, 400)]
    [InlineData("?planningDatum=", false, false, 400)]
    [InlineData("?planningDatum=2026-12-05&planningDatum=2026-12-06", false, false, 400)]
    [InlineData("?planningDatum=2026-12-05", false, true, 409)]
    [InlineData("?planningDatum=2026-12-05", true, true, 204)]
    public async Task VerwerkAsync_ControleertPlanningVoorDeSchrijfactie(
        string query, bool bereikbaar, bool verwachtRaadpleging, int verwachtStatus)
    {
        var request = new DefaultHttpContext().Request;
        request.QueryString = new QueryString(query);
        var geraadpleegd = false;
        var gewijzigd = false;

        var result = await PlanningMutatieCore.VerwerkAsync(request, datum =>
        {
            Assert.Equal(new DateOnly(2026, 12, 5), datum);
            geraadpleegd = true;
            return Task.FromResult(bereikbaar
                ? SportlinkVeldplannerStatus.Ok(DateTime.UnixEpoch)
                : SportlinkVeldplannerStatus.Terugval(SportlinkVeldplannerStatus.RedenNetwerkFout));
        }, () =>
        {
            Assert.Equal(verwachtRaadpleging, geraadpleegd);
            gewijzigd = true;
            return Task.FromResult<IActionResult>(new NoContentResult());
        });

        Assert.Equal(verwachtStatus, Assert.IsAssignableFrom<Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult>(result).StatusCode);
        Assert.Equal(verwachtRaadpleging, geraadpleegd);
        Assert.Equal(verwachtStatus == 204, gewijzigd);
    }

    [Theory]
    [InlineData(PlanningUitval.Democlub)]
    [InlineData(PlanningUitval.ExtensieUit)]
    [InlineData(PlanningUitval.EgressGeblokkeerd)]
    [InlineData(PlanningUitval.GeenAccommodatie)]
    [InlineData(PlanningUitval.ClientNietGeconfigureerd)]
    public async Task Configuratiestatus_LaatBestaandeMutatierouteDeEigenRegelsToepassen(string reden)
    {
        var request = new DefaultHttpContext().Request;
        request.QueryString = new QueryString("?planningDatum=2026-12-05");
        var bestaandResultaat = new ConflictObjectResult(new { error = "Bestaande melding." });
        var result = await PlanningMutatieCore.VerwerkAsync(request,
            _ => Task.FromResult(SportlinkVeldplannerStatus.Terugval(reden)),
            () => Task.FromResult<IActionResult>(bestaandResultaat));
        Assert.Same(bestaandResultaat, result);
    }
}
