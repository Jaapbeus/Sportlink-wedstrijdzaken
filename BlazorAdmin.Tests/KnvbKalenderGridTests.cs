using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using BlazorAdmin.Pages;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared.Teamrooster;
using Xunit;

namespace BlazorAdmin.Tests;

public class KnvbKalenderGridTests
{
    private const string Schema = KalenderGridSelectie.SeniorenB12;

    [Fact]
    public async Task Tabel_VergelijktPerDatumEnFase_EnToontBeideBronnen()
    {
        var west = Kolom("West", Schema, Dag(5, "Competitie"), Dag(19, "Vrij"), Dag(22, "Beker"));
        var oost = Kolom("Oost", Schema, Dag(5, "Competitie"), Dag(19, "InhaalOfBeker"), Dag(26, "Beker", 2));
        west.Dagen.Add(Dag(26, "Beker", 1));
        var html = await RenderAsync([west, oost]);

        Assert.Contains("PDF West", html);
        Assert.Contains("PDF Oost", html);
        Assert.Contains("href=\"/kalenders/West-2026-2027.pdf\"", html);
        Assert.Contains("href=\"/kalenders/Oost-2026-2027.pdf\"", html);
        Assert.Contains("Gecontroleerd", html);
        Assert.DoesNotContain("Verschil", Rij(html, 5));
        var december = Rij(html, 19);
        Assert.Contains("Verschil", december);
        Assert.Matches(new Regex("Vrij.*Inhaal / beker", RegexOptions.Singleline), december);
        var dinsdag = Rij(html, 22);
        Assert.Contains("Geen dagtype bekend", dinsdag);
        Assert.DoesNotContain("Verschil", dinsdag);
        Assert.DoesNotContain("Vrij", dinsdag);
        Assert.Contains("Verschil", Rij(html, 26));
        Assert.Contains("fase 2", Rij(html, 26));
    }

    [Fact]
    public async Task Tabel_VerschillendeSporenZijnGeenRegiovoorRegioVerschil()
    {
        var html = await RenderAsync([Kolom("West", Schema, Dag(19, "Vrij")),
            Kolom("Oost", "pupillen", Dag(19, "Competitie"))]);
        Assert.DoesNotContain("Verschil", Rij(html, 19));
    }

    [Fact]
    public async Task LegeKalender_HoudtKopMetStatusEnPdf_MaarGeenVrijmelding()
    {
        var west = Kolom("West", Schema);
        west.Status = "alleen-startdatum";
        west.Startdatum = new DateOnly(2026, 9, 19);
        var oost = new KalenderGridKolom { Regio = "Oost", Spoor = null, Status = "ontbreekt" };
        var html = await RenderAsync([west, oost]);

        Assert.Contains("Alleen startdatum", html);
        Assert.Contains("PDF West", html);
        Assert.Contains("Schema onbekend", html);
        Assert.Contains("Kalender ontbreekt", html);
        Assert.Contains("Geen PDF beschikbaar", html);
        Assert.Contains("Geen speeldatums beschikbaar", html);
        Assert.DoesNotContain("Vrij", html);
    }

