using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Planner.Shared;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Sync;
using Planner.Shared.Teamrooster;
using Xunit;

namespace FunctionApp.Tests.Sync;

/// <summary>Gedeelde ketenproef: teamindeling verschijnt eerder dan programma en wedstrijdbewijs.</summary>
internal sealed class TeamFaseKetenFixtureTests : IDisposable
{
    private const int Teamcode = 820630, Basis = 92063000;
    private readonly string _team;
    private readonly string _accommodatie;
    private readonly string _seizoen;
    private readonly Fase[] _fasen;
    private readonly SportlinkFixtureServer _server = new();
    private readonly HttpClient _clubHttp;
    private readonly SportlinkClubClient _club;
    private int _clubGets;

    internal SeizoenRij Seizoen { get; }

    internal TeamFaseKetenFixtureTests(string team, string accommodatie)
    {
        _team = team;
        _accommodatie = accommodatie;
        var vandaag = NederlandseBedrijfsKlok.Vandaag();
        Seizoen = SeizoenKalender.Basis(7, vandaag).Single(s => s.Van <= vandaag && vandaag <= s.Tot);
        var startjaar = Seizoen.Van.Year;
        _seizoen = $"{startjaar}/{startjaar + 1}";
        _fasen = [
            new(1, new(startjaar, 9, 12), "Hoofdklasse", "A", "KNVB district West I", "West"),
            new(2, new(startjaar, 11, 14), "1e klasse", "B", "KNVB district Oost", "Oost"),
            new(3, new(startjaar + 1, 2, 13), "Divisie 3", "A", "KNVB district Noord", "Noord")
        ];
        _clubHttp = new HttpClient(new ClubAntwoord(LeesClub));
        var store = new Mock<ISportlinkClubTokenStore>();
        store.Setup(s => s.LeesRefreshToken(SportlinkEndpointCore.RolWedstrijdzaken)).Returns(() => Guid.NewGuid().ToString("N"));
        _club = new SportlinkClubClient(_clubHttp, store.Object, NullLogger<SportlinkClubClient>.Instance, () => true);
    }

    private sealed record Fase(int Nummer, DateOnly Datum, string Klasse, string Categorie, string District, string Regio)
    {
        internal int Poulecode => 86000 + Nummer;
        internal int Wedstrijdcode => Basis + Nummer;
        internal int Wedstrijdnummer => 8200 + Nummer;
        internal string Competitie => $"0{400 + Nummer} Onder 13 ({Nummer}e fase)";
        internal string Poule => Nummer.ToString();
    }

    internal async Task ControleerAsync(Func<string, ISportlinkClubClient, ILogger, Task<SyncUitkomst>> sync,
        Func<HttpRequest, FunctionContext, Task<IActionResult>> kenmerken, Func<HttpRequest, FunctionContext, Task<IActionResult>> rooster)
    {
        var log = new VeldenLogger();
        var context = new Mock<FunctionContext>();
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        context.Setup(c => c.InstanceServices).Returns(services);
        foreach (var (indelingen, duels) in new[] { (2, 2), (3, 2), (3, 3), (3, 3) })
        {
            Publiceer(indelingen, duels);
            var uitkomst = await sync(_server.BaseUrl, _club, log);
            Assert.Empty(uitkomst.MislukteFases);
            var aanvraag = Verzoek($"?seizoen={Uri.EscapeDataString(_seizoen)}");
            var overzicht = Antwoord<TeamKenmerkenOverzicht>(await kenmerken(aanvraag, context.Object));
            var team = Assert.Single(overzicht.Teams, t => t.Teamnaam == _team);
            var actueel = Assert.IsType<TeamFaseIndelingDto>(team.ActieveIndeling);
            Assert.Equal(indelingen, actueel.Fase);
            Assert.Equal(indelingen, team.Historie.Count(f => !f.Vervangen));
            foreach (var fase in _fasen.Take(duels)) ControleerHistorie(team, fase);
            if (indelingen > duels)
            {
                ControleerVoorProgramma(actueel);
                Assert.DoesNotContain(_server.Requests, r => r.Contains($"wedstrijdcode={_fasen[2].Wedstrijdcode}"));
            }
            else
            {
                Assert.Equal((_fasen[duels - 1].Categorie, _fasen[duels - 1].Regio), (team.EffectieveCategorie, team.EffectieveRegio));
            }
            if (duels == 3)
                ControleerVoorProgramma(Assert.Single(team.Historie, f => f.Vervangen && f.Fase == 3));
            Assert.Equal(duels == 3 ? 4 : indelingen, team.Historie.Count);
            Assert.Equal(2 * duels, _clubGets);
            Assert.Contains(_server.Requests, r => r.StartsWith("/wedstrijd-informatie?", StringComparison.Ordinal));
            var gekozen = Verzoek($"?weergave=speeldagen&teamId={team.TeamId}&wedstrijdcode={_fasen[1].Wedstrijdcode}");
            var historisch = Antwoord<TeamRoosterResponse>(await rooster(gekozen, context.Object));
            Assert.Equal((2, "B", "sportlink", "Oost"), (historisch.Fase, historisch.Categorie, historisch.CategorieBron, historisch.Regio));
        }
    }

    private static void ControleerHistorie(TeamKenmerkDto team, Fase fase)
    {
        var opgeslagen = Assert.Single(team.Historie, f => f.Fase == fase.Nummer && !f.Vervangen);
        Assert.True(opgeslagen.Definitief);
        Assert.Equal(fase.Nummer == 3 ? 2 : 1, opgeslagen.Versie);
        Assert.Equal((fase.Klasse, fase.Poule, fase.Categorie, fase.District, fase.Regio),
            (opgeslagen.Klasse, opgeslagen.Poule, opgeslagen.Categorie, opgeslagen.OrganiserendDistrict, opgeslagen.KalenderRegio));
        Assert.Equal(("sportlink", "sportlink"), (opgeslagen.CategorieBron, opgeslagen.RegioBron));
        Assert.Equal(fase.Wedstrijdcode, opgeslagen.Wedstrijdcode);
    }

