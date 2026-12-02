using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using FunctionApp.Postgres.Admin;
using FunctionApp.Postgres.Planner;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Autorisatie van de endpoints van het teamrooster (#2032), naast de algemene
/// <see cref="EndpointAutorisatieTests"/>: het rooster per speeldag en de teamkeuzelijst zijn leesbaar voor elke
/// ingelogde gebruiker, de teamkenmerken alleen voor beheerder of Wedstrijdzaken, en het bestaande
/// <c>GetTeamSchedule</c> zonder <c>weergave</c> blijft alleen voor beheerders. De poort wordt bewezen met de
/// testhaak <see cref="AdminEndpoint.PoortGepasseerdVoorTests"/>; er wordt geen database geraakt.
/// </summary>
public class TeamRoosterEndpointAutorisatieTests
{
    private sealed class Gepasseerd : IActionResult
    {
        public Task ExecuteResultAsync(ActionContext context) => Task.CompletedTask;
    }

    private static readonly string Gebruiker = Principal("user");
    private static readonly string Beheerder = Principal("admin");
    private static readonly string Wedstrijdzaken = Principal("Wedstrijdzaken");

    private static async Task<IActionResult> Roep(string? principal, Func<HttpRequest, FunctionContext, Task<IActionResult>> endpoint, string query = "")
    {
        var azure = Environment.GetEnvironmentVariable("WEBSITE_SITE_NAME");
        var bypass = Environment.GetEnvironmentVariable("LOCAL_AUTH_BYPASS");
        try
        {
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", "func-test-01");
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", null);
            AdminEndpoint.PoortGepasseerdVoorTests = _ => new Gepasseerd();

            var context = new DefaultHttpContext();
            if (principal != null)
                context.Request.Headers["X-MS-CLIENT-PRINCIPAL"] = principal;
            context.Request.Body = new MemoryStream();
            context.Request.QueryString = new QueryString(query);
            return await endpoint(context.Request, FunctieContext());
        }
        finally
        {
            Environment.SetEnvironmentVariable("WEBSITE_SITE_NAME", azure);
            Environment.SetEnvironmentVariable("LOCAL_AUTH_BYPASS", bypass);
            AdminEndpoint.PoortGepasseerdVoorTests = null;
        }
    }

    private static int? Status(IActionResult result) => (result as ObjectResult)?.StatusCode ?? (result as StatusCodeResult)?.StatusCode;

    private static Task<IActionResult> Rooster(HttpRequest r, FunctionContext c) => PlannerFunction.GetTeamSchedule(r, c);

    [Theory]
    [InlineData("user")]
    [InlineData("admin")]
    public async Task RoosterPerSpeeldag_IsLeesbaarVoorElkeIngelogdeRol(string rol)
        => (await Roep(Principal(rol), Rooster, "?weergave=speeldagen&teamId=1")).Should().BeOfType<Gepasseerd>();

    [Fact]
    public async Task RoosterPerSpeeldag_ZonderPrincipal_Geeft401()
        => (await Roep(null, Rooster, "?weergave=speeldagen&teamId=1")).Should().BeOfType<UnauthorizedResult>();

    [Fact]
    public async Task TeamSchedule_ZonderWeergave_BlijftAlleenVoorBeheerders()
    {
        Status(await Roep(Gebruiker, Rooster, "?team=JO13-1")).Should().Be(403);
        Status(await Roep(Gebruiker, Rooster, "?team=JO13-1&weergave=iets-anders")).Should().Be(403);
        (await Roep(Beheerder, Rooster, "?team=JO13-1")).Should().BeOfType<Gepasseerd>();
    }

    [Fact]
    public async Task Teamkeuzelijst_IsLeesbaarVoorElkeIngelogdeGebruiker()
    {
        (await Roep(Gebruiker, AdminTeamsFunction.Keuzelijst)).Should().BeOfType<Gepasseerd>();
        (await Roep(null, AdminTeamsFunction.Keuzelijst)).Should().BeOfType<UnauthorizedResult>();
    }

    public static IEnumerable<object[]> KenmerkenEndpoints() =>
    [
        ["grid", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)AdminTeamKenmerkenFunction.KalenderGrid],
        ["overzicht", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)AdminTeamKenmerkenFunction.KalenderOverzicht],
        ["fasekeuze", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)((r, c) => AdminTeamKenmerkenFunction.ZetFaseKeuze(r, 1, c))],
        ["faseovername", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)AdminTeamFaseOvernameFunction.Overname],
        ["kalenderregio", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)((r, c) => AdminTeamKenmerkenFunction.ZetKalenderRegio(r, 1, c))],
        ["get", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)AdminTeamKenmerkenFunction.Get],
        ["categorie", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)((r, c) => AdminTeamKenmerkenFunction.PutCategorie(r, 1, c))],
        ["snipperdag", (Func<HttpRequest, FunctionContext, Task<IActionResult>>)((r, c) => AdminTeamKenmerkenFunction.PutSnipperdag(r, 1, c))],
    ];

    [Theory]
    [MemberData(nameof(KenmerkenEndpoints))]
    public async Task Teamkenmerken_AlleenBeheerderOfWedstrijdzaken(string naam, Func<HttpRequest, FunctionContext, Task<IActionResult>> endpoint)
    {
        Status(await Roep(Gebruiker, endpoint)).Should().Be(403, naam);
        (await Roep(null, endpoint)).Should().BeOfType<UnauthorizedResult>(naam);
        (await Roep(Beheerder, endpoint)).Should().BeOfType<Gepasseerd>(naam);
        (await Roep(Wedstrijdzaken, endpoint)).Should().BeOfType<Gepasseerd>(naam);
    }

    private static string Principal(string rol) => Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new
    {
        claims = new[] { new { typ = "roles", val = rol }, new { typ = "preferred_username", val = "gebruiker@voorbeeld.nl" } },
    })));

    private static FunctionContext FunctieContext()
    {
        var provider = new ServiceCollection().AddLogging().BuildServiceProvider();
        var context = new Mock<FunctionContext>();
        context.Setup(c => c.InstanceServices).Returns(provider);
        return context.Object;
    }
}
