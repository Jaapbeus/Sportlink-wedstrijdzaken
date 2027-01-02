using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using Planner.Shared.Integrations.SportlinkClub;
using System.Net;
using System.Text.Json;
using Xunit;

namespace Planner.Shared.Tests.Integrations.SportlinkClub;

/// <summary>
/// Tests voor SportlinkClubClient. Alle HTTP-aanroepen gaan tegen gemockte HttpMessageHandler.
/// Geen echte Sportlink-tokens of endpoints.
/// </summary>
public partial class SportlinkClubClientTests
{
    private const string TestFunctioneleRol = "test-planner";
    private const string TestPublicMatchId = "M000000001";
    private const string FictieveAccessToken = "fictief-access-token-voor-test";
    private const string FictieveRefreshToken = "fictief-refresh-token-voor-test";
    private const string NewFictieveRefreshToken = "nieuw-fictief-refresh-token-voor-test";

    /// <summary>
    /// Fake token store voor testen (in-memory).
    /// </summary>
    private sealed class FakeSportlinkClubTokenStore : ISportlinkClubTokenStore
    {
        private readonly Dictionary<string, string> _tokens = new(StringComparer.OrdinalIgnoreCase);

        public FakeSportlinkClubTokenStore(string? initialToken = null, string functioneleRol = TestFunctioneleRol)
        {
            if (initialToken != null)
                _tokens[functioneleRol] = initialToken;
        }

        public string? LeesRefreshToken(string functioneleRol) =>
            _tokens.TryGetValue(functioneleRol, out var token) ? token : null;

