using System.Net;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Sync;
using Planner.Shared.Teamrooster;
using Xunit;

namespace Planner.Shared.Tests.Integrations.SportlinkClub;

public partial class SportlinkClubClientTests
{
    [Fact]
    public async Task TeamfaseDistrict_NieuwePoulesKomenVoorEenNieuwePogingEnHuidigeFaseVoorHistorie()
    {
        // Een 404 kost een echte aanvraag uit het quotum. De elfde en twaalfde poule moeten de volgende run aan bod komen.
        var pogingen = new List<string>();
        var store = new FakeSportlinkClubTokenStore(FictieveRefreshToken, SportlinkEndpointCore.RolWedstrijdzaken);
        using var http = MakeClient(request =>
        {
            if (request.RequestUri!.Host == "idm.sportlink.com") return JsonResponse(TokenResponse(FictieveAccessToken));
            pogingen.Add(request.RequestUri.Query);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var client = new SportlinkClubClient(http, store, NullLogger<SportlinkClubClient>.Instance, () => true);
        var nu = DateTimeOffset.UtcNow;
        var datum = DateOnly.FromDateTime(nu.UtcDateTime);
        var bronnen = TwaalfPoules(datum);
        var eerste = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], [], client, nu);
        Assert.Equal(10, pogingen.Count);
        Assert.Equal((10, 0, 2), (eerste.ClubGetAanvragen, eerste.PoulesUitCache, eerste.PoulesNaBudget));
        Assert.DoesNotContain("?PublicMatchId=M1", pogingen);
        Assert.DoesNotContain("?PublicMatchId=M2", pogingen);
        pogingen.Clear();
        var tweede = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], eerste.Districtscontroles, client, nu.AddDays(2));
        Assert.Equal(10, pogingen.Count);
        Assert.Equal(new[] { "?PublicMatchId=M1", "?PublicMatchId=M2" }, pogingen.Take(2).ToArray());
        Assert.All(tweede.Districtscontroles, c => Assert.Equal("onbekend", c.Status));
    }

    [Fact]
    public async Task TeamfaseDistrict_KostentellersTellenRetryEnEenUitgesteldePouleMaarEenmaal()
    {
        var aanvragen = 0;
        var store = new FakeSportlinkClubTokenStore(FictieveRefreshToken, SportlinkEndpointCore.RolWedstrijdzaken);
        using var http = MakeClient(request =>
        {
            if (request.RequestUri!.Host == "idm.sportlink.com") return JsonResponse(TokenResponse(FictieveAccessToken));
            return ++aanvragen == 1 ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : JsonResponse("""{"CompetitionData":{"OrganizingDistrictName":"KNVB district Oost"}}""");
        });
        var client = new SportlinkClubClient(http, store, NullLogger<SportlinkClubClient>.Instance, () => true);
        var nu = DateTimeOffset.UtcNow;
        var bronnen = TwaalfPoules(DateOnly.FromDateTime(nu.UtcDateTime));
        var gedeeld = bronnen[0] with { Bron = bronnen[0].Bron with { TeamId = 99, TeamCode = 99 } };
        var eerste = await TeamFaseSynchronisatie.VerwerkAsync([.. bronnen, gedeeld], [], [], client, nu);
        Assert.Equal(10, aanvragen);
        Assert.Equal((10, 0, 3), (eerste.ClubGetAanvragen, eerste.PoulesUitCache, eerste.PoulesNaBudget));

        var tweede = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], eerste.Districtscontroles, client, nu.AddMinutes(1));
        Assert.Equal((3, 9, 0), (tweede.ClubGetAanvragen, tweede.PoulesUitCache, tweede.PoulesNaBudget));
        var cache = eerste.Districtscontroles.Concat(tweede.Districtscontroles).ToList();
        var herhaling = await TeamFaseSynchronisatie.VerwerkAsync([.. bronnen, gedeeld], [], cache, client, nu.AddMinutes(2));
        Assert.Equal((0, 12, 0), (herhaling.ClubGetAanvragen, herhaling.PoulesUitCache, herhaling.PoulesNaBudget));
        Assert.Equal(13, aanvragen);
    }

    [Fact]
    public async Task TeamfaseDistrict_Oude429WachtMaximaalDertigDagenVoorEigenEnAnderePoule()
    {
        var ontvangen = DateTimeOffset.UtcNow;
        var bronnen = TwaalfPoules(DateOnly.FromDateTime(ontvangen.UtcDateTime)).Take(2).ToArray();
        var store = new FakeSportlinkClubTokenStore(FictieveRefreshToken, SportlinkEndpointCore.RolWedstrijdzaken);
        var entiteitGets = 0;
        using var http = MakeClient(request =>
        {
            if (request.RequestUri!.Host == "idm.sportlink.com") return JsonResponse(TokenResponse(FictieveAccessToken));
            if (++entiteitGets > 1) return JsonResponse("""{"CompetitionData":{"OrganizingDistrictName":"KNVB district Oost"}}""");
            return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            {
                Headers = { RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromDays(30)) }
            };
        });
        var client = new SportlinkClubClient(http, store, NullLogger<SportlinkClubClient>.Instance, () => true);
        var startSync = ontvangen.AddHours(-1);
        var eerste = await TeamFaseSynchronisatie.VerwerkAsync([bronnen[0]], [], [], client, startSync);
        var begrensd = Assert.Single(eerste.Districtscontroles);
        Assert.Equal("begrensd", begrensd.Status);
        Assert.InRange(begrensd.GecontroleerdOpUtc, ontvangen, DateTimeOffset.UtcNow);
        Assert.True(begrensd.OpnieuwVanafUtc > startSync.AddDays(30));
        var voorAfloop = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], [begrensd], client, startSync.AddDays(30).AddMinutes(1));
        Assert.Equal(0, voorAfloop.ClubGetAanvragen);
        var oud = begrensd with { GecontroleerdOpUtc = ontvangen, OpnieuwVanafUtc = DateTimeOffset.MaxValue };
        var deadline = ontvangen.AddDays(30);
        var wachten = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], [oud], client, deadline.AddSeconds(-1));
        Assert.Equal(0, wachten.ClubGetAanvragen);
        Assert.Empty(wachten.Districtscontroles);

        var hervat = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], [oud], client, deadline);
        Assert.Equal(2, hervat.ClubGetAanvragen);
        Assert.Equal(new long[] { 1, 2 }, hervat.Districtscontroles.Select(c => c.PouleCode).Order());
        Assert.All(hervat.Districtscontroles, c => Assert.Equal("bevestigd", c.Status));
    }

    private static List<TeamFaseWedstrijd> TwaalfPoules(DateOnly datum)
    {
        return Enumerable.Range(1, 12).Select(i =>
        {
            var fase = i < 3 ? 1 : 2;
            var bron = new TeamFaseBron(i,i,"2026/2027",i,$"0210 Onder 13 ({fase}e fase)","1e klasse","1",
                "Onder 13","Gemengd","VE","B","B",datum,datum,i,i);
            return new TeamFaseWedstrijd(bron,datum,"M"+i);
        }).ToList();
    }
}
