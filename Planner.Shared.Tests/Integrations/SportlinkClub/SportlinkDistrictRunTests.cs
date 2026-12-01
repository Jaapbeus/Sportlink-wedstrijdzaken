using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared.Integrations.SportlinkClub;
using Xunit;

namespace Planner.Shared.Tests.Integrations.SportlinkClub;

public partial class SportlinkClubClientTests
{
    private static readonly DateOnly DistrictTestDatum = new(2026, 9, 12);

    [Fact]
    public async Task DistrictRun_GebruiktEenduidigDagnummerEnVraagtDagMaarEenKeerOp()
    {
        var requests = new List<string>();
        var run = DistrictRun(request =>
        {
            var entity = request.Headers.GetValues("X-Navajo-Entity").Single();
            requests.Add(entity);
            if (entity.EndsWith("MatchProgramOverview", StringComparison.Ordinal))
            {
                Assert.Equal("?DateFrom=2026-09-12&DateTo=2026-09-12", request.RequestUri!.Query);
                return JsonResponse("""{"Matches":[{"ExternalMatchId":42,"PublicMatchId":"M8"},{"ExternalMatchId":43,"PublicMatchId":"M9"},{"ExternalMatchId":43,"PublicMatchId":"M10"}]}""");
            }
            Assert.Equal("competition/match/MatchCompetitionData", entity);
            Assert.Equal("?PublicMatchId=M8", request.RequestUri!.Query);
            return JsonResponse("""{"CompetitionData":{"OrganizingDistrictName":"KNVB district West I"}}""");
        });

        var match = await run.ControleerAsync(42, DistrictTestDatum, null);
        var dubbel = await run.ControleerAsync(43, DistrictTestDatum, null);

        Assert.Equal("bevestigd", match.Status);
        Assert.Equal("KNVB district West I", match.District);
        Assert.Equal("M8", match.PublicMatchId);
        Assert.Equal("onbekend", dubbel.Status);
        Assert.Null(dubbel.District);
        Assert.Equal(2, requests.Count);
        Assert.Equal(2, run.Aanvragen);
    }

    [Theory]
    [InlineData("259200", 3)]
    [InlineData("Sun, 04 Jan 2026 12:00:00 GMT", 3)]
    [InlineData("2592000", 30)]
    [InlineData("Sat, 31 Jan 2026 12:00:00 GMT", 30)]
    [InlineData("2147483647", 30)]
    [InlineData("Fri, 31 Dec 9999 23:59:59 GMT", 30)]
    [InlineData(null, 1)]
    [InlineData("geen tijdstip", 1)]
    [InlineData("Wed, 31 Dec 2025 12:00:00 GMT", 1)]
    public void DistrictRetryAfter_BepaaltDeDeadlineVanafOntvangst(string? header, int dagen)
    {
        var ontvangen = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        using var antwoord = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (header is not null) antwoord.Headers.TryAddWithoutValidation("Retry-After", header);
        Assert.Equal(ontvangen.AddDays(dagen), SportlinkClubHttp.LeesRetryAfterUtc(antwoord, ontvangen));
    }

    [Fact]
    public void DistrictRetryAfter_BegrenstDeDuurVoorDeDatumoptelling()
    {
        var ontvangen = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.Equal(ontvangen.AddDays(30), SportlinkClubHttp.BegrensRetryAfterUtc(ontvangen, TimeSpan.MaxValue));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DistrictRun_Respecteert429ZowelBijOntdekkingAlsDetail(bool uitCache)
    {
        var tot = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).AddDays(3);
        var run = DistrictRun(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests)
        {
            Headers = { RetryAfter = new RetryConditionHeaderValue(tot) }
        });

        var begrensd = await run.ControleerAsync(1, DistrictTestDatum, uitCache ? "M1" : null);
        var volgende = await run.ControleerAsync(2, DistrictTestDatum, "M2");

        Assert.Equal("begrensd", begrensd.Status);
        Assert.Equal(tot, begrensd.OpnieuwVanafUtc);
        Assert.Equal(begrensd, volgende);
        Assert.Equal(1, run.Aanvragen);
    }

    [Fact]
    public async Task DistrictRun_Telt401HerhalingMeeEnStoptOpTien()
    {
        var aanvragen = 0;
        var run = DistrictRun(_ => ++aanvragen == 10 ? new(HttpStatusCode.Unauthorized) :
            JsonResponse("""{"CompetitionData":{"OrganizingDistrictName":"KNVB district Oost"}}"""));
        for (var i = 0; i < 9; i++)
            Assert.Equal("bevestigd", (await run.ControleerAsync(1, DistrictTestDatum, "M1")).Status);

        Assert.Equal("budget", (await run.ControleerAsync(2, DistrictTestDatum, "M2")).Status);
        Assert.Equal("budget", (await run.ControleerAsync(3, DistrictTestDatum, null)).Status);
        Assert.Equal(10, aanvragen);
        Assert.Equal(10, run.Aanvragen);
    }

    [Fact]
    public async Task DistrictRun_NeemtAlleenOrganiserendDistrictUitCompetitieDataOver()
    {
        var run = DistrictRun(_ => JsonResponse("""{"Region":"82","OrganizingDistrictName":"Oost","CompetitionData":{}}"""));
        var result = await run.ControleerAsync(42, DistrictTestDatum, "M8");
        Assert.Equal("onbekend", result.Status);
        Assert.Null(result.District);
    }

    private static SportlinkDistrictRun DistrictRun(Func<HttpRequestMessage, HttpResponseMessage> antwoord)
    {
        var store = new FakeSportlinkClubTokenStore(FictieveRefreshToken, SportlinkEndpointCore.RolWedstrijdzaken);
        var http = MakeClient(request => request.RequestUri!.Host == "idm.sportlink.com"
            ? JsonResponse(TokenResponse(FictieveAccessToken))
            : antwoord(request));
        return new(new SportlinkClubClient(http, store, NullLogger<SportlinkClubClient>.Instance, () => true));
    }
}