        public Task SchrijfRefreshTokenAsync(string functioneleRol, string nieuwRefreshToken, CancellationToken cancellationToken = default)
        {
            _tokens[functioneleRol] = nieuwRefreshToken;
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Helper: bouw gemockte HttpClient met Custom HttpMessageHandler.
    /// </summary>
    private static HttpClient MakeClient(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
            .Setup<Task<HttpResponseMessage>>(
                "SendAsync",
                ItExpr.IsAny<HttpRequestMessage>(),
                ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync((HttpRequestMessage req, CancellationToken _) => respond(req));
        return new HttpClient(handler.Object);
    }

    /// <summary>
    /// Helper: JSON-response.
    /// </summary>
    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

    /// <summary>
    /// Helper: token endpoint response.
    /// </summary>
    private static string TokenResponse(string accessToken, int expiresIn = 3600, string? newRefreshToken = null) =>
        $$"""
        {
            "access_token": "{{accessToken}}",
            "expires_in": {{expiresIn}},
            "refresh_token": "{{newRefreshToken ?? FictieveRefreshToken}}",
            "token_type": "Bearer"
        }
        """;

    /// <summary>
    /// Helper: match endpoint response.
    /// </summary>
    private static string MatchResponse(
        string publicMatchId = TestPublicMatchId,
        string matchStatus = "CONCEPT",
        bool isHomeMatch = true,
        bool isEditFieldAllowed = true,
        bool isAddScoreAllowed = true) =>
        $$"""
        {
            "publicMatchId": "{{publicMatchId}}",
            "externalMatchId": "123456",
            "matchDate": "2026-09-15T19:30:00+02:00",
            "matchStatus": "{{matchStatus}}",
            "isHomeMatch": {{isHomeMatch.ToString().ToLower()}},
            "isCanceledMatch": false,
            "isConceptMatch": true,
            "taskStatus": null,
            "isEditFieldAllowed": {{isEditFieldAllowed.ToString().ToLower()}},
            "isAssignDressingRoomsAllowed": true,
            "isAssignOfficialsAllowed": true,
            "isEditFieldSidePanelAllowed": true,
            "isAddScoreAllowed": {{isAddScoreAllowed.ToString().ToLower()}}
        }
        """;

    [Fact]
    public void Constructor_NullDryRunDelegate_ThrowsArgumentNullException()
    {
        using var httpClient = MakeClient(_ => throw new InvalidOperationException("The fake transport must not be called."));

        var exception = Assert.Throws<ArgumentNullException>(() =>
            new SportlinkClubClient(
                httpClient,
                new FakeSportlinkClubTokenStore(),
                NullLogger<SportlinkClubClient>.Instance,
                isDryRun: null!));

        exception.ParamName.Should().Be("isDryRun");
    }

    [Fact]
    public async Task GetMatchAsync_ExternalMatchIdAlsJsonGetal_WordtCorrectGemaptNaarString()
    {
        // Regressietest voor een live-gevonden bug (2026-09-06): Sportlinks echte Match-endpoint
        // levert externalMatchId als JSON-getal (bijv. 3403), niet als string ("3403") — de
        // eerdere aanname dat JsonNumberHandling.AllowReadingFromString dit al opving was fout
        // (die instelling werkt alleen andersom: string→getal, niet getal→string). Zonder
        // FlexibleStringJsonConverter faalt deze deserialisatie met een JsonException.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse("""
                    {
                        "publicMatchId": "M000000001",
                        "externalMatchId": 3403,
                        "matchDate": "2026-09-15T19:30:00+02:00",
                        "matchStatus": "CONCEPT",
                        "isHomeMatch": true,
                        "isCanceledMatch": false,
                        "isConceptMatch": true,
                        "taskStatus": null,
                        "isEditFieldAllowed": true,
                        "isAssignDressingRoomsAllowed": true,
                        "isAssignOfficialsAllowed": true,
                        "isEditFieldSidePanelAllowed": true,
                        "isAddScoreAllowed": true
                    }
                    """);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull();
        result.Data!.ExternalMatchId.Should().Be("3403");
    }

    [Fact]
    public async Task GetMatchAsync_MatchDateAlsGenestObject_WordtCorrectGemaptNaarDateTimeOffset()
    {
        // Regressietest voor een live-gevonden bug (2026-09-06, vervolg op de ExternalMatchId-fix
        // hierboven): Sportlinks echte Match-endpoint levert matchDate niet als losse ISO-string,
        // maar als geneste structuur {Date, StartTime, DateTime}. Zonder MatchDateJsonConverter
        // faalt deserialisatie met "Cannot get the value of a token type 'StartObject' as a string."
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse("""
                    {
                        "publicMatchId": "M000000001",
                        "externalMatchId": "69",
                        "matchDate": {
                            "Date": "2026-09-27",
                            "StartTime": "10:30:00",
                            "DateTime": "2026-09-27T10:30:00+0200"
                        },
                        "matchStatus": "SCHEDULED",
                        "isHomeMatch": true,
                        "isCanceledMatch": false,
                        "isConceptMatch": false,
                        "taskStatus": null,
                        "isEditFieldAllowed": true,
                        "isAssignDressingRoomsAllowed": true,
                        "isAssignOfficialsAllowed": true,
                        "isEditFieldSidePanelAllowed": true,
                        "isAddScoreAllowed": false
                    }
                    """);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull();
        result.Data!.MatchDate.Should().Be(DateTimeOffset.Parse("2026-09-27T10:30:00+0200"));
    }

    [Fact]
    public async Task GetMatchAsync_MatchDateAlsLosseString_WordtCorrectGemaptNaarDateTimeOffset()
    {
        // Fallback-pad van MatchDateJsonConverter: als het veld ooit alsnog als losse ISO-string
        // terugkomt (bijv. via een ander endpoint of toekomstige Sportlink-wijziging), moet dat
        // ook blijven werken — geen aanname, puur verificatie van de bestaande happy-path-tests.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull();
        result.Data!.MatchDate.Should().Be(DateTimeOffset.Parse("2026-09-15T19:30:00+02:00"));
    }

    [Fact]
    public async Task GetMatchAsync_GeldigTokenEnHappyPath_RetourneertGemapteMatch()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var callCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                callCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
            {
                callCount++;
                return JsonResponse(MatchResponse());
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull();
        result.Data!.PublicMatchId.Should().Be(TestPublicMatchId);
        result.Data.IsHomeMatch.Should().BeTrue();
        result.Data.IsEditFieldAllowed.Should().BeTrue();
        result.IsSuccess.Should().BeTrue();
        callCount.Should().Be(2, "een aanroep naar token endpoint, één naar match endpoint");
    }

    [Fact]
    public async Task GetMatchAsync_GeenRefreshTokenGeregistreerdVoorRol_RetourneertRolNietGekoppeld()
    {
        // Arrange: lege token store, geen token voor de rol
        var tokenStore = new FakeSportlinkClubTokenStore();
        var client = MakeClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
        result.Data.Should().BeNull();
        result.FoutmeldingVoorLog.Should().Contain(TestFunctioneleRol);
        result.HttpStatusCode.Should().BeNull();
    }

    [Fact]
    public async Task GetMatchAsync_RefreshGeeftInvalidGrant_RetourneertHerkoppelingVereist()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("""{"error": "invalid_grant"}""")
                };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.HerkoppelingVereist);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task GetMatchAsync_TweedeVerzoekBinnenGeldigheidsduur_HergebruiktGecachedAccessTokenZonderNieuweTokenCall()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken, expiresIn: 3600));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act: twee aanroepen met dezelfde rol
        var result1 = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);
        var result2 = await sut.GetMatchAsync(TestFunctioneleRol, "M000000002");

        // Assert
        result1.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result2.Status.Should().Be(SportlinkClubCallStatus.Ok);
        tokenCallCount.Should().Be(1, "token endpoint mag maar één keer aangeroepen worden (gecached)");
    }

    [Fact]
    public async Task GetMatchAsync_MatchEndpointGeeft401OndanksGecachedToken_VerversTEenmaalEnHeraanvraagt()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var matchCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken + tokenCallCount, expiresIn: 3600));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
            {
                matchCallCount++;
                // Eerste aanroep: 401, tweede: succes
                return matchCallCount == 1
                    ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    : JsonResponse(MatchResponse());
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull();
        tokenCallCount.Should().Be(2, "token moet opnieuw vernieuwd worden na 401");
        matchCallCount.Should().Be(2, "match endpoint moet twee keer aangeroepen worden");
    }

    [Fact]
    public async Task GetMatchAsync_MatchEndpointBlijftNaHerhaaldeRefresh401Geven_RetourneertHerkoppelingVereist()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken, expiresIn: 3600));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return new HttpResponseMessage(HttpStatusCode.Unauthorized); // Altijd 401
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.HerkoppelingVereist);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task GetMatchAsync_NetwerkfoutBijMatchEndpoint_RetourneertNetwerkFoutMetVeiligeMelding()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                throw new HttpRequestException("Netwerk down");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        result.Data.Should().BeNull();
        result.FoutmeldingVoorLog.Should().NotContain("fictief"); // Nooit tokens in logs
    }

    [Fact]
    public async Task GetMatchAsync_OnverwachteJsonvormVanMatchEndpoint_RetourneertSportlinkFoutZonderException()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse("{ broken JSON ]"); // Echt ongeldig JSON
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act + Assert: geen exception
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task GetMatchAsync_MatchEndpointGeeftNietSuccesStatuscode_RetourneertSportlinkFoutMetStatuscode()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return new HttpResponseMessage(HttpStatusCode.Forbidden);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        result.Data.Should().BeNull();
        result.HttpStatusCode.Should().Be((int)HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task GetMatchAsync_ZetVerplichteNavajoHeadersEnBearerToken_OpElkVerzoek()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        HttpRequestMessage? capturedRequest = null;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                capturedRequest = req;
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        // Act
        await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        capturedRequest.Should().NotBeNull();
        capturedRequest!.Headers.Authorization?.Scheme.Should().Be("Bearer");
        capturedRequest.Headers.Authorization?.Parameter.Should().Be(FictieveAccessToken);
        capturedRequest.Headers.GetValues("X-Navajo-Entity").Should().Contain("competition/match/Match");
        capturedRequest.Headers.GetValues("X-Navajo-Instance").Should().Contain("KNVB");
        capturedRequest.Headers.GetValues("X-Navajo-Locale").Should().Contain("nl");
    }

    [Fact]
    public async Task GetMatchAsync_LogtNooitDeTokenwaarde()
    {
        // Arrange
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var logger = new TestLogger();
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, logger, isDryRun: () => false);

        // Act
        await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        // Assert
        var allLogs = logger.AllLogs;
        foreach (var log in allLogs)
        {
            log.Should().NotContain("fictief", "geen fictieve tokens in logs");
            log.Should().NotContain(FictieveAccessToken);
            log.Should().NotContain(FictieveRefreshToken);
        }
    }

    // ── ResolvePublicMatchIdAsync (#991/#1016) ──

    private static string MatchProgramOverviewResponse(params (long ExternalMatchId, string PublicMatchId)[] entries)
    {
        var items = entries.Select(e => $$"""{ "externalMatchId": {{e.ExternalMatchId}}, "publicMatchId": "{{e.PublicMatchId}}" }""");
        return $"[{string.Join(",", items)}]";
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_WedstrijdInResponsAanwezig_VindtHetJuistePublicMatchId()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                return JsonResponse(MatchProgramOverviewResponse((1111, "M100000001"), (3403, "M392686417")));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull();
        result.Data!.PublicMatchId.Should().Be("M392686417");
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_WedstrijdNietInRespons_GeeftOkMetLegeDataTerug()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                return JsonResponse(MatchProgramOverviewResponse((1111, "M100000001")));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok, "de aanroep zelf slaagde, alleen deze wedstrijd stond er niet in");
        result.Data.Should().BeNull();
        result.IsSuccess.Should().BeFalse("Data is null, dus geen bruikbaar resultaat, ook al is Status Ok");
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_DubbelWedstrijdnummer_KoppeltGeenIdEnDoetGeenMutatie()
    {
        var requests = new List<(HttpMethod Method, string? Host)>();
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            requests.Add((req.Method, req.RequestUri?.Host));
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                return JsonResponse(MatchProgramOverviewResponse((3403, "M111111111"), (3403, "M222222222")));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance,
            isDryRun: () => false);

        var result = await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().BeNull();
        requests.Where(r => r.Host == "clubweb.sportlink.com").Should().ContainSingle()
            .Which.Method.Should().Be(HttpMethod.Get);
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_GenestOnderMatchesProperty_VindtHetJuistePublicMatchId()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                return JsonResponse("""{ "Matches": [ { "externalMatchId": 3403, "publicMatchId": "M392686417" } ] }""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        result.Data.Should().NotBeNull();
        result.Data!.PublicMatchId.Should().Be("M392686417");
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_ZetDeGevraagdeDatumAlsSmalBereikDoor()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        string? gevraagdeUrl = null;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            gevraagdeUrl = req.RequestUri?.AbsoluteUri;
            return JsonResponse("[]");
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        gevraagdeUrl.Should().Contain("DateFrom=2026-09-05").And.Contain("DateTo=2026-09-05");
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_GeenRefreshTokenGeregistreerd_RetourneertRolNietGekoppeld()
    {
        var tokenStore = new FakeSportlinkClubTokenStore();
        var client = MakeClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
    }

    // ── GetMatchProgramOverviewAsync (#1017: één aanroep per datum, hergebruikt door
    // ResolvePublicMatchIdAsync) ──

    [Fact]
    public async Task GetMatchProgramOverviewAsync_HappyPath_GeeftVolledigeNietGefilterdeLijstTerug()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                return JsonResponse(MatchProgramOverviewResponse((1111, "M100000001"), (3403, "M392686417")));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchProgramOverviewAsync(TestFunctioneleRol, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().HaveCount(2, "de volledige, niet-gefilterde dagrespons wordt teruggegeven");
        result.Data.Should().Contain(e => e.ExternalMatchId == 1111 && e.PublicMatchId == "M100000001");
        result.Data.Should().Contain(e => e.ExternalMatchId == 3403 && e.PublicMatchId == "M392686417");
    }

    [Fact]
    public async Task GetMatchProgramOverviewAsync_LegeDagrespons_GeeftOkMetLegeLijstTerug()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                return JsonResponse("[]");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchProgramOverviewAsync(TestFunctioneleRol, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().NotBeNull().And.BeEmpty();
    }

    [Fact]
    public async Task GetMatchProgramOverviewAsync_MeerdereAanroepenVoorZelfdeDatum_ElkAanroepDoetEigenHttpCall()
    {
        // Documenteert bewust: deze methode zelf dedupliceert niet — dat is de verantwoordelijkheid
        // van de aanroeper (bijv. de warmup-timer groepeert zelf per datum vóór hij dit aanroept).
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var overviewCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
            {
                overviewCallCount++;
                return JsonResponse(MatchProgramOverviewResponse((3403, "M392686417")));
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.GetMatchProgramOverviewAsync(TestFunctioneleRol, new DateOnly(2026, 9, 5));
        await sut.GetMatchProgramOverviewAsync(TestFunctioneleRol, new DateOnly(2026, 9, 5));

        overviewCallCount.Should().Be(2);
    }

    [Fact]
    public async Task GetMatchProgramOverviewAsync_NetwerkfoutBijOverviewEndpoint_RetourneertNetwerkFout()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
                throw new HttpRequestException("Netwerk down");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchProgramOverviewAsync(TestFunctioneleRol, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        result.Data.Should().BeNull();
    }

    // ── Transiënte retry: timeout/netwerk/5xx (#1387) ──────────────────────────────────────────

    [Fact]
    public async Task GetMatchProgramOverviewAsync_TimeoutOpEersteAanroep_RetryLuktEnGeeftOkTerug()
    {
        // Regressietest voor #1387: vóór deze fix was één enkele timeout op MatchProgramOverview
        // (het gedocumenteerd trage endpoint) fataal voor het hele verzoek en gaf het een 502.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var overviewCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
            {
                overviewCallCount++;
                if (overviewCallCount == 1)
                    throw new TaskCanceledException("gesimuleerde timeout");
                return JsonResponse(MatchProgramOverviewResponse((3403, "M392686417")));
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchProgramOverviewAsync(TestFunctioneleRol, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().ContainSingle(e => e.PublicMatchId == "M392686417");
        overviewCallCount.Should().Be(2, "de eerste (getimede) poging plus precies één retry");
    }

    [Fact]
    public async Task GetMatchAsync_BlijftTimeoutGeven_RetourneertNetwerkFoutNaPreciesEenRetryGeenOneindigeLus()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var matchCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
            {
                matchCallCount++;
                throw new TaskCanceledException("gesimuleerde timeout, blijft aanhouden");
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        matchCallCount.Should().Be(2, "begrensd tot precies één retry — een structureel onbereikbaar Sportlink moet zichtbaar blijven falen");
    }

    // ── Mutaties worden NIET transiënt herhaald (#1417) ────────────────────────────────────────
    // #1387 gaf elke aanroep één retry bij timeout/5xx, ook PUT/POST. Een timeout nádat Sportlink de
    // aanvraag al verwerkt heeft is voor de client niet te onderscheiden van "nooit aangekomen" —
    // herhalen zou dan dubbele oefenwedstrijden of een dubbel wijzigingsverzoek bij een echte
    // tegenstander opleveren. Deze tests leggen vast: exact één HTTP-mutatie per poging.

    [Fact]
    public async Task UpdateDressingRoomsAsync_Http503_GeenTransienteRetryOpMutatie()
    {
        // Tot #1417 bewees deze test het omgekeerde (putCallCount == 2). Die garantie is bewust
        // ingetrokken: ook een "bijna-idempotente" PUT wordt niet herhaald, zodat er één regel is.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
            {
                putCallCount++;
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        result.HttpStatusCode.Should().Be(503);
        putCallCount.Should().Be(1, "een mutatie wordt nooit automatisch herhaald (#1417) — de uitkomst van de eerste poging is onbekend");
    }

    [Fact]
    public async Task CreateClubMatchAsync_TimeoutOpPost_GeenTweedePost()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var postCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubmatch/ClubMatch") == true)
            {
                postCallCount++;
                throw new TaskCanceledException("gesimuleerde timeout — Sportlink kan de wedstrijd al aangemaakt hebben");
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var aanvraag = TestAanvraag();

        var result = await sut.CreateClubMatchAsync(TestFunctioneleRol, aanvraag);

        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        postCallCount.Should().Be(1, "een tweede POST zou een tweede oefenwedstrijd in Sportlink aanmaken (#1417)");
    }

    [Fact]
    public async Task RequestMatchChangeAsync_Http502OpPut_GeenTweedePut()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri!.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDetails"))
            {
                putCallCount++;
                // Gateway-502 met HTML-body: niet als JSON te parsen, dus SportlinkFout + 502.
                return new HttpResponseMessage(HttpStatusCode.BadGateway)
                {
                    Content = new StringContent("<html>502 Bad Gateway</html>", System.Text.Encoding.UTF8, "text/html")
                };
            }
            if (req.RequestUri.AbsoluteUri.Contains("clubweb.sportlink.com"))
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.RequestMatchChangeAsync(
            TestFunctioneleRol, TestPublicMatchId,
            new DateOnly(2026, 10, 4), new TimeOnly(11, 0), "BBCF990", "Veld is niet beschikbaar door onderhoud");

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        result.HttpStatusCode.Should().Be(502);
        putCallCount.Should().Be(1, "een tweede PUT kan het wijzigingsverzoek tweemaal bij de tegenstander afleveren (#1417)");
    }

    [Fact]
    public async Task AssignOfficialsAsync_TimeoutOpPut_GeenTweedePut()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri!.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("MatchOfficialsAction"))
            {
                putCallCount++;
                throw new TaskCanceledException("gesimuleerde timeout");
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.AssignOfficialsAsync(
            TestFunctioneleRol, TestPublicMatchId,
            new List<SportlinkOfficialToewijzing> { new("Referee", "123456") });

        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        putCallCount.Should().Be(1, "mutaties worden niet transiënt herhaald (#1417)");
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_401OpMutatie_ReAuthRetryBlijftBestaan()
    {
        // Afbakening van #1417: de 401-re-auth-retry is géén transiënte retry — Sportlink wijst
        // het verzoek expliciet af vóór verwerking, dus herhalen met een vers token is veilig.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri!.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDressingRooms"))
            {
                putCallCount++;
                return putCallCount == 1
                    ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    : JsonResponse(DressingRoomsSuccessResponse());
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeTrue();
        putCallCount.Should().Be(2, "na een 401 is de aanvraag aantoonbaar niet verwerkt — herhalen met een vers token is veilig");
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_Http500MetJsonBody_IsSportlinkFoutMetStatuscode()
    {
        // #1417: vóór deze fix gaf een 5xx mét parseerbare JSON-body Status=Ok/IsSuccess=false terug,
        // terwijl een 5xx zónder JSON al SportlinkFout gaf — dezelfde serverfout, twee uitkomsten.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri!.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDressingRooms"))
                return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                {
                    Content = new StringContent("""{"Error":true,"Status":"500","Message":"Internal error"}""", System.Text.Encoding.UTF8, "application/json")
                };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        result.HttpStatusCode.Should().Be(500);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task GetMatchAsync_Http404OpEersteAanroep_GeenRetryOmdatHetGeenTransienteFoutIs()
    {
        // Onderscheid met de 5xx-test hierboven: een 4xx (buiten de al apart afgehandelde 401) is
        // een inhoudelijke afwijzing, geen tijdelijk probleem — herhalen zou niets opleveren.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var matchCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
            {
                matchCallCount++;
                return new HttpResponseMessage(HttpStatusCode.NotFound);
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        matchCallCount.Should().Be(1, "een 4xx (geen 401) wordt niet herhaald");
    }

    [Fact]
    public async Task GetMatchAsync_TokenEndpointTimeoutOpEersteAanroep_RetryLuktEnGeeftOkTerug()
    {
        // #1387: vóór deze fix had alleen de eígenlijke Sportlink-aanroep een transiënte retry —
        // het token-refreshpad zelf (dat vóór ELKE aanroep loopt) had er nog geen.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                if (tokenCallCount == 1)
                    throw new TaskCanceledException("gesimuleerde timeout op het token-endpoint");
                return JsonResponse(TokenResponse(FictieveAccessToken));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        tokenCallCount.Should().Be(2, "de eerste (getimede) tokenpoging plus precies één retry");
    }

    [Fact]
    public async Task ResolvePublicMatchIdAsync_HergebruiktGetMatchProgramOverviewAsync_EenAanroepPerDatum()
    {
        // Regressietest voor de #1017-refactor: ResolvePublicMatchIdAsync mag na het loskoppelen van
        // GetMatchProgramOverviewAsync nog steeds precies één overview-aanroep per (rol, datum) doen.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var overviewCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchProgramOverview") == true)
            {
                overviewCallCount++;
                return JsonResponse(MatchProgramOverviewResponse((3403, "M392686417")));
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ResolvePublicMatchIdAsync(TestFunctioneleRol, 3403, new DateOnly(2026, 9, 5));

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.PublicMatchId.Should().Be("M392686417");
        overviewCallCount.Should().Be(1);
    }

    // ── UpdateDressingRoomsAsync (#992, epic #986) ──

    private static string DressingRoomsSuccessResponse() => """{"isSuccess": true}""";

    // Live vastgesteld (2026-09-06, testwedstrijd wedstrijdnummer 69) tegen het echte
    // UpdateMatchDressingRooms-endpoint — de eerder aangenomen vorm
    // ({"isSuccess":false,"entityViolation":{"violations":[{"code":...}]}}) bleek onjuist.
    private static string DressingRoomsViolationResponse(params string[] codes)
    {
        var codesJson = string.Join(",", codes.Select(c => "\"" + c + "\""));
        var violationsJson = string.Join(",", codes.Distinct().Select(c => "\"" + c + "\": \"Nederlandse omschrijving\""));
        return "{\"Error\": true, \"Status\": \"420\", \"Message\": \"Validation exception : " + codes[0] + "\", "
             + "\"ViolationCodes\": [" + codesJson + "], \"Violations\": {" + violationsJson + "}}";
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_HappyPath_RetourneertIsSuccessTrue()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
                return JsonResponse(DressingRoomsSuccessResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeTrue();
        result.Data.Violations.Should().BeNullOrEmpty();
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_SportlinkWijstMutatieAf_RetourneertOkMetIsSuccessFalseEnViolations()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
                return JsonResponse(DressingRoomsViolationResponse("INVALID_UPDATE_ACTION"));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok, "de aanroep zelf lukte, Sportlink wees de mutatie inhoudelijk af");
        result.Data!.IsSuccess.Should().BeFalse();
        result.Data.Violations.Should().ContainSingle().Which.Should().Be("INVALID_UPDATE_ACTION: Nederlandse omschrijving");
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_EchteAfwijzingMetHttp420_WordtCorrectGeparsed()
    {
        // Regressietest voor een live-gevonden bug (2026-09-06, testwedstrijd wedstrijdnummer 69,
        // veld 6, kleedkamers 10/6/9): de aangenomen violation-vorm bleek onjuist. Sportlink gaf
        // HTTP 420 met dit exacte, geobserveerde JSON terug — inclusief drie keer dezelfde code
        // (één per kleedkamerveld) en een top-level "Error"/"Status"/"Message", niet het eerder
        // aangenomen "isSuccess"/"entityViolation".
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
                return new HttpResponseMessage((HttpStatusCode)420)
                {
                    Content = new StringContent(
                        """
                        {
                          "Error" : true,
                          "Status" : "420",
                          "Message" : "Validation exception : INVALID_COMBINATION_FACILITY_DRESSINGROOM",
                          "ViolationCodes" : [ "INVALID_COMBINATION_FACILITY_DRESSINGROOM", "INVALID_COMBINATION_FACILITY_DRESSINGROOM", "INVALID_COMBINATION_FACILITY_DRESSINGROOM" ],
                          "Violations" : {
                            "INVALID_COMBINATION_FACILITY_DRESSINGROOM" : "Een of meer gekozen kleedkamers, horen niet bij de gekozen accommodatie"
                          }
                        }
                        """, System.Text.Encoding.UTF8, "application/json")
                };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok, "HTTP 420 is een structurele afwijzing, geen transportfout");
        result.Data!.IsSuccess.Should().BeFalse();
        result.Data.Violations.Should().ContainSingle()
            .Which.Should().Be("INVALID_COMBINATION_FACILITY_DRESSINGROOM: Een of meer gekozen kleedkamers, horen niet bij de gekozen accommodatie");
    }

    // ── Dry-run-modus (#998, epic #986) ──

    [Fact]
    public async Task UpdateDressingRoomsAsync_DryRun_SlaatPutOverEnGeeftIsDryRunTrue()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            // Als de PUT toch zou worden verstuurd (dry-run-bug), faalt de test hierop expliciet.
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDressingRooms"))
                throw new InvalidOperationException("Dry-run mag de echte PUT niet versturen.");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => true);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeTrue();
        result.Data.IsSuccess.Should().BeTrue("dry-run simuleert een geslaagde mutatie");
        result.Data.Violations.Should().BeNullOrEmpty();
        // Token-refresh moet wél echt gebeurd zijn — alleen de PUT zelf wordt overgeslagen.
        aangeroepenUrls.Should().Contain(url => url.Contains("idm.sportlink.com"));
        aangeroepenUrls.Should().NotContain(url => url.Contains("UpdateMatchDressingRooms"));
    }

    [Fact]
    public async Task UpdateFieldAsync_DryRun_SnapshotGetGebeurtWelMaarPutNiet()
    {
        // #998: de dry-run-vertakking zit in PutMutationAsync (achter de snapshot-GET), zodat een
        // dry-run realistisch blijft — token-refresh en de voorbereidende Match-snapshot-GET lopen
        // dus echt, alleen de PUT UpdateMatchDetails wordt overgeslagen.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDetails"))
                throw new InvalidOperationException("Dry-run mag de echte PUT niet versturen.");
            // Match GET (snapshot-ophaal) — zelfde fixture als de bestaande UpdateFieldAsync-tests
            // hieronder (MatchDetailsSnapshotResponse), niet de lichtere SportlinkMatch-fixture
            // (MatchResponse): de snapshot deserialiseert naar een ander intern model met een
            // genest MatchDate-object, geen kale ISO-string.
            if (req.RequestUri.AbsoluteUri.Contains("clubweb.sportlink.com"))
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => true);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "F1", "1.0", null, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeTrue();
        result.Data.IsSuccess.Should().BeTrue();
        aangeroepenUrls.Should().Contain(url => url.Contains("clubweb.sportlink.com") && !url.Contains("UpdateMatchDetails"),
            "de voorbereidende snapshot-GET moet ook in dry-run echt gebeuren");
        aangeroepenUrls.Should().NotContain(url => url.Contains("UpdateMatchDetails"));
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_ZetJuisteBodyEnHeaders()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        HttpRequestMessage? captured = null;
        string? capturedBody = null;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
            {
                captured = req;
                capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        captured.Should().NotBeNull();
        captured!.Method.Should().Be(HttpMethod.Put);
        captured.Headers.Authorization?.Parameter.Should().Be(FictieveAccessToken);
        captured.Headers.GetValues("X-Navajo-Entity").Should().Contain("competition/match/UpdateMatchDressingRooms");
        capturedBody.Should().Contain(TestPublicMatchId).And.Contain("\"10\"").And.Contain("\"6\"").And.Contain("\"9\"");
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_GeenRefreshTokenGeregistreerd_RetourneertRolNietGekoppeldZonderHttpAanroep()
    {
        var tokenStore = new FakeSportlinkClubTokenStore();
        var httpCallCount = 0;
        var client = MakeClient(_ => { httpCallCount++; return new HttpResponseMessage(HttpStatusCode.NotFound); });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
        httpCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_401OndanksGecachedToken_VerversTEenmaalEnHeraanvraagt()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken + tokenCallCount));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
            {
                putCallCount++;
                return putCallCount == 1
                    ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    : JsonResponse(DressingRoomsSuccessResponse());
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeTrue();
        tokenCallCount.Should().Be(2);
        putCallCount.Should().Be(2);
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_NetwerkfoutBijEndpoint_RetourneertNetwerkFout()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
                throw new HttpRequestException("Netwerk down");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task UpdateDressingRoomsAsync_LogtNooitDeTokenwaarde()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var logger = new TestLogger();
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
                return JsonResponse(DressingRoomsSuccessResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, logger, isDryRun: () => false);

        await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        foreach (var log in logger.AllLogs)
        {
            log.Should().NotContain(FictieveAccessToken);
            log.Should().NotContain(FictieveRefreshToken);
        }
    }

    // ── UpdateFieldAsync (#993, epic #986) ──
    //
    // Live vastgesteld (2026-09-06, netwerktrace door de eigenaar, #1047): dit roept niet
    // "UpdateMatchField" aan (bestaat niet) maar "UpdateMatchDetails" met het VOLLEDIGE
    // wedstrijdrecord — eerst een verse Match-GET-snapshot ophalen, dan de PUT met snapshot +
    // overschreven veld. PublicApplicantId gaat leeg mee (#1048): live bevestigd dat Sportlink dat
    // accepteert voor een eigen-veld-wijziging — geen UserInfo-aanroep nodig voor dit pad (in
    // tegenstelling tot #996's change-request-actie, die wél een echte aanvrager-identiteit heeft).

    private static string MatchDetailsSnapshotResponse() => """
        {
            "AgeClassCode": "001",
            "Duration": 105,
            "MatchStatus": "SCHEDULED",
            "ExternalMatchId": 69,
            "MatchDate": {"Date": "2026-09-27", "StartTime": "10:30:00"},
            "Field": {"FieldId": "BBCF989-OUTDOOR_FIELD-6", "FieldSize": 1.0, "FieldOffset": 0},
            "MatchField": {"FacilityId": "BBCF989"},
            "Sport": {"IdTag": "SOCCER-VE-AL/SUNDAY"},
            "Teams": {
                "Home": {"TeamName": "TEST 1", "PublicTeamId": "T2010269033"},
                "Away": {"TeamName": "TEST 2", "PublicTeamId": "T2010269034"}
            },
            "Result": {"HomeScore": null, "AwayScore": null},
            "MatchDetails": {
                "Description": {"Value": "Oefenwedstrijd"},
                "MatchDetailsHome": {"AssemblyTime": {"Value": null}}
            }
        }
        """;

    private static Func<HttpRequestMessage, HttpResponseMessage> MakeUpdateFieldClient(
        Func<string> updateMatchDetailsResponseJson, Action<string>? captureBody = null) =>
        req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDetails") == true)
            {
                if (captureBody != null)
                    captureBody(req.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "");
                return JsonResponse(updateMatchDetailsResponseJson());
            }
            // Match GET (snapshot-ophaal) — geen entity-header-check nodig, UpdateMatchDetails
            // matcht hierboven al exclusief op zijn eigen padnaam.
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        };

    [Fact]
    public async Task UpdateFieldAsync_HappyPath_RetourneertIsSuccessTrue()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(MakeUpdateFieldClient(DressingRoomsSuccessResponse));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "BBCF989-OUTDOOR_FIELD-6", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateFieldAsync_FieldSizeAlsJsonGetalInSnapshot_WordtCorrectGemaptNaarString()
    {
        // Regressietest voor een live-gevonden bug (2026-09-06, #1047-vervolg): Match GET levert
        // Field.FieldSize als JSON-getal (1.0), niet als string ("1.0") — zelfde wisselvallige-
        // veldtype-patroon als ExternalMatchId (#1036). MatchDetailsSnapshotResponse() gebruikt
        // hierboven al de numerieke vorm; deze test maakt de regressie expliciet traceerbaar.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(MakeUpdateFieldClient(DressingRoomsSuccessResponse));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "BBCF989-OUTDOOR_FIELD-6", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateFieldAsync_ZetVolledigeMatchDataMetOverschrevenVeld()
    {
        string? capturedBody = null;
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(MakeUpdateFieldClient(DressingRoomsSuccessResponse, b => capturedBody = b));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "BBCF989-OUTDOOR_FIELD-9", "1.0", 0, isForceUpdate: false);

        // Het gewijzigde veld staat erin...
        capturedBody.Should().Contain(TestPublicMatchId)
            .And.Contain("BBCF989-OUTDOOR_FIELD-9")
            .And.Contain("\"IsForceUpdate\":false")
            .And.Contain("\"PublicApplicantId\":\"\"");
        // ...en de rest van het wedstrijdrecord komt ongewijzigd van de snapshot terug, niet
        // van een lokale aanname — bewijst dat teamnamen/omschrijving niet verloren gaan.
        capturedBody.Should().Contain("TEST 1").And.Contain("TEST 2").And.Contain("Oefenwedstrijd")
            .And.Contain("SOCCER-VE-AL/SUNDAY").And.Contain("BBCF989");
    }

    [Fact]
    public async Task UpdateFieldAsync_SportlinkWijstMutatieAf_RetourneertOkMetIsSuccessFalseEnViolations()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(MakeUpdateFieldClient(() => DressingRoomsViolationResponse("INVALID_UPDATE_ACTION")));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "BBCF989-OUTDOOR_FIELD-6", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeFalse();
        result.Data.Violations.Should().ContainSingle().Which.Should().Be("INVALID_UPDATE_ACTION: Nederlandse omschrijving");
    }

    [Fact]
    public async Task UpdateFieldAsync_GeenRefreshTokenGeregistreerd_RetourneertRolNietGekoppeldZonderHttpAanroep()
    {
        var tokenStore = new FakeSportlinkClubTokenStore();
        var httpCallCount = 0;
        var client = MakeClient(_ => { httpCallCount++; return new HttpResponseMessage(HttpStatusCode.NotFound); });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "12345-1", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
        httpCallCount.Should().Be(0);
    }

    [Fact]
    public async Task UpdateFieldAsync_401OndanksGecachedToken_VerversTEenmaalEnHeraanvraagt()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken + tokenCallCount));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDetails") == true)
            {
                putCallCount++;
                return putCallCount == 1
                    ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    : JsonResponse(DressingRoomsSuccessResponse());
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "12345-1", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        tokenCallCount.Should().Be(2);
        putCallCount.Should().Be(2);
    }

    [Fact]
    public async Task UpdateFieldAsync_NetwerkfoutBijEndpoint_RetourneertNetwerkFout()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(MakeUpdateFieldClient(() => throw new HttpRequestException("Netwerk down")));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "12345-1", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.NetwerkFout);
        result.Data.Should().BeNull();
    }

    [Fact]
    public async Task UpdateFieldAsync_MatchSnapshotOphalenMislukt_RetourneertFoutZonderPutAanroep()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var putCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDetails") == true)
            {
                putCallCount++;
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "12345-1", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        putCallCount.Should().Be(0, "zonder een geldige snapshot mag er nooit een PUT verstuurd worden");
    }

    // ── GetChangeRequestsAsync / ActOnChangeRequestAsync (#996, epic #986) ──

    private static string ChangeRequestsResponse() => """
        [
          {
            "publicMatchId": "M392686417",
            "publicRequestId": "R1",
            "ChangeRequestStatus": "CONFIRM_HOME",
            "IsIncomingRequest": true,
            "ExternalMatchId": 84663,
            "HomeTeam": { "TeamName": "TEST1", "Logo": { "Url": "https://example.test/a.png" } },
            "AwayTeam": { "TeamName": "TEST2", "Logo": null },
            "requestData": {
              "currentDate": "2026-09-27",
              "currentStartTime": "10:30",
              "requestedDate": "2026-09-27",
              "requestedStartTime": "11:00"
            },
            "reason": "Testverzoek"
          }
        ]
        """;

    [Fact]
    public async Task GetChangeRequestsAsync_HappyPath_MaptVeldenCorrect()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchChangeRequests") == true)
                return JsonResponse(ChangeRequestsResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetChangeRequestsAsync(TestFunctioneleRol);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().ContainSingle();
        var item = result.Data![0];
        item.PublicRequestId.Should().Be("R1");
        item.RequestStatus.Should().Be("CONFIRM_HOME", "Sportlinks veld heet ChangeRequestStatus (#1439)");
        item.IsIncomingRequest.Should().BeTrue();
        item.RequestData!.RequestedStartTime.Should().Be("11:00");
        item.ExternalMatchId.Should().Be("84663", "Sportlink levert het wedstrijdnummer als getal (#1464)");
        item.HomeTeam!.TeamName.Should().Be("TEST1");
        item.AwayTeam!.TeamName.Should().Be("TEST2");
    }

    [Fact]
    public async Task GetChangeRequestsAsync_GenestOnderChangeRequestsProperty_WerktOok()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("MatchChangeRequests") == true)
                return JsonResponse($$"""{ "ChangeRequests": {{ChangeRequestsResponse()}} }""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetChangeRequestsAsync(TestFunctioneleRol);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data.Should().ContainSingle();
    }

    [Fact]
    public async Task GetChangeRequestsAsync_GeenRefreshTokenGeregistreerd_RetourneertRolNietGekoppeld()
    {
        var tokenStore = new FakeSportlinkClubTokenStore();
        var client = MakeClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetChangeRequestsAsync(TestFunctioneleRol);

        result.Status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
    }

    [Fact]
    public async Task ActOnChangeRequestAsync_HappyPath_HaaltUserInfoOpEnStuurtJuisteBody()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        string? capturedBody = null;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UserInfo") == true)
                return JsonResponse("""{"publicPersonId": "P999"}""");
            if (req.RequestUri?.AbsoluteUri.Contains("MatchChangeRequestAction") == true)
            {
                capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult();
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ActOnChangeRequestAsync(TestFunctioneleRol, "APPROVE", TestPublicMatchId, "R1", null);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsSuccess.Should().BeTrue();
        capturedBody.Should().Contain("APPROVE").And.Contain("P999").And.Contain("R1").And.Contain(TestPublicMatchId);
    }

    [Fact]
    public async Task ActOnChangeRequestAsync_UserInfoMislukt_RetourneertFoutZonderActieAanroep()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var actionCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UserInfo") == true)
                return new HttpResponseMessage(HttpStatusCode.InternalServerError);
            if (req.RequestUri?.AbsoluteUri.Contains("MatchChangeRequestAction") == true)
                actionCallCount++;
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ActOnChangeRequestAsync(TestFunctioneleRol, "APPROVE", TestPublicMatchId, "R1", null);

        result.Status.Should().Be(SportlinkClubCallStatus.SportlinkFout);
        actionCallCount.Should().Be(0, "zonder geldig PublicPersonId mag de actie-aanroep niet gebeuren");
    }

    [Fact]
    public async Task ActOnChangeRequestAsync_GeenRefreshTokenGeregistreerd_RetourneertRolNietGekoppeld()
    {
        var tokenStore = new FakeSportlinkClubTokenStore();
        var client = MakeClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.ActOnChangeRequestAsync(TestFunctioneleRol, "DENY", TestPublicMatchId, "R1", "Geen ruimte");

        result.Status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
    }

    // ── VerversTokenAsync (proactieve keep-alive, zie #990-comment 2026-09-05) ──

    [Fact]
    public async Task VerversTokenAsync_GeldigeRefreshToken_RetourneertOkEnSchrijftNieuwTokenTerug()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken, newRefreshToken: NewFictieveRefreshToken));
            }
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var status = await sut.VerversTokenAsync(TestFunctioneleRol);

        status.Should().Be(SportlinkClubCallStatus.Ok);
        tokenCallCount.Should().Be(1);
        // SchrijfRefreshTokenAsync loopt async/fire-and-forget in de client — even wachten tot de
        // fake store 'm ontvangen heeft (geen artificiële Task.Delay: pollen met een korte timeout).
        var deadline = DateTime.UtcNow.AddSeconds(2);
        while (tokenStore.LeesRefreshToken(TestFunctioneleRol) != NewFictieveRefreshToken && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        tokenStore.LeesRefreshToken(TestFunctioneleRol).Should().Be(NewFictieveRefreshToken);
    }

    [Fact]
    public async Task VerversTokenAsync_NooitEenMatchOfMatchProgramOverviewAanroep_UitsluitendTokenEndpoint()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var clubSportlinkCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                clubSportlinkCallCount++;
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.VerversTokenAsync(TestFunctioneleRol);

        clubSportlinkCallCount.Should().Be(0, "een keep-alive-ververs mag nooit een inhoudelijke Sportlink-aanroep doen");
    }

    [Fact]
    public async Task VerversTokenAsync_NegeertEenNogGeldigGeachteAccessTokenCache_VerversAltijdEcht()
    {
        // Arrange: eerst een gewone GetMatchAsync zodat er een geldige (niet-verlopen) access-token
        // in de in-memory cache zit.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var tokenCallCount = 0;
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
            {
                tokenCallCount++;
                return JsonResponse(TokenResponse(FictieveAccessToken, expiresIn: 3600));
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);
        await sut.GetMatchAsync(TestFunctioneleRol, TestPublicMatchId);
        tokenCallCount.Should().Be(1, "voorwaarde: er staat nu een niet-verlopen access-token in de cache");

        // Act: een keep-alive-ververs terwijl de cache nog geldig is (dit is precies het scenario
        // dat #990 blootlegde — een geldig geachte cache bewijst niets over de Keycloak-kant).
        var status = await sut.VerversTokenAsync(TestFunctioneleRol);

        // Assert
        status.Should().Be(SportlinkClubCallStatus.Ok);
        tokenCallCount.Should().Be(2, "VerversTokenAsync moet het token-endpoint ECHT opnieuw aanroepen, niet de cache vertrouwen");
    }

    [Fact]
    public async Task VerversTokenAsync_GeenRefreshTokenGeregistreerd_RetourneertRolNietGekoppeld()
    {
        var tokenStore = new FakeSportlinkClubTokenStore();
        var client = MakeClient(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var status = await sut.VerversTokenAsync(TestFunctioneleRol);

        status.Should().Be(SportlinkClubCallStatus.RolNietGekoppeld);
    }

    [Fact]
    public async Task VerversTokenAsync_InvalidGrant_RetourneertHerkoppelingVereist()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("""{"error": "invalid_grant"}""")
                };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var status = await sut.VerversTokenAsync(TestFunctioneleRol);

        status.Should().Be(SportlinkClubCallStatus.HerkoppelingVereist);
    }

    [Fact]
    public async Task VerversTokenAsync_LogtNooitDeTokenwaarde()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var logger = new TestLogger();
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken, newRefreshToken: NewFictieveRefreshToken));
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, logger, isDryRun: () => false);

        await sut.VerversTokenAsync(TestFunctioneleRol);

        foreach (var log in logger.AllLogs)
        {
            log.Should().NotContain(FictieveAccessToken);
            log.Should().NotContain(FictieveRefreshToken);
            log.Should().NotContain(NewFictieveRefreshToken);
        }
    }

    // ── forceDryRun code-lock ingetrokken door de eigenaar (#994, #1319) ──
    // De eigenaar heeft MatchOfficialsActionLiveBevestigd op 27-09-2026 op true gezet na een live
    // netwerktrace. AssignOfficialsAsync volgt vanaf nu de gewone club-instelling sportlinkDryRun,
    // net als elke andere bevestigde mutatie (zie UpdateDressingRoomsAsync/UpdateFieldAsync
    // hierboven voor hetzelfde testpatroon: een "_DryRun_"-test en een "echte PUT"-test).

    [Fact]
    public async Task AssignOfficialsAsync_IsDryRunTrue_BlijftGesimuleerd()
    {
        // isDryRun: () => true — de club-instelling staat op dry-run, dus mag er geen echte PUT
        // naar het MatchOfficialsAction-endpoint gaan.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("MatchOfficialsAction"))
                throw new InvalidOperationException("Bij isDryRun()==true mag er nooit een echte PUT verstuurd worden.");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => true);

        var result = await sut.AssignOfficialsAsync(
            TestFunctioneleRol, TestPublicMatchId,
            new List<SportlinkOfficialToewijzing> { new("Referee", "123456") });

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeTrue();
        result.Data.IsForcedDryRun.Should().BeFalse("de code-lock is per #1319 opgeheven — dit is nu een gewone club-instelling-dry-run");
        result.Data.IsSuccess.Should().BeTrue("een dry-run simuleert een geslaagde mutatie");
        aangeroepenUrls.Should().Contain(url => url.Contains("idm.sportlink.com"), "token-refresh moet wél echt gebeuren");
        aangeroepenUrls.Should().NotContain(url => url.Contains("MatchOfficialsAction"));
    }

    [Fact]
    public async Task AssignOfficialsAsync_IsDryRunFalseEnLiveBevestigd_StuurtEenEchtePut()
    {
        // isDryRun: () => false — sinds #1319 (MatchOfficialsActionLiveBevestigd=true) stuurt
        // AssignOfficialsAsync nu een ECHTE PUT, net als elke andere bevestigde mutatie.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("MatchOfficialsAction"))
                return JsonResponse(DressingRoomsSuccessResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.AssignOfficialsAsync(
            TestFunctioneleRol, TestPublicMatchId,
            new List<SportlinkOfficialToewijzing> { new("Referee", "123456") });

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeFalse();
        result.Data.IsForcedDryRun.Should().BeFalse();
        result.Data.IsSuccess.Should().BeTrue();
        aangeroepenUrls.Should().Contain(url => url.Contains("MatchOfficialsAction"),
            "sinds #1319 (MatchOfficialsActionLiveBevestigd=true) stuurt deze mutatie een echte PUT");
    }

    [Fact]
    public void BuildMatchOfficialsBody_AanNameNietLiveBevestigd_ZetPublicMatchIdEnOfficialsToBeAssigned()
    {
        // Vastlegging van de AANGENOMEN, NOG NIET LIVE BEVESTIGDE body-vorm (#994) — de
        // elementstructuur ("OfficialPosition"/"PersoonId") is nooit met een netwerktrace gezien,
        // zie SportlinkOfficialToewijzing.cs. Deze test houdt de aanname grijpbaar/regressie-vast,
        // niet een bevestigd contract.
        var body = SportlinkMutatieBodies.BuildMatchOfficialsBody(
            TestPublicMatchId,
            new List<SportlinkOfficialToewijzing> { new("Referee", "123456"), new("AssistantReferee1", "654321") });

        var json = JsonSerializer.Serialize(body);

        json.Should().Contain($"\"PublicMatchId\":\"{TestPublicMatchId}\"");
        json.Should().Contain("\"OfficialsToBeAssigned\"");
        json.Should().Contain("\"OfficialPosition\":\"Referee\"").And.Contain("\"PersoonId\":\"123456\"");
        json.Should().Contain("\"OfficialPosition\":\"AssistantReferee1\"").And.Contain("\"PersoonId\":\"654321\"");
    }

    [Fact]
    public void VerrijkOfficialsResultaat_MinstensEenValidationDescription_ZetIsSuccessFalseMetViolations()
    {
        // #994: Sportlink toont "opgeslagen met fouten" (IS_SAVED_WITH_ERRORS) zodra één official
        // een ValidationDescription heeft — ook al is de HTTP-status 200/Error niet gezet. De
        // generieke PutMutationAsync-parsing ziet dit niet; VerrijkOfficialsResultaat is de
        // taakspecifieke uitbreiding die dat corrigeert.
        var json = """
            {"Officials": [
                {"OfficialPosition": "Referee", "ValidationDescription": null},
                {"OfficialPosition": "AssistantReferee1", "ValidationDescription": "Persoon heeft al een aanstelling voor deze wedstrijd"}
            ]}
            """;
        var basisResultaat = new SportlinkMutationResult(IsSuccess: true, Violations: null);

        var verrijkt = SportlinkMutatieBodies.VerrijkOfficialsResultaat(json, basisResultaat);

        verrijkt.IsSuccess.Should().BeFalse("minstens één official had een ValidationDescription — Sportlink toont dit als 'opgeslagen met fouten'");
        verrijkt.Violations.Should().ContainSingle().Which.Should().Be("Persoon heeft al een aanstelling voor deze wedstrijd");
    }

    [Fact]
    public void VerrijkOfficialsResultaat_GeenValidationDescriptions_LaatResultaatOngewijzigd()
    {
        var json = """{"Officials": [{"OfficialPosition": "Referee", "ValidationDescription": null}]}""";
        var basisResultaat = new SportlinkMutationResult(IsSuccess: true, Violations: null);

        var verrijkt = SportlinkMutatieBodies.VerrijkOfficialsResultaat(json, basisResultaat);

        verrijkt.IsSuccess.Should().BeTrue();
        verrijkt.Violations.Should().BeNullOrEmpty();
    }

    [Fact]
    public void VerrijkOfficialsResultaat_OnherkenbareVorm_LaatResultaatOngewijzigd()
    {
        // Defensief pad: als de respons onverwacht geen "Officials"-array bevat (of onherkenbare
        // JSON is), mag dit geen extra fout stapelen bovenop het generieke resultaat.
        var basisResultaat = new SportlinkMutationResult(IsSuccess: true, Violations: null);

        var verrijkt = SportlinkMutatieBodies.VerrijkOfficialsResultaat("""{"Error": true}""", basisResultaat);

        verrijkt.Should().Be(basisResultaat);
    }

    // ── UpdateFieldAsync regressie na #995 ──
    // #995 genericeerde ExecuteMutationWithRetryAsync en voegde RequestMatchChangeAsync toe met een
    // ALTIJD-actieve forceDryRun-lock. Deze test bewijst dat #993's live-bevestigde veld-wijziging
    // daar niets van meekrijgt: met isDryRun: () => false gaat er nog steeds een ECHTE PUT uit.

    [Fact]
    public async Task UpdateFieldAsync_IsDryRunFalseEnGeenForceDryRunLock_StuurtEenEchtePut()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var inner = MakeUpdateFieldClient(DressingRoomsSuccessResponse);
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            return inner(req);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "BBCF989-OUTDOOR_FIELD-6", "1.0", 0, isForceUpdate: false);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeFalse();
        result.Data.IsForcedDryRun.Should().BeFalse();
        aangeroepenUrls.Should().Contain(url => url.Contains("UpdateMatchDetails"),
            "de veld-wijziging (#993) blijft een ECHTE PUT versturen, ongeacht de #995-uitbreiding van ExecuteMutationWithRetryAsync");
    }

    // ── forceDryRun code-lock ingetrokken door de eigenaar (#995 stap 1, #1319) ──
    // De eigenaar heeft UpdateMatchDetailsChangeRequestLiveBevestigd op 27-09-2026 op true gezet na
    // een live netwerktrace. RequestMatchChangeAsync (nog altijd uitsluitend stap 1: valideren, géén
    // stap 2/bevestigen) volgt vanaf nu de gewone club-instelling sportlinkDryRun, net als
    // AssignOfficialsAsync hierboven.

    [Fact]
    public async Task RequestMatchChangeAsync_IsDryRunTrue_BlijftGesimuleerd()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri!.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDetails"))
                throw new InvalidOperationException("Bij isDryRun()==true mag er nooit een echte PUT verstuurd worden.");
            if (req.RequestUri.AbsoluteUri.Contains("clubweb.sportlink.com"))
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => true);

        var result = await sut.RequestMatchChangeAsync(
            TestFunctioneleRol, TestPublicMatchId,
            new DateOnly(2026, 10, 4), new TimeOnly(11, 0), "BBCF990", "Veld is niet beschikbaar door onderhoud");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.Mutatie.IsDryRun.Should().BeTrue();
        result.Data.Mutatie.IsForcedDryRun.Should().BeFalse("de code-lock is per #1319 opgeheven — dit is nu een gewone club-instelling-dry-run");
        result.Data.Mutatie.IsSuccess.Should().BeTrue("een dry-run simuleert een geslaagde mutatie");
        result.Data.Validatie.Should().BeNull("zonder een echte HTTP-respons is er niets te parsen");
        aangeroepenUrls.Should().Contain(url => url.Contains("clubweb.sportlink.com"), "de snapshot-GET moet wél echt gebeuren");
        aangeroepenUrls.Should().NotContain(url => url.Contains("UpdateMatchDetails"));
    }

    [Fact]
    public async Task RequestMatchChangeAsync_IsDryRunFalseEnLiveBevestigd_StuurtEenEchtePutEnParsedValidatie()
    {
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri!.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("UpdateMatchDetails"))
                return JsonResponse("""{"IsSuccess": true}""");
            if (req.RequestUri.AbsoluteUri.Contains("clubweb.sportlink.com"))
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.RequestMatchChangeAsync(
            TestFunctioneleRol, TestPublicMatchId,
            new DateOnly(2026, 10, 4), new TimeOnly(11, 0), "BBCF990", "Veld is niet beschikbaar door onderhoud");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.Mutatie.IsDryRun.Should().BeFalse();
        result.Data.Mutatie.IsForcedDryRun.Should().BeFalse();
        result.Data.Mutatie.IsSuccess.Should().BeTrue();
        result.Data.Validatie.Should().NotBeNull("sinds #1319 komt er een echte HTTP-respons terug om te parsen");
        result.Data.Validatie!.IsSuccess.Should().BeTrue();
        aangeroepenUrls.Should().Contain(url => url.Contains("UpdateMatchDetails"),
            "sinds #1319 (UpdateMatchDetailsChangeRequestLiveBevestigd=true) stuurt deze mutatie een echte PUT");
    }

    // ── BuildMatchChangeRequestBody (#995, epic #986) ──
    // ONBEVESTIGD: IsMatchChangeRequestMandatory/PublicApplicantId zijn aannames, zie de
    // doc-comment op BuildMatchChangeRequestBody zelf. Deze tests leggen vast wélke velden
    // overschreven worden en welke uit de snapshot komen — geen bevestigd Sportlink-contract.

    private static SportlinkMatchDetailsSnapshot MaakTestSnapshot() => new(
        AgeClassCode: "001",
        Duration: 105,
        MatchStatus: "SCHEDULED",
        ExternalMatchId: 69,
        MatchDate: new SportlinkMatchDateRaw("2026-09-27", "10:30:00"),
        Field: new SportlinkFieldRaw("BBCF989-OUTDOOR_FIELD-6", "1.0", 0),
        MatchField: new SportlinkMatchField { FacilityId = "BBCF989" },
        Sport: new SportlinkSportRaw("SOCCER-VE-AL/SUNDAY"),
        Teams: new SportlinkTeamsRaw(
            new SportlinkTeamRaw("TEST 1", "T2010269033"),
            new SportlinkTeamRaw("TEST 2", "T2010269034")),
        Result: new SportlinkResultRaw(null, null),
        MatchDetails: new SportlinkMatchDetailsFieldsRaw(
            new SportlinkEditableFieldRaw("Oefenwedstrijd"),
            new SportlinkMatchDetailsHomeRaw(new SportlinkEditableFieldRaw(null))));

    [Fact]
    public void BuildMatchChangeRequestBody_OverschrijftAlleenDatumTijdFacilityEnToelichting_RestKomtUitSnapshot()
    {
        var body = SportlinkWedstrijdDetailsBody.BuildMatchChangeRequestBody(
            TestPublicMatchId, MaakTestSnapshot(),
            nieuweDatum: new DateOnly(2026, 10, 4), nieuweStartTijd: new TimeOnly(11, 0), nieuweFacilityId: "BBCF990",
            toelichting: "Veld is niet beschikbaar door onderhoud");

        var json = JsonSerializer.Serialize(body);

        // Gewijzigde velden...
        json.Should().Contain("\"MatchDate\":\"2026-10-04\"")
            .And.Contain("\"StartTime\":\"11:00:00\"")
            .And.Contain("\"FacilityId\":\"BBCF990\"")
            .And.Contain("\"MatchChangeRequestRemarks\":\"Veld is niet beschikbaar door onderhoud\"");
        // ...de rest komt ongewijzigd van de snapshot, niet van een lokale aanname — bewijst dat
        // teamnamen/omschrijving/veld-id niet verloren gaan.
        json.Should().Contain("TEST 1").And.Contain("TEST 2").And.Contain("Oefenwedstrijd")
            .And.Contain("SOCCER-VE-AL/SUNDAY")
            .And.Contain("\"FieldId\":\"BBCF989-OUTDOOR_FIELD-6\"");
        json.Should().Contain($"\"PublicMatchId\":\"{TestPublicMatchId}\"");
    }

    [Fact]
    public void BuildMatchChangeRequestBody_GeenNieuweWaarden_ValtVolledigTerugOpSnapshot()
    {
        var body = SportlinkWedstrijdDetailsBody.BuildMatchChangeRequestBody(
            TestPublicMatchId, MaakTestSnapshot(),
            nieuweDatum: null, nieuweStartTijd: null, nieuweFacilityId: null,
            toelichting: "Toelichting");

        var json = JsonSerializer.Serialize(body);

        json.Should().Contain("\"MatchDate\":\"2026-09-27\"")
            .And.Contain("\"StartTime\":\"10:30:00\"")
            .And.Contain("\"FacilityId\":\"BBCF989\"");
    }

    // ── Golden-tests body-opbouw (#1626): alle 22 MatchData-velden gevuld met herkenbare, unieke
    // waarden, zodat een veldverwisseling in de (gedeelde) body-opbouw direct zichtbaar wordt. ──

    private const string GoldenSnapshotJson = """
        {
            "AgeClassCode": "AGE-A",
            "Duration": 111,
            "MatchStatus": "STATUS-A",
            "ExternalMatchId": 4242,
            "MatchDate": {"Date": "2030-01-02", "StartTime": "09:15:00"},
            "Field": {"FieldId": "FIELD-SNAP", "FieldSize": 2.0, "FieldOffset": 7},
            "MatchField": {"FacilityId": "FAC-SNAP"},
            "Sport": {"IdTag": "SPORT-TAG"},
            "Teams": {
                "Home": {"TeamName": "THUIS-NAAM", "PublicTeamId": "T-HOME"},
                "Away": {"TeamName": "UIT-NAAM", "PublicTeamId": "T-AWAY"}
            },
            "Result": {"HomeScore": 3, "AwayScore": 5},
            "MatchDetails": {
                "Description": {"Value": "OMSCHRIJVING"},
                "MatchDetailsHome": {"AssemblyTime": {"Value": "08:45"}}
            }
        }
        """;

    private const string GOLDEN_CHANGEREQUEST_OVERSCHREVEN =
        """
        {"ConfirmationNeeded":null,"IsForceUpdate":false,"IsMatchChangeRequestMandatory":true,"IsOwnFacility":true,"IsPlannableByClub":false,"IsSuccess":false,"PublicApplicantId":"","PublicMatchId":"PUBLIC-MATCH","MatchData":{"AgeClassCode":"AGE-A","AssemblyTime":"08:45","AwayScore":5,"AwayTeam":"UIT-NAAM","DepartureTime":null,"Description":"OMSCHRIJVING","Drivers":"","Duration":111,"ExternalMatchId":4242,"FacilityId":"FAC-NIEUW","FieldId":"FIELD-SNAP","FieldOffset":7,"FieldSize":"2.0","HomeScore":3,"HomeTeam":"THUIS-NAAM","MatchChangeRequestRemarks":"TOELICHTING","MatchDate":"2031-03-04","MatchStatus":"STATUS-A","PublicAwayTeamId":"T-AWAY","PublicHomeTeamId":"T-HOME","SportIdTag":"SPORT-TAG","StartTime":"14:30:00"}}
        """;
    private const string GOLDEN_CHANGEREQUEST_SNAPSHOT =
        """
        {"ConfirmationNeeded":null,"IsForceUpdate":false,"IsMatchChangeRequestMandatory":true,"IsOwnFacility":true,"IsPlannableByClub":false,"IsSuccess":false,"PublicApplicantId":"","PublicMatchId":"PUBLIC-MATCH","MatchData":{"AgeClassCode":"AGE-A","AssemblyTime":"08:45","AwayScore":5,"AwayTeam":"UIT-NAAM","DepartureTime":null,"Description":"OMSCHRIJVING","Drivers":"","Duration":111,"ExternalMatchId":4242,"FacilityId":"FAC-SNAP","FieldId":"FIELD-SNAP","FieldOffset":7,"FieldSize":"2.0","HomeScore":3,"HomeTeam":"THUIS-NAAM","MatchChangeRequestRemarks":"TOELICHTING","MatchDate":"2030-01-02","MatchStatus":"STATUS-A","PublicAwayTeamId":"T-AWAY","PublicHomeTeamId":"T-HOME","SportIdTag":"SPORT-TAG","StartTime":"09:15:00"}}
        """;
    private const string GOLDEN_PUT_OVERSCHREVEN =
        """
        {"ConfirmationNeeded":null,"IsForceUpdate":true,"IsMatchChangeRequestMandatory":false,"IsOwnFacility":true,"IsPlannableByClub":false,"IsSuccess":false,"PublicApplicantId":"","PublicMatchId":"PUBLIC-MATCH","MatchData":{"AgeClassCode":"AGE-A","AssemblyTime":"08:45","AwayScore":5,"AwayTeam":"UIT-NAAM","DepartureTime":null,"Description":"OMSCHRIJVING","Drivers":"","Duration":111,"ExternalMatchId":4242,"FacilityId":"FAC-SNAP","FieldId":"FIELD-NIEUW","FieldOffset":9,"FieldSize":"3.0","HomeScore":3,"HomeTeam":"THUIS-NAAM","MatchChangeRequestRemarks":"","MatchDate":"2030-01-02","MatchStatus":"STATUS-A","PublicAwayTeamId":"T-AWAY","PublicHomeTeamId":"T-HOME","SportIdTag":"SPORT-TAG","StartTime":"09:15:00"}}
        """;
    private const string GOLDEN_PUT_SNAPSHOT =
        """
        {"ConfirmationNeeded":null,"IsForceUpdate":false,"IsMatchChangeRequestMandatory":false,"IsOwnFacility":true,"IsPlannableByClub":false,"IsSuccess":false,"PublicApplicantId":"","PublicMatchId":"PUBLIC-MATCH","MatchData":{"AgeClassCode":"AGE-A","AssemblyTime":"08:45","AwayScore":5,"AwayTeam":"UIT-NAAM","DepartureTime":null,"Description":"OMSCHRIJVING","Drivers":"","Duration":111,"ExternalMatchId":4242,"FacilityId":"FAC-SNAP","FieldId":"FIELD-SNAP","FieldOffset":7,"FieldSize":"2","HomeScore":3,"HomeTeam":"THUIS-NAAM","MatchChangeRequestRemarks":"","MatchDate":"2030-01-02","MatchStatus":"STATUS-A","PublicAwayTeamId":"T-AWAY","PublicHomeTeamId":"T-HOME","SportIdTag":"SPORT-TAG","StartTime":"09:15:00"}}
        """;

    private static SportlinkMatchDetailsSnapshot MaakGoldenSnapshot() => new(
        AgeClassCode: "AGE-A",
        Duration: 111,
        MatchStatus: "STATUS-A",
        ExternalMatchId: 4242,
        MatchDate: new SportlinkMatchDateRaw("2030-01-02", "09:15:00"),
        Field: new SportlinkFieldRaw("FIELD-SNAP", "2.0", 7),
        MatchField: new SportlinkMatchField { FacilityId = "FAC-SNAP" },
        Sport: new SportlinkSportRaw("SPORT-TAG"),
        Teams: new SportlinkTeamsRaw(
            new SportlinkTeamRaw("THUIS-NAAM", "T-HOME"),
            new SportlinkTeamRaw("UIT-NAAM", "T-AWAY")),
        Result: new SportlinkResultRaw(3, 5),
        MatchDetails: new SportlinkMatchDetailsFieldsRaw(
            new SportlinkEditableFieldRaw("OMSCHRIJVING"),
            new SportlinkMatchDetailsHomeRaw(new SportlinkEditableFieldRaw("08:45"))));

    [Fact]
    public void BuildMatchChangeRequestBody_Golden_VolledigGevuldeSnapshotMetAlleOverschrijvingen()
    {
        var body = SportlinkWedstrijdDetailsBody.BuildMatchChangeRequestBody(
            "PUBLIC-MATCH", MaakGoldenSnapshot(),
            nieuweDatum: new DateOnly(2031, 3, 4), nieuweStartTijd: new TimeOnly(14, 30), nieuweFacilityId: "FAC-NIEUW",
            toelichting: "TOELICHTING");

        JsonSerializer.Serialize(body).Should().Be(GOLDEN_CHANGEREQUEST_OVERSCHREVEN);
    }

    [Fact]
    public void BuildMatchChangeRequestBody_Golden_VolledigGevuldeSnapshotZonderOverschrijvingen()
    {
        var body = SportlinkWedstrijdDetailsBody.BuildMatchChangeRequestBody(
            "PUBLIC-MATCH", MaakGoldenSnapshot(),
            nieuweDatum: null, nieuweStartTijd: null, nieuweFacilityId: null, toelichting: "TOELICHTING");

        JsonSerializer.Serialize(body).Should().Be(GOLDEN_CHANGEREQUEST_SNAPSHOT);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UpdateFieldAsync_Golden_VolledigGevuldeSnapshotMetVeldOverschrijvingen(bool overschrijf)
    {
        string? capturedBody = null;
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDetails") == true)
            {
                capturedBody = req.Content?.ReadAsStringAsync().GetAwaiter().GetResult() ?? "";
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(GoldenSnapshotJson);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.UpdateFieldAsync(TestFunctioneleRol, "PUBLIC-MATCH",
            overschrijf ? "FIELD-NIEUW" : null, overschrijf ? "3.0" : null, overschrijf ? 9 : null, isForceUpdate: overschrijf);

        capturedBody.Should().Be(overschrijf ? GOLDEN_PUT_OVERSCHREVEN : GOLDEN_PUT_SNAPSHOT);
    }

    // ── ParseMatchChangeValidatie (#995, epic #986) — ONBEVESTIGDE responsvorm, zie issue #995 ──

    [Fact]
    public void ParseMatchChangeValidatie_ConfirmationNeededNull_GeeftFalseEnLegeLijst()
    {
        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie("""{"ConfirmationNeeded": null}""");

        result.Should().NotBeNull();
        result!.ConfirmationNeeded.Should().BeFalse();
        result.ValidationResultMessages.Should().BeEmpty();
        result.HasBlockingMessages.Should().BeFalse();
    }

    [Fact]
    public void ParseMatchChangeValidatie_ConfirmationNeededOntbreekt_GeeftFalseEnLegeLijst()
    {
        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie("""{"IsSuccess": true}""");

        result.Should().NotBeNull();
        result!.ConfirmationNeeded.Should().BeFalse();
    }

    [Fact]
    public void ParseMatchChangeValidatie_MetKaleStringMeldingen_ParsedZeAllemaal()
    {
        var json = """
            {"ConfirmationNeeded": {
                "ValidationResultMessages": ["Datum ligt buiten de deadline", "Tegenstander moet akkoord gaan"],
                "HasBlockingMessages": true
            }}
            """;

        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie(json);

        result.Should().NotBeNull();
        result!.ConfirmationNeeded.Should().BeTrue();
        result.ValidationResultMessages.Should().BeEquivalentTo(
            "Datum ligt buiten de deadline", "Tegenstander moet akkoord gaan");
        result.HasBlockingMessages.Should().BeTrue();
    }

    [Fact]
    public void ParseMatchChangeValidatie_MetObjectMeldingenViaMessageOfDescription_ParsedZeAllemaal()
    {
        // Elementvorm onbekend (issue #995) — deze test legt de defensieve aanname vast: een
        // object-element met "Message" of "Description" wordt ook herkend, niet alleen een kale string.
        var json = """
            {"ConfirmationNeeded": {
                "ValidationResultMessages": [
                    {"Message": "Melding via Message-veld"},
                    {"Description": "Melding via Description-veld"}
                ],
                "HasBlockingMessages": false
            }}
            """;

        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie(json);

        result.Should().NotBeNull();
        result!.ConfirmationNeeded.Should().BeTrue();
        result.ValidationResultMessages.Should().BeEquivalentTo(
            "Melding via Message-veld", "Melding via Description-veld");
        result.HasBlockingMessages.Should().BeFalse();
    }

    [Fact]
    public void ParseMatchChangeValidatie_HasBlockingMessagesOpToplevel_WordtOokHerkend()
    {
        // Positie van HasBlockingMessages niet bevestigd — deze test legt de fallback naar
        // toplevel vast (naast de primaire, geneste locatie onder ConfirmationNeeded).
        var json = """{"ConfirmationNeeded": {"ValidationResultMessages": []}, "HasBlockingMessages": true}""";

        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie(json);

        result.Should().NotBeNull();
        result!.HasBlockingMessages.Should().BeTrue();
    }

    [Fact]
    public void ParseMatchChangeValidatie_OnherkenbareJson_GeeftNull()
    {
        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie("dit is geen json");

        result.Should().BeNull();
    }

    // ── #1320: vier toplevel booleans (IsSuccess/IsMatchChangeRequestMandatory/IsOwnFacility/
    // IsForceUpdate), gezien bij de oefenwedstrijd-trace van 2026-09-26 — GEEN bewijs voor de
    // verplichte-wijzigingsverzoek-vorm ──

    [Fact]
    public void ParseMatchChangeValidatie_ToplevelBooleans_WordenAllevierGeparsed()
    {
        var json = """
            {
                "IsSuccess": false,
                "IsMatchChangeRequestMandatory": false,
                "IsOwnFacility": true,
                "IsForceUpdate": true,
                "ConfirmationNeeded": {"ValidationResultMessages": [], "HasBlockingMessages": false}
            }
            """;

        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie(json);

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeFalse();
        result.IsMatchChangeRequestMandatory.Should().BeFalse();
        result.IsOwnFacility.Should().BeTrue();
        result.IsForceUpdate.Should().BeTrue();
    }

    [Fact]
    public void ParseMatchChangeValidatie_ToplevelBooleansOntbreken_GevenNullNooitEenGok()
    {
        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie("""{"ConfirmationNeeded": null}""");

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeNull();
        result.IsMatchChangeRequestMandatory.Should().BeNull();
        result.IsOwnFacility.Should().BeNull();
        result.IsForceUpdate.Should().BeNull();
    }

    [Fact]
    public void ParseMatchChangeValidatie_ToplevelBooleanIsGeenBoolean_GeeftNullNooitEenGok()
    {
        // Defensief: een onverwacht type (hier een string) op een van de vier velden mag niet
        // stilzwijgend als true/false geïnterpreteerd worden.
        var result = SportlinkMatchChangeValidatieLezer.ParseMatchChangeValidatie("""{"IsSuccess": "ja"}""");

        result.Should().NotBeNull();
        result!.IsSuccess.Should().BeNull();
    }

    // ── #997: oefenwedstrijd aanmaken (ClubMatch) — scaffolding, bewust beperkte scope ──

    [Fact]
    public async Task BestaandeMutatiePaden_GebruikenNogSteedsHttpMethodPut_RegressietestVoorGeneriekeHttpMethodParameter()
    {
        // #997 generaliseerde de gedeelde verzendmethode (voorheen uitsluitend PUT) met een
        // optionele HttpMethod-parameter (default Put) om ook CreateClubMatchAsync (POST) te kunnen
        // versturen. Deze test bewijst dat de drie bestaande mutatiepaden (#992 kleedkamers, #993
        // veld, #996 change-request-actie) ongewijzigd HttpMethod.Put blijven gebruiken.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var capturedMethods = new List<(string Endpoint, HttpMethod Method)>();
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
            {
                capturedMethods.Add(("UpdateMatchDressingRooms", req.Method));
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDetails") == true)
            {
                capturedMethods.Add(("UpdateMatchDetails", req.Method));
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            if (req.RequestUri?.AbsoluteUri.Contains("MatchChangeRequestAction") == true)
            {
                capturedMethods.Add(("MatchChangeRequestAction", req.Method));
                return JsonResponse(DressingRoomsSuccessResponse());
            }
            if (req.RequestUri?.AbsoluteUri.Contains("user/UserInfo") == true)
                return JsonResponse("""{"PublicPersonId": "P1"}""");
            // Snapshot-GET (UpdateFieldAsync haalt eerst het volledige record op) — moet ná de
            // specifiekere checks hierboven staan, anders vangt deze catch-all ze allemaal af.
            if (req.RequestUri?.AbsoluteUri.Contains("clubweb.sportlink.com") == true)
                return JsonResponse(MatchDetailsSnapshotResponse());
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");
        await sut.UpdateFieldAsync(TestFunctioneleRol, TestPublicMatchId, "F1", "1.0", null, isForceUpdate: false);
        await sut.ActOnChangeRequestAsync(TestFunctioneleRol, "APPROVE", TestPublicMatchId, "REQ1", null);

        capturedMethods.Should().HaveCount(3);
        capturedMethods.Should().OnlyContain(x => x.Method == HttpMethod.Put);
    }

    // ── forceDryRun code-lock ingetrokken door de eigenaar (#997, #1319) ──
    // De eigenaar heeft ClubMatchLiveBevestigd op 27-09-2026 op true gezet na een live
    // netwerktrace. CreateClubMatchAsync volgt vanaf nu de gewone club-instelling sportlinkDryRun,
    // net als AssignOfficialsAsync/RequestMatchChangeAsync hierboven.

    [Fact]
    public async Task CreateClubMatchAsync_IsDryRunTrue_BlijftGesimuleerd()
    {
        // isDryRun: () => true — de club-instelling staat op dry-run, dus mag er geen echte POST
        // naar het ClubMatch-endpoint gaan.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("clubmatch/ClubMatch"))
                throw new InvalidOperationException("Bij isDryRun()==true mag er nooit een echte POST verstuurd worden.");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => true);

        var aanvraag = TestAanvraag();

        var result = await sut.CreateClubMatchAsync(TestFunctioneleRol, aanvraag);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeTrue();
        result.Data.IsForcedDryRun.Should().BeFalse("de code-lock is per #1319 opgeheven — dit is nu een gewone club-instelling-dry-run");
        result.Data.IsSuccess.Should().BeTrue("een dry-run simuleert een geslaagde mutatie");
        result.Data.PublicMatchId.Should().BeNull("bij een dry-run is er geen echte Sportlink-respons om PublicMatchId uit te lezen");
        aangeroepenUrls.Should().Contain(url => url.Contains("idm.sportlink.com"), "token-refresh moet wél echt gebeuren");
        aangeroepenUrls.Should().NotContain(url => url.Contains("clubmatch/ClubMatch"));
    }

    [Fact]
    public async Task CreateClubMatchAsync_IsDryRunFalseEnLiveBevestigd_StuurtEenEchtePost()
    {
        // isDryRun: () => false — sinds #1319 (ClubMatchLiveBevestigd=true) stuurt
        // CreateClubMatchAsync nu een ECHTE POST en leest PublicMatchId uit de respons.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var aangeroepenUrls = new List<string>();
        var client = MakeClient(req =>
        {
            aangeroepenUrls.Add(req.RequestUri!.AbsoluteUri);
            if (req.RequestUri.AbsoluteUri.Contains("idm.sportlink.com"))
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri.AbsoluteUri.Contains("clubmatch/ClubMatch"))
                return JsonResponse("""{"IsSuccess": true, "PublicMatchId": "M-TEST-123"}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var aanvraag = TestAanvraag();

        var result = await sut.CreateClubMatchAsync(TestFunctioneleRol, aanvraag);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.IsDryRun.Should().BeFalse();
        result.Data.IsForcedDryRun.Should().BeFalse();
        result.Data.IsSuccess.Should().BeTrue();
        result.Data.PublicMatchId.Should().Be("M-TEST-123");
        aangeroepenUrls.Should().Contain(url => url.Contains("clubmatch/ClubMatch"),
            "sinds #1319 (ClubMatchLiveBevestigd=true) stuurt deze mutatie een echte POST");
    }

    /// <summary>Fictieve aanvraag in de vorm die Sportlinks eigen formulier verstuurt (#1427).</summary>
    private static SportlinkClubMatchAanvraag TestAanvraag() => new(
        MatchDate: new DateOnly(2026, 10, 4),
        StartTime: new TimeOnly(12, 0),
        Duration: 90,
        ExternalMatchId: 12345678,
        Description: "Oefenwedstrijd",
        HomeTeam: "TEST1",
        AwayTeam: "TEST2",
        PublicTeamId: "T2010269033",
        AgeClassCode: "001",
        SportIdTag: "SOCCER-VE-AL/FRIDAY",
        IsHomeMatch: true,
        FacilityId: "F1",
        SubFacilityId: "F1-2");

    [Fact]
    public void BuildClubMatchBody_GelijkAanLiveTraceVanSportlinksEigenFormulier()
    {
        // #1427: Sportlink Club gaf HTTP 200 + PublicMatchId op precies deze vorm (console-trace
        // 01-10-2026). De vorige, gereverse-engineerde vorm (MatchDate met tijd, geen StartTime,
        // dataservice-teamcode als PublicHomeTeamId) gaf HTTP 602.
        var json = JsonSerializer.Serialize(SportlinkMutatieBodies.BuildClubMatchBody(TestAanvraag()));

        json.Should().Contain("\"MatchDate\":\"2026-10-04\"").And.Contain("\"StartTime\":\"12:00:00\"");
        json.Should().Contain("\"HomeTeam\":\"TEST1\"").And.Contain("\"AwayTeam\":\"TEST2\"");
        json.Should().Contain("\"PublicHomeTeamId\":\"T2010269033\"").And.Contain("\"PublicAwayTeamId\":\"T2010269033\"");
        json.Should().Contain("\"AgeClassCode\":\"001\"").And.Contain("\"SportIdTag\":\"SOCCER-VE-AL/FRIDAY\"");
        json.Should().Contain("\"ExternalMatchId\":12345678").And.Contain("\"Duration\":90");
        json.Should().Contain("\"HomeResult\":-1").And.Contain("\"AwayResult\":-1");
        json.Should().Contain("\"IsHomeMatch\":true");
        json.Should().Contain("\"FacilityId\":\"F1\"").And.Contain("\"SubFacilityId\":\"F1-2\"");
        json.Should().Contain("\"FieldSize\":\"1.0\"").And.Contain("\"FieldOffset\":\"0\"");
        json.Should().NotContain("FieldId", "dat veld bestaat niet in Sportlinks body");
    }

    [Fact]
    public async Task GetClubMatchContextAsync_LiveVorm_ParseertAlleVierLijsten()
    {
        // #1427: fixtures in de live vastgestelde vorm (veldnamen echt, waarden fictief).
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            var url = req.RequestUri!.AbsoluteUri;
            if (url.Contains("idm.sportlink.com")) return JsonResponse(TokenResponse(FictieveAccessToken));
            if (url.Contains("ClubMatchDefaults"))
                return JsonResponse("""{"ExternalMatchId":7,"Description":"Oefenwedstrijd","PublicHomeTeamId":"T1","SportIdTag":"SOCCER-VE-AL/FRIDAY","IsHomeMatch":true,"FacilityId":"F1","SubFacilityId":"F1-1","FieldSize":"1.0","FieldOffset":0,"AgeClassCode":"001"}""");
            if (url.Contains("PickListsTeams"))
                return JsonResponse("""{"ClubTeams":[{"Id":"T1","TeamName":"35+4","Description":"35+4 - Mannen","ExternalSportId":"SOCCER-VE-AL","SportTag":"FRIDAY"}]}""");
            if (url.Contains("PickListsLocation?SearchClubId="))
                return JsonResponse("""{"IsFacilityOptionVisible":true,"Facilities":[{"FacilityId":"F1","NormalizedName":"Sportpark Oost","IsDefault":true,"Name":null,"Fields":[{"SubFacilityId":"F1-OUTDOOR_FIELD-6","Name":"veld 5","NormalizedName":"veld 5"}]}]}""");
            if (url.Contains("PickListsMatchInformation"))
                return JsonResponse("""{"Activities":[{"Id":"SOCCER-VE-AL","Tag":"FRIDAY","IdTag":"SOCCER-VE-AL/FRIDAY","Description":"Veld - Vrijdag"}],"AgeClasses":[{"Id":"001","Description":"Senioren (M)"}]}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetClubMatchContextAsync(TestFunctioneleRol);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.Defaults.ExternalMatchId.Should().Be(7);
        result.Data.Defaults.FieldOffset.Should().Be("0", "Sportlink geeft een getal terug, de body verwacht een string");
        result.Data.Teams.Should().ContainSingle().Which.Id.Should().Be("T1");
        result.Data.Facilities.Should().ContainSingle().Which.Fields.Should().ContainSingle().Which.SubFacilityId.Should().Be("F1-OUTDOOR_FIELD-6");
        result.Data.Activities.Should().ContainSingle().Which.IdTag.Should().Be("SOCCER-VE-AL/FRIDAY");
        result.Data.AgeClasses.Should().ContainSingle().Which.Id.Should().Be("001");
    }

    [Fact]
    public async Task PutMutationAsync_ResponseBevatPublicMatchId_WordtGemaptNaarMutationResult()
    {
        // Parserfixture voor de ClubMatch-aanmaak-respons {"PublicMatchId":"M123","IsSuccess":true}
        // (#997). Getest via een bestaand mutatiepad (UpdateDressingRoomsAsync) omdat de generieke
        // responsparsing endpoint-onafhankelijk is. Dit test geen live Sportlink-aanroep.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("UpdateMatchDressingRooms") == true)
                return JsonResponse("""{"PublicMatchId": "M123", "IsSuccess": true}""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.UpdateDressingRoomsAsync(TestFunctioneleRol, TestPublicMatchId, "10", "6", "9");

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.PublicMatchId.Should().Be("M123");
    }

    [Fact]
    public async Task GetClubMatchPickListsAsync_RedelijkeFixture_ParseertTeamsEnLocations()
    {
        // Read-only en persoonsgegevensvrij (teams/locaties, geen personen) — anders dan
        // CreateClubMatchAsync dus GEEN forceDryRun-lock, deze aanroep gaat "echt" (tegen de fake
        // HttpClient) naar Sportlink. Fixture-vorm is ONBEVESTIGD (#997) — kale array voor Teams,
        // genest onder "Items" voor Locations, om beide envelope-vormen te dekken.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("PickListsTeams") == true)
                return JsonResponse("""
                    [
                        {"Id": "T1", "Name": "JO10-1"},
                        {"Id": "T2", "Name": "JO10-2"}
                    ]
                    """);
            if (req.RequestUri?.AbsoluteUri.Contains("PickListsLocation") == true)
                return JsonResponse("""
                    {"Items": [
                        {"FacilityId": "F1", "FacilityName": "Sportpark Oost"}
                    ]}
                    """);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetClubMatchPickListsAsync(TestFunctioneleRol);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.Teams.Should().HaveCount(2);
        result.Data.Teams.Should().ContainEquivalentOf(new SportlinkPickListItem("T1", "JO10-1"));
        result.Data.Locations.Should().ContainSingle().Which.Should().BeEquivalentTo(new SportlinkPickListItem("F1", "Sportpark Oost"));
    }

    [Fact]
    public async Task GetClubMatchPickListsAsync_TeamlijstOnherkenbaar_HaaltLocatiesToch()
    {
        // #1427: live gaf PickListsTeams 200 met een onherkende vorm, waarna PickListsLocation
        // nooit werd aangeroepen en FacilityId altijd leeg bleef. De locatielijst staat nu los.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("PickListsTeams") == true)
                return JsonResponse("""{"A": [1], "B": [2]}""");
            if (req.RequestUri?.AbsoluteUri.Contains("PickListsLocation") == true)
                return JsonResponse("""[{"FacilityId": "F1", "FacilityName": "Sportpark Oost"}]""");
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetClubMatchPickListsAsync(TestFunctioneleRol);

        result.Status.Should().Be(SportlinkClubCallStatus.Ok);
        result.Data!.Teams.Should().BeEmpty();
        result.Data.Locations.Should().ContainSingle().Which.Id.Should().Be("F1");
    }

    [Fact]
    public async Task GetClubMatchPickListsAsync_OnbekendeEnvelopeMetEenArray_ParseertDieArray()
    {
        // #1427: de envelope-naam is onbevestigd — precies één array-property is de lijst.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("PickListsLocation") == true)
                return JsonResponse("""{"Total": 1, "Facility": [{"FacilityId": "F1", "FacilityName": "Sportpark Oost"}]}""");
            return JsonResponse("[]");
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);

        var result = await sut.GetClubMatchPickListsAsync(TestFunctioneleRol);

        result.Data!.Locations.Should().ContainSingle().Which.Id.Should().Be("F1");
    }

    [Fact]
    public void BeschrijfJsonStructuur_ToontNamenEnSoortenNooitWaarden()
    {
        var root = JsonDocument.Parse("""{"Geheim": "waarde-x", "Lijst": [1, 2, 3]}""").RootElement;

        var structuur = SportlinkJsonHulp.BeschrijfJsonStructuur(root);

        structuur.Should().Be("Object{Geheim:String,Lijst:Array[3]}");
        structuur.Should().NotContain("waarde-x");
    }

    [Fact]
    public async Task CreateClubMatchAsync_AfwijzingZonderViolations_GeeftSportlinkMessageTerug()
    {
        // #1427: live gaf ClubMatch HTTP 602 zonder Violations; de GUI toonde dan alleen
        // "afgewezen". Sportlinks Message moet als reden doorkomen.
        var tokenStore = new FakeSportlinkClubTokenStore(FictieveRefreshToken);
        var client = MakeClient(req =>
        {
            if (req.RequestUri?.AbsoluteUri.Contains("idm.sportlink.com") == true)
                return JsonResponse(TokenResponse(FictieveAccessToken));
            if (req.RequestUri?.AbsoluteUri.Contains("clubmatch/ClubMatch") == true)
                return new HttpResponseMessage((HttpStatusCode)602)
                {
                    Content = new StringContent("""{"Error": true, "Status": "602", "Message": "no valid entity key found"}""",
                        System.Text.Encoding.UTF8, "application/json")
                };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var sut = new SportlinkClubClient(client, tokenStore, NullLogger<SportlinkClubClient>.Instance, isDryRun: () => false);
        var aanvraag = TestAanvraag();

        var result = await sut.CreateClubMatchAsync(TestFunctioneleRol, aanvraag);

        result.Data!.IsSuccess.Should().BeFalse();
        result.Data.Violations.Should().ContainSingle().Which.Should().Be("Sportlink 602: no valid entity key found");
    }

    [Fact]
    public void ParsePickListItem_OnbekendeVeldnamen_GeeftNullTerug()
    {
        // Defensief pad: onherkenbare/onbekende veldnamen mogen geen exception geven, alleen null.
        var element = JsonDocument.Parse("""{"SomeOtherField": "x"}""").RootElement;

        var item = SportlinkJsonHulp.ParsePickListItem(element);

        item.Id.Should().BeNull();
        item.Naam.Should().BeNull();
    }
}

/// <summary>
/// Test-logger helper voor LogtNooitDeTokenwaarde-test.
/// </summary>
internal sealed class TestLogger : Microsoft.Extensions.Logging.ILogger<SportlinkClubClient>
{
    public List<string> AllLogs { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;

    public void Log<TState>(
        Microsoft.Extensions.Logging.LogLevel logLevel,
        Microsoft.Extensions.Logging.EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var msg = formatter(state, exception);
        AllLogs.Add(msg);
    }
}