    private void ControleerVoorProgramma(TeamFaseIndelingDto fase)
    {
        Assert.Equal((_fasen[2].Poulecode, _fasen[2].Klasse, _fasen[2].Poule), (fase.PouleCode, fase.Klasse, fase.Poule));
        Assert.True(fase.Definitief);
        Assert.Equal(1, fase.Versie);
        Assert.Null(fase.Wedstrijdcode);
        Assert.Null(fase.EersteDuel);
        Assert.Null(fase.OrganiserendDistrict);
        Assert.Equal("onbekend", fase.RegioBron);
        Assert.Contains(fase.CategorieBron, new[] { "knvb", "onbekend" });
        Assert.Equal(fase.CategorieBron == "knvb" ? "A" : null, fase.Categorie);
    }

    private static T Antwoord<T>(IActionResult resultaat) =>
        Assert.IsType<T>(Assert.IsType<OkObjectResult>(resultaat).Value);

    private static HttpRequest Verzoek(string query)
    {
        var aanvraag = new DefaultHttpContext().Request;
        aanvraag.QueryString = new(query);
        var principal = JsonSerializer.SerializeToUtf8Bytes(new { claims = new[] { new { typ = "roles", val = "admin" } } });
        aanvraag.Headers["X-MS-CLIENT-PRINCIPAL"] = Convert.ToBase64String(principal);
        return aanvraag;
    }

    private void Publiceer(int indelingen, int duels)
    {
        var programma = _fasen.Take(duels).ToList();
        _server.RespondWithJson("/teams", JsonSerializer.Serialize(_fasen.Take(indelingen).Select(f => new {
            teamcode = Teamcode, lokaleteamcode = 9603, poulecode = f.Poulecode, teamnaam = _team, competitienaam = f.Competitie,
            klasse = f.Klasse, poule = f.Poule, leeftijdscategorie = "Onder 13", geslacht = "M", kalespelsoort = "VE",
            spelsoort = "Veld", teamsoort = "bond", competitiesoort = "regulier", speeldag = "zaterdag", speeldagteam = _team
        })));
        _server.RespondWithJson("/programma", JsonSerializer.Serialize(programma.Select(f => new {
            wedstrijddatum = $"{f.Datum:yyyy-MM-dd}T10:00:00+0200", kaledatum = $"{f.Datum:yyyy-MM-dd} 00:00:00.00",
            wedstrijdcode = f.Wedstrijdcode, wedstrijdnummer = f.Wedstrijdnummer, thuisteam = _team, thuisteamid = Teamcode,
            uitteam = "Tegenstander JO13-1", uitteamid = 830630, teamnaam = _team, wedstrijd = $"{_team} - Tegenstander JO13-1",
            accommodatie = _accommodatie, veld = "Veld 1", aanvangstijd = "10:00", competitiesoort = "regulier",
            competitie = f.Competitie, klasse = f.Klasse, poule = f.Poule, status = "Te spelen"
        })));
        _server.RespondWithJson("/uitslagen", "[]");
        _server.RespondWithJson("/wedstrijd-informatie", req =>
        {
            var f = programma.Single(f => f.Wedstrijdcode.ToString() == req.QueryString["wedstrijdcode"]);
            return JsonSerializer.Serialize(new { wedstrijdinformatie = new {
                wedstrijdnummer = f.Wedstrijdnummer, wedstijdnummerintern = f.Wedstrijdcode, thuisteamid = Teamcode, thuisteam = _team,
                uitteamid = 830630, uitteam = "Tegenstander JO13-1", klasse = f.Klasse, poule = f.Poule, poulecode = f.Poulecode.ToString(),
                wedstrijddatum = f.Datum, wedstrijddatetime = $"{f.Datum:yyyy-MM-dd}T10:00:00",
                aanvangstijd = "10:00", categorie = f.Categorie, wedstrijdtype = "Nederlandse reguliere competitie"
            }, accommodatie = new { naam = _accommodatie } });
        });
    }

    private HttpResponseMessage LeesClub(HttpRequestMessage req)
    {
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(req.RequestUri!.Query);
        if (req.Method == HttpMethod.Post)
            return Json(new { access_token = Guid.NewGuid().ToString("N"), expires_in = 3600 });
        _clubGets++;
        var entity = req.Headers.GetValues("X-Navajo-Entity").Single();
        if (entity.EndsWith("MatchProgramOverview", StringComparison.Ordinal))
        {
            var f = _fasen.Single(f => f.Datum.ToString("yyyy-MM-dd") == query["DateFrom"]);
            return Json(new { Matches = new[] { new { ExternalMatchId = f.Wedstrijdnummer, PublicMatchId = $"M{f.Nummer}" } } });
        }
        Assert.Equal("competition/match/MatchCompetitionData", entity);
        var detail = _fasen.Single(f => $"M{f.Nummer}" == query["PublicMatchId"]);
        return Json(new { CompetitionData = new { OrganizingDistrictName = detail.District } });
    }

    private static HttpResponseMessage Json<T>(T waarde) => new(HttpStatusCode.OK) { Content = JsonContent.Create(waarde, options: new JsonSerializerOptions()) };

    private sealed class ClubAntwoord(Func<HttpRequestMessage, HttpResponseMessage> antwoord) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(antwoord(request));
    }

    public void Dispose()
    {
        _clubHttp.Dispose();
        _server.Dispose();
    }
}
