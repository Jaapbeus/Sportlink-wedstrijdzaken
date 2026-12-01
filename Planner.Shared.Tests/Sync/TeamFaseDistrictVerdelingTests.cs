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
        var bronnen = Enumerable.Range(1, 12).Select(i =>
        {
            var fase = i<3 ? 1 : 2;
            var bron = new TeamFaseBron(i,i,"2026/2027",i,$"0210 Onder 13 ({fase}e fase)","1e klasse","1",
                "Onder 13","Gemengd","VE","B","B",datum,datum,i,i);
            return new TeamFaseWedstrijd(bron,datum,"M"+i);
        }).ToList();
        var eerste = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], [], client, nu);
        Assert.Equal(10, pogingen.Count);
        Assert.DoesNotContain("?PublicMatchId=M1", pogingen);
        Assert.DoesNotContain("?PublicMatchId=M2", pogingen);
        pogingen.Clear();
        var tweede = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, [], eerste.Districtscontroles, client, nu.AddDays(2));
        Assert.Equal(10, pogingen.Count);
        Assert.Equal(new[] { "?PublicMatchId=M1", "?PublicMatchId=M2" }, pogingen.Take(2).ToArray());
        Assert.All(tweede.Districtscontroles, c => Assert.Equal("onbekend", c.Status));
    }
}
