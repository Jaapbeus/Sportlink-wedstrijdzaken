using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Primitives;
using Planner.Endpoints.Admin;
using Planner.Shared.Email.Trace;
using Xunit;

namespace Planner.Endpoints.Tests.Admin;

public sealed class EmailLogEndpointCoreTests
{
    [Fact]
    public void VertaalDetail_ZonderRij_Is404()
        => Assert.IsType<NotFoundObjectResult>(EmailLogEndpointCore.VertaalDetail(null, null));

    [Fact]
    public void VertaalDetail_VoegtDeTraceToeAanDeRij()
    {
        var rij = new Dictionary<string, object?> { ["Id"] = 3 };

        var resultaat = Assert.IsType<OkObjectResult>(EmailLogEndpointCore.VertaalDetail(rij, null));

        Assert.Same(rij, resultaat.Value);
        Assert.True(rij.ContainsKey("Trace"));
    }

    [Fact]
    public async Task OutlookLink_GeeftAlleenEenHttpsLink()
    {
        var resultaat = await EmailLogEndpointCore.OutlookLinkAsync(
            "m1", _ => Task.FromResult<string?>("https://outlook.example.test/mail/1"), NullLogger.Instance);

        var ok = Assert.IsType<OkObjectResult>(resultaat);
        Assert.Contains("https://outlook.example.test/mail/1", System.Text.Json.JsonSerializer.Serialize(ok.Value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/relatief/pad")]
    [InlineData("http://outlook.example.test/mail/1")]
    [InlineData("javascript:alert(1)")]
    public async Task OutlookLink_OnbruikbareLink_Is404(string? link)
    {
        var resultaat = await EmailLogEndpointCore.OutlookLinkAsync("m1", _ => Task.FromResult(link), NullLogger.Instance);

        var nietGevonden = Assert.IsType<NotFoundObjectResult>(resultaat);
        Assert.Contains("verplaatst of verwijderd", Melding(nietGevonden));
    }

    [Fact]
    public async Task OutlookLink_GraphFout_Is404_EnLogtGeenFoutmelding()
    {
        var log = new VangLogger();

        var resultaat = await EmailLogEndpointCore.OutlookLinkAsync(
            "m1", _ => throw new InvalidOperationException("trainer@voorbeeld.nl"), log);

        Assert.IsType<NotFoundObjectResult>(resultaat);
        var regel = Assert.Single(log.Regels);
        Assert.Contains(nameof(InvalidOperationException), regel);
        Assert.DoesNotContain("voorbeeld", regel);
    }

    [Fact]
    public async Task OutlookLink_ZonderRijOfZonderGraph_Is404MetEigenUitleg()
    {
        var zonderRij = Assert.IsType<NotFoundObjectResult>(
            await EmailLogEndpointCore.OutlookLinkAsync(null, null, NullLogger.Instance));
        var zonderGraph = Assert.IsType<NotFoundObjectResult>(
            await EmailLogEndpointCore.OutlookLinkAsync("m1", null, NullLogger.Instance));

        Assert.Contains("niet (meer)", Melding(zonderRij));
        Assert.Contains("mailboxkoppeling", Melding(zonderGraph));
    }

    private static string Melding(ObjectResult resultaat)
        => (string)resultaat.Value!.GetType().GetProperty("error")!.GetValue(resultaat.Value)!;

    private sealed class VangLogger : ILogger
    {
        public List<string> Regels { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Regels.Add(formatter(state, exception) + (exception is null ? "" : exception.ToString()));
    }

    [Fact]
    public void LeesFilter_DateOnly_PreservesUtcCalendarDaySemantics()
    {
        var query = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["vanaf"] = "2026-11-09",
            ["tot"] = "2026-11-09"
        });
        var filter = EmailLogEndpointCore.LeesFilter(query);
        Assert.Equal(new DateTime(2026, 11, 9, 0, 0, 0, DateTimeKind.Utc), filter.Vanaf);
        Assert.Equal(new DateTime(2026, 11, 10, 0, 0, 0, DateTimeKind.Utc), filter.Tot);
    }

    [Fact]
    public void LeesFilter_Timestamp_PreservesExactUtcBoundary()
    {
        var query = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["vanaf"] = "2026-11-09T15:04:05+01:00"
        });
        var filter = EmailLogEndpointCore.LeesFilter(query);
        Assert.Equal(new DateTime(2026, 11, 9, 14, 4, 5, DateTimeKind.Utc), filter.Vanaf);
    }

    [Theory]
    [InlineData("2026-11-09T00:00:00Z", 9, 0, 0)]
    [InlineData("2026-11-09 15:04", 9, 15, 4)]
    public void LeesFilter_TotMetTijd_IsExacteExclusieveGrens(string waarde, int dag, int uur, int minuut)
    {
        var query = new QueryCollection(new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
        {
            ["tot"] = waarde
        });
        var filter = EmailLogEndpointCore.LeesFilter(query);
        Assert.Equal(new DateTime(2026, 11, dag, uur, minuut, 0, DateTimeKind.Utc), filter.Tot);
    }

    [Fact]
    public async Task DetailAsync_ZonderRij_HaaltGeenTraceOp()
    {
        var traceGevraagd = false;

        var resultaat = await EmailLogEndpointCore.DetailAsync(
            () => Task.FromResult<Dictionary<string, object?>?>(null),
            () => { traceGevraagd = true; return Task.FromResult<EmailTraceAntwoord?>(null); });

        Assert.IsType<NotFoundObjectResult>(resultaat);
        Assert.False(traceGevraagd);
    }

    [Fact]
    public async Task LijstAsync_GeeftHetFilterDoorEnTeltDeRegels()
    {
        var query = new QueryCollection(new Dictionary<string, StringValues> { ["limit"] = "5", ["status"] = "Review" });
        EmailLogEndpointCore.Filter? gezien = null;

        var resultaat = await EmailLogEndpointCore.LijstAsync(query,
            f => { gezien = f; return Task.FromResult(new List<Dictionary<string, object?>> { new() }); },
            _ => Task.FromResult(new Dictionary<string, int> { ["Review"] = 7 }));

        Assert.IsType<OkObjectResult>(resultaat);
        Assert.Equal((5, "Review"), (gezien!.Limit, gezien.Status));
    }
}
