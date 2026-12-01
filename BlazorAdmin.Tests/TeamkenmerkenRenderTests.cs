using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using AwesomeAssertions;
using BlazorAdmin.Pages;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Planner.Shared.Teamrooster;
using Xunit;

namespace BlazorAdmin.Tests;

public class TeamkenmerkenRenderTests
{
    [Fact]
    public async Task GerenderdePagina_ToontDeFasehistorieHandmatigeAfwijkingEnControlefilter()
    {
        var eerste = new TeamFaseIndelingDto
        {
            Fase = 1, Competitie = "Onder 13", Klasse = "Hoofdklasse", Categorie = "A",
            CategorieBron = "sportlink", Definitief = true
        };
        var tweede = new TeamFaseIndelingDto
        {
            Fase = 2, Competitie = "Onder 13", Klasse = "1e klasse", Categorie = "B", CategorieBron = "sportlink",
            KalenderRegio = "Oost", RegioBron = "sportlink", OrganiserendDistrict = "District Oost", Definitief = true
        };
        var overzicht = new TeamKenmerkenOverzicht
        {
            Seizoen = "2026/2027", Seizoenen = ["2026/2027"], ClubRegio = "West",
            Teams = [new() { TeamId = 7, Teamnaam = "ALLSTARS JO13-1", Categorie = "A", CategorieBron = "handmatig",
                EffectieveCategorie = "A", EffectieveRegio = "Oost", RegioBron = "sportlink", TeControleren = true,
                ActieveIndeling = tweede, Historie = [tweede, eerste] }]
        };
        using var client = new HttpClient(new Antwoord(overzicht)) { BaseAddress = new Uri("http://localhost/") };
        var gebruiker = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "Wedstrijdzaken")], "Test"));
        await using var services = new ServiceCollection()
            .AddLogging().AddAuthorizationCore()
            .AddCascadingValue(_ => Task.FromResult(new AuthenticationState(gebruiker)))
            .AddSingleton(new ClubSelectorService(new Js())).AddSingleton(new TeamsApiClient(new AdminApiTransport(client)))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<Teamkenmerken>()).ToHtmlString());

        html.Should().Contain("ALLSTARS JO13-1").And.Contain("Hoofdklasse").And.Contain("1e klasse")
            .And.Contain("Fase 1").And.Contain("Fase 2").And.Contain("District Oost")
            .And.Contain("KNVB-kalenders vergelijken").And.Contain("knvb-kalender?seizoen=2026%2F2027")
            .And.Contain("Sportlink indien bekend, anders clubstandaard")
            .And.Contain("Dekking van de teamindelingen (1)").And.Contain("Handmatig afwijkend")
            .And.Contain("Te controleren").And.Contain("Gevonden B (Sportlink)").And.Contain("Volg clubstandaard");
    }

    private sealed class Antwoord(TeamKenmerkenOverzicht overzicht) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken token)
        {
            req.RequestUri!.AbsolutePath.Should().Be("/api/beheer/teams/kalenderinstellingen");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(overzicht) });
        }
    }

    private sealed class Js : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) =>
            throw new InvalidOperationException(identifier);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args) =>
            throw new InvalidOperationException(identifier);
    }
}