    [Fact]
    public void Teamfilter_KiestAlleenGebruikteCombinatie_EnDeeltKolommen()
    {
        var west = Kolom("West", Schema);
        var oost = Kolom("Oost", Schema);
        var onbekend = Kolom("Oost", null);
        var grid = new KalenderGridDto
        {
            Teams = [new() { TeamId = 1, Regio = "Oost", Spoor = Schema },
                new() { TeamId = 2, Regio = "Oost", Spoor = Schema }, new() { TeamId = 3, Regio = "Oost" }],
            Kolommen = [oost, west, onbekend]
        };
        Assert.Equal([west, oost], KalenderGridSelectie.Kolommen(grid, null, Schema));
        Assert.Equal([oost], KalenderGridSelectie.Kolommen(grid, 1, null));
        Assert.Equal([onbekend], KalenderGridSelectie.Kolommen(grid, 3, Schema));
        Assert.Equal([onbekend, oost], KalenderGridSelectie.Kolommen(grid, null, null));
        Assert.Empty(KalenderGridSelectie.Kolommen(grid, 99, Schema));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void GebruikteTeamschemas_BlijfGeselecteerdBijHerladenEnSeizoenwissel(string? leeg)
    {
        var naHerladen = KalenderGridSelectie.SpoorVoorSeizoen(leeg, [Schema, "pupillen"]);
        var naWissel = KalenderGridSelectie.SpoorVoorSeizoen(naHerladen, ["junioren-b"]);
        Assert.Equal(leeg, naHerladen);
        Assert.Equal(leeg, naWissel);
    }

    [Fact]
    public void Seizoenwissel_VervangtAlleenEenNietMeerBeschikbaarSpecifiekSpoor()
    {
        Assert.Equal(Schema, KalenderGridSelectie.SpoorVoorSeizoen(Schema, ["pupillen", Schema]));
        Assert.Equal("pupillen", KalenderGridSelectie.SpoorVoorSeizoen(Schema, ["pupillen"]));
    }

    [Fact]
    public async Task DrieRegios_MarkeertAlleenDeTweeVerschillendeBekendeCellen()
    {
        var html = await RenderAsync([Kolom("West", Schema, Dag(19, "Vrij")),
            Kolom("Oost", Schema, Dag(19, "InhaalOfBeker")), Kolom("Zuid", Schema)]);
        var rij = Rij(html, 19);
        Assert.Contains("Verschil", rij);
        var cellen = Regex.Matches(rij, "<td[^>]*>.*?</td>", RegexOptions.Singleline);
        Assert.Collection(cellen.Cast<Match>(),
            west => Assert.Contains("kalender-afwijkend", west.Value),
            oost => Assert.Contains("kalender-afwijkend", oost.Value),
            zuid =>
            {
                Assert.Contains("Geen dagtype bekend", zuid.Value);
                Assert.DoesNotContain("kalender-afwijkend", zuid.Value);
            });
    }

    [Theory]
    [InlineData(true, "admin", true)]
    [InlineData(true, "user,Wedstrijdzaken", true)]
    [InlineData(true, "user", false)]
    [InlineData(true, "user,Sectiehoofd", false)]
    [InlineData(false, "", false)]
    public async Task Kalenderlink_VolgtDeRollenVanDeIngelogdeGebruiker(bool ingelogd, string rollen, bool zichtbaar)
    {
        var claims = rollen.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(r => new Claim("roles", r));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, ingelogd ? "Test" : null, "name", "roles"));
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddAuthorizationCore();
        await using var provider = services.BuildServiceProvider();
        await using var renderer = new HtmlRenderer(provider, NullLoggerFactory.Instance);
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            RenderFragment link = builder =>
            {
                builder.OpenComponent<KnvbKalenderLink>(0);
                builder.AddAttribute(1, nameof(KnvbKalenderLink.Seizoen), "2026/2027");
                builder.CloseComponent();
            };
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = Task.FromResult(new AuthenticationState(principal)), ["ChildContent"] = link
            });
            var component = await renderer.RenderComponentAsync<CascadingValue<Task<AuthenticationState>>>(parameters);
            return component.ToHtmlString();
        });

        if (zichtbaar) Assert.Contains("href=\"knvb-kalender?seizoen=2026%2F2027\"", html);
        else Assert.DoesNotContain("KNVB-kalenders vergelijken", html);
    }

    private static KalenderGridKolom Kolom(string regio, string? spoor, params KalenderGridDag[] dagen) => new()
    {
        Regio = regio, Spoor = spoor, Status = "gecontroleerd", Dagen = [.. dagen],
        PdfUrl = $"/kalenders/{regio}-2026-2027.pdf"
    };

    private static KalenderGridDag Dag(int dag, string type, int? fase = null) =>
        new() { Datum = new(2026, 12, dag), Dagtype = type, Fase = fase };

    private static string Rij(string html, int dag)
    {
        var rijen = Regex.Matches(html, "<tr[^>]*>.*?</tr>", RegexOptions.Singleline);
        return Assert.Single(rijen.Cast<Match>(), r => r.Value.Contains($"datetime=\"2026-12-{dag:D2}\"")).Value;
    }

    private static async Task<string> RenderAsync(List<KalenderGridKolom> kolommen)
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(KnvbKalenderTabel.Seizoen)] = "2026/2027", [nameof(KnvbKalenderTabel.Kolommen)] = kolommen
            });
            var component = await renderer.RenderComponentAsync<KnvbKalenderTabel>(parameters);
            return WebUtility.HtmlDecode(component.ToHtmlString());
        });
    }
}
