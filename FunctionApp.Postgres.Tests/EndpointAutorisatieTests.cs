using System.Reflection;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using FunctionApp.Postgres.Admin;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Xunit;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Autorisatie-regressietest per HTTP-endpoint (#1350) — de Postgres-tier. Tegenhanger:
/// <c>FunctionApp.Tests/Admin/EndpointAutorisatieTests.cs</c> voor de SQL Server-tier.
/// <para>
/// <b>Wat dit bewijst, voor élk HTTP-endpoint in de assembly (via reflectie, dus ook voor endpoints
/// die na deze test worden toegevoegd):</b>
/// <list type="number">
/// <item>zonder Easy Auth-principal → <c>401</c>;</item>
/// <item>met een principal die alleen de rol <c>user</c> heeft → <c>403</c>, behalve de expliciete
///   <c>AuthenticatedRoutes</c>-uitzonderingslijst (#1330: bewust open voor elke ingelogde rol via
///   <see cref="AdminEndpoint.ExecuteAuthenticatedAsync"/>) — daar juist het omgekeerde bewijs;</item>
/// <item>met de vereiste rol(len) → de poort wordt gepasseerd, en wel via <see cref="AdminEndpoint"/>.</item>
/// </list>
/// Dat laatste wordt bewezen met de testhaak <see cref="AdminEndpoint.PoortGepasseerdVoorTests"/>: die
/// geeft een <see cref="PoortGepasseerdResult"/> terug zodra de poort ná de rolcontrole is bereikt —
/// vóór de databasewacht en vóór het werk van het endpoint. Alleen de wrapper kan dat resultaat
/// opleveren, dus een endpoint dat zijn eigen poort bouwt (of geen poort heeft) valt hier door de
/// mand. Er wordt nooit een database geraakt en geen enkel endpoint doet echt werk — dat is
/// essentieel, want in de CI-job <c>fresh-db-postgres</c> staat <c>POSTGRES_CONNECTION_STRING</c>
/// gezet en zou een admin-aanroep van een DELETE- of sync-endpoint anders écht uitgevoerd worden.
/// </para>
/// <para>
/// De twee bewuste uitzonderingen (<c>AdminThemeExtract</c>, <c>AdminGeocodeGet</c>) roepen de poort
/// direct aan en lopen niet via de wrapper; voor die twee is het bewijs "mét admin géén 401/403"
/// plus de concrete <c>400</c> die hun eigen invoervalidatie geeft. <c>Health</c> is het enige
/// anonieme endpoint en wordt niet aangeroepen — een anoniem endpoint dat níet op die lijst staat,
/// faalt de <c>401</c>-test.
/// </para>
/// <para>
/// Sinds #1700 draait elke 401/403/doorlaat-verwachting in drie omgevingen waarin de rolcontrole
/// verplicht is (<see cref="AfgedwongenOmgevingen"/>): productie, buiten Azure zonder schakelaar en
/// Azure met een geweigerde <c>LOCAL_AUTH_BYPASS</c>. De bypass zelf wordt alleen bewezen met de
/// schakelaar buiten Azure (<see cref="LokaalMetSchakelaar_ZonderPrincipal_PasseertDePoort"/>).
/// </para>
/// <para>
/// Manipuleert de procesbrede omgevingsvariabelen <c>WEBSITE_SITE_NAME</c> en <c>LOCAL_AUTH_BYPASS</c>
/// en de statische testhaak; alle drie worden in <c>finally</c> hersteld. De assembly draait sequentieel
/// (<c>DisableTestParallelization</c> in AssemblyInfo.cs), dus dat is veilig.
/// </para>
/// </summary>
public class EndpointAutorisatieTests
{
    private const string AzureVar = "WEBSITE_SITE_NAME";
    private const string SchakelaarVar = "LOCAL_AUTH_BYPASS";

    /// <summary>Het enige endpoint dat bewust zonder rol bereikbaar is.</summary>
    private static readonly string[] AnoniemeRoutes = ["health"];

    /// <summary>
    /// Endpoints die de poort met opzet direct aanroepen (zie de #1350-toelichting boven elk ervan)
    /// en dus niet de testhaak maar hun eigen invoervalidatie bereiken. Waarde: de verwachte
    /// statuscode mét admin-rol op een leeg verzoek. Dezelfde twee staan, met reden, in
    /// <c>scripts/ci/endpoint-autorisatie-allowlist.txt</c>.
    /// </summary>
    private static readonly Dictionary<string, int> DirectePoortMetVerwachteStatus = new()
    {
        ["AdminThemeExtract"] = 400, // lege url → ThemeCore weigert vóór elke databaseaanroep
        ["AdminGeocodeGet"] = 400,   // lege plaatsnaam → eigen validatie, geen database
    };

    /// <summary>
    /// Endpoints die bewust open staan voor elke ingelogde rol (#1330), niet uitsluitend admin —
    /// via <see cref="AdminEndpoint.ExecuteAuthenticatedAsync"/> in plaats van
    /// <see cref="AdminEndpoint.ExecuteAsync"/>. Uitgezonderd van de 403-verwachting in
    /// <see cref="MetAlleenUserRol_Geeft403"/>, die daar juist het omgekeerde bewijst: de rol
    /// <c>user</c> passeert de poort. <c>AdminTeambegeleidingImport</c> staat hier bewust NIET op —
    /// die blijft admin-only (CSV-bulkimport van persoonsgegevens, #1322).
    /// <para>
    /// <c>Veldbezetting</c>/<c>SportlinkMatchGet</c>/<c>SportlinkMatchPublicMatchIdGet</c> zijn
    /// sinds #1400 toegevoegd: Planning en het Sportlink-paneel zijn generiek zichtbaar geworden
    /// (viewing), terwijl de Sportlink-mutatie-endpoints hieronder wél Wedstrijdzaken/admin-gated
    /// blijven — zie <see cref="Sportlink_AlleenWedstrijdzaken_PasseertDeAdminPoort"/>.
    /// </para>
    /// <para>
    /// <c>PdfExportStatus</c> (#1459): alleen de aan/uit-stand van PDF-export voor de gekozen club,
    /// zodat Planning de PDF-knop ook voor de rol <c>user</c> juist toont.
    /// </para>
    /// </summary>
    private static readonly string[] AuthenticatedRoutes =
    [
        "AdminTeambegeleidingTeams",
        "AdminTeambegeleidingGet",
        "AdminTeambegeleidingDoorsturen",
        "Veldbezetting",
        "SportlinkMatchGet",
        "SportlinkMatchPublicMatchIdGet",
        "PdfExportStatus",
        // #2032: het teamrooster is voor elke ingelogde gebruiker; de teamkeuzelijst waarmee het een team kiest ook.
        // GetTeamSchedule staat hier bewust NIET op: alleen ?weergave=speeldagen is open (TeamRoosterEndpointAutorisatieTests),
        // zonder weergave blijft het admin-only.
        "AdminTeamsKeuzelijst",
        // #1647: menu-toegang voor elke ingelogde rol (de matrix zelf is admin-only).
        "MenuToegangGet",
        // #764: de feedbackwidget is open voor elke ingelogde rol; een melding van een gewone
        // gebruiker wordt nooit rechtstreeks gepubliceerd (zie FeedbackEndpointCore). Het
        // beheeroverzicht (AdminFeedback*) blijft admin-only.
        "FeedbackValidate",
        "FeedbackPreview",
        "FeedbackSubmit",
    ];

    /// <summary>Minimumaantal HTTP-endpoints dat de reflectie moet vinden. Vangt een stille
    /// "niets gevonden, dus alles groen"-uitkomst af als de attribuutnamen ooit wijzigen.</summary>
    private const int MinimaalVerwachtAantalEndpoints = 90;

    // ── Ontdekking ─────────────────────────────────────────────────────────────────────────────

    public sealed record HttpEndpoint(string Naam, string Route, AuthorizationLevel Niveau, MethodInfo Methode)
    {
        public bool IsSportlink => Route.StartsWith("sportlink/", StringComparison.Ordinal);
        public bool IsAnoniem => AnoniemeRoutes.Contains(Route, StringComparer.Ordinal);
        public override string ToString() => $"{Naam} [{Route}]";
    }

    internal static IReadOnlyList<HttpEndpoint> VindAlleHttpEndpoints()
    {
        var lijst = new List<HttpEndpoint>();
        foreach (var type in typeof(AdminEndpoint).Assembly.GetTypes())
        {
            foreach (var methode in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                var functie = methode.GetCustomAttribute<FunctionAttribute>();
                if (functie == null) continue;
                var trigger = methode.GetParameters()
                    .Select(p => p.GetCustomAttribute<HttpTriggerAttribute>())
                    .FirstOrDefault(t => t != null);
                if (trigger == null) continue; // timer/queue: geen aanroeper met een rol
                lijst.Add(new HttpEndpoint(functie.Name, trigger.Route ?? functie.Name, trigger.AuthLevel, methode));
            }
        }
        return lijst.OrderBy(e => e.Naam, StringComparer.Ordinal).ToList();
    }

    public static IEnumerable<object[]> BeveiligdeEndpoints() =>
        VindAlleHttpEndpoints().Where(e => !e.IsAnoniem).Select(e => new object[] { e.Naam });

    public static IEnumerable<object[]> SportlinkEndpoints() =>
        VindAlleHttpEndpoints().Where(e => e.IsSportlink).Select(e => new object[] { e.Naam });

    /// <summary>Sportlink-routes die ECHT via de Wedstrijdzaken/admin-poort lopen (#1400) — dus niet
    /// <c>SportlinkMatchGet</c>/<c>SportlinkMatchPublicMatchIdGet</c>, die sinds #1400 via
    /// <see cref="AdminEndpoint.ExecuteAuthenticatedAsync"/> lopen (zie <see cref="AuthenticatedRoutes"/>)
    /// en dus geen Wedstrijdzaken-rol meer vereisen om te bekijken.</summary>
    public static IEnumerable<object[]> SportlinkMutatieEndpoints() =>
        VindAlleHttpEndpoints().Where(e => e.IsSportlink && !AuthenticatedRoutes.Contains(e.Naam))
            .Select(e => new object[] { e.Naam });

    private static HttpEndpoint Endpoint(string naam) =>
        VindAlleHttpEndpoints().Single(e => e.Naam == naam);

    // ── Structurele controles ──────────────────────────────────────────────────────────────────

    [Fact]
    public void Reflectie_VindtAlleHttpEndpoints()
    {
        var endpoints = VindAlleHttpEndpoints();

        endpoints.Count.Should().BeGreaterThanOrEqualTo(MinimaalVerwachtAantalEndpoints,
            "een lagere telling betekent dat de ontdekking stuk is, niet dat er minder endpoints zijn");
        endpoints.Select(e => e.Naam).Should().OnlyHaveUniqueItems();
        endpoints.Should().Contain(e => e.Route == "postgres/sync-matches",
            "de handmatige sync hoort sinds #1350 een gewoon beveiligd endpoint te zijn");
    }

    [Fact]
    public void GeenEnkelEndpoint_AccepteertNogEenFunctionKey()
    {
        // #1350 (onderdeel 3): AuthorizationLevel.Admin/Function zou een Azure-key als tweede,
        // identiteitsloze toegangsweg openhouden naast Easy Auth.
        VindAlleHttpEndpoints()
            .Where(e => e.Niveau != AuthorizationLevel.Anonymous)
            .Should().BeEmpty("elk endpoint hoort op AuthorizationLevel.Anonymous + EasyAuthHelper te staan");
    }

    [Fact]
    public void AnoniemeAllowlist_BestaatUitsluitendUitBestaandeRoutes()
    {
        var routes = VindAlleHttpEndpoints().Select(e => e.Route).ToHashSet(StringComparer.Ordinal);
        AnoniemeRoutes.Should().OnlyContain(r => routes.Contains(r), "een verdwenen route hoort uit de allowlist");
        DirectePoortMetVerwachteStatus.Keys.Should().OnlyContain(n => VindAlleHttpEndpoints().Any(e => e.Naam == n));
        AuthenticatedRoutes.Should().OnlyContain(n => VindAlleHttpEndpoints().Any(e => e.Naam == n),
            "een verdwenen of hernoemd endpoint hoort niet meer in deze #1330-uitzonderingslijst");
    }

    // ── Per endpoint: dicht zonder rol ─────────────────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(BeveiligdeEndpoints))]
    public async Task ZonderPrincipal_Geeft401(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetProductieOmgeving(async () =>
        {
            var haakAangeroepen = false;
            AdminEndpoint.PoortGepasseerdVoorTests = _ => { haakAangeroepen = true; return new PoortGepasseerdResult(); };

            var result = await Roep(endpoint, principal: null);

            result.Should().BeOfType<UnauthorizedResult>($"{endpoint} moet zonder principal 401 geven");
            haakAangeroepen.Should().BeFalse("de poort mag zonder principal nooit gepasseerd worden");
        });
    }

    [Theory]
    [MemberData(nameof(BeveiligdeEndpoints))]
    public async Task MetAlleenUserRol_Geeft403(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetProductieOmgeving(async () =>
        {
            var haakAangeroepen = false;
            AdminEndpoint.PoortGepasseerdVoorTests = _ => { haakAangeroepen = true; return new PoortGepasseerdResult(); };

            var result = await Roep(endpoint, Principal(("roles", "user"), ("preferred_username", "gebruiker@voorbeeld.nl")));

            if (AuthenticatedRoutes.Contains(endpoint.Naam))
            {
                result.Should().BeOfType<PoortGepasseerdResult>(
                    $"{endpoint} staat bewust open voor elke ingelogde rol (#1330) — de rol 'user' moet de poort dus passeren");
                haakAangeroepen.Should().BeTrue();
            }
            else
            {
                StatusVan(result).Should().Be(403,
                    $"{endpoint} moet de rol 'user' weigeren — RequireAuthenticated is alleen toegestaan via de " +
                    "expliciete #1330-uitzonderingslijst (AuthenticatedRoutes), nooit stilzwijgend (#1350/#1272)");
                haakAangeroepen.Should().BeFalse();
            }
        });
    }

    // ── Per endpoint: open mét de vereiste rol, en wel via de wrapper ──────────────────────────

    [Theory]
    [MemberData(nameof(BeveiligdeEndpoints))]
    public async Task MetVereisteRollen_PasseertDePoortViaDeWrapper(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetProductieOmgeving(async omgeving =>
        {
            AdminEndpoint.PoortGepasseerdVoorTests = _ => new PoortGepasseerdResult();

            var rollen = endpoint.IsSportlink
                ? Principal(("roles", "admin"), ("roles", "Wedstrijdzaken"), ("preferred_username", "admin@voorbeeld.nl"))
                : Principal(("roles", "admin"), ("preferred_username", "admin@voorbeeld.nl"));

            var result = await Roep(endpoint, rollen);

            if (DirectePoortMetVerwachteStatus.TryGetValue(endpoint.Naam, out var verwachteStatus))
            {
                // Buiten productie is de EgressGuard dicht: een endpoint dat eerst de poort en dan de
                // EgressGuard controleert, geeft daar 503 in plaats van zijn invoervalidatie (#1700).
                int[] toegestaan = omgeving.EgressOpen ? [verwachteStatus] : [verwachteStatus, 503];
                toegestaan.Should().Contain(StatusVan(result) ?? 0,
                    $"{endpoint} roept de poort bewust direct aan en moet mét admin voorbij de rolcontrole komen");
            }
            else
            {
                result.Should().BeOfType<PoortGepasseerdResult>(
                    $"{endpoint} moet mét de vereiste rol de poort van AdminEndpoint passeren — een ander resultaat betekent " +
                    "óf een strengere poort dan bedoeld, óf een endpoint dat niet via de wrapper loopt");
            }
        });
    }

    // ── Lokale ontwikkelbypass (#1700): alleen met de schakelaar, alleen buiten Azure ───────────

    [Theory]
    [MemberData(nameof(BeveiligdeEndpoints))]
    public async Task LokaalMetSchakelaar_ZonderPrincipal_PasseertDePoort(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetOmgeving(azure: null, schakelaar: "true", async () =>
        {
            AdminEndpoint.PoortGepasseerdVoorTests = _ => new PoortGepasseerdResult();

            var result = await Roep(endpoint, principal: null);

            if (DirectePoortMetVerwachteStatus.ContainsKey(endpoint.Naam))
                new[] { 401, 403 }.Should().NotContain(StatusVan(result) ?? 0,
                    $"{endpoint} hoort met LOCAL_AUTH_BYPASS=true buiten Azure voorbij de rolcontrole te komen");
            else
                result.Should().BeOfType<PoortGepasseerdResult>(
                    $"{endpoint} hoort met LOCAL_AUTH_BYPASS=true buiten Azure de poort te passeren");
        });
    }

    // ── Sportlink: beide poorten, in deze volgorde ─────────────────────────────────────────────

    [Theory]
    [MemberData(nameof(SportlinkEndpoints))]
    public async Task Sportlink_AlleenAdmin_PasseertDeWedstrijdzakenPoort(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetProductieOmgeving(async () =>
        {
            AdminEndpoint.PoortGepasseerdVoorTests = _ => new PoortGepasseerdResult();

            var result = await Roep(endpoint, Principal(("roles", "admin")));

            result.Should().BeOfType<PoortGepasseerdResult>(
                $"{endpoint} moet mét alleen de rol admin (geen aparte Wedstrijdzaken-toewijzing) de " +
                "Wedstrijdzaken-poort passeren — admin impliceert Wedstrijdzaken sinds #1376, een " +
                "herziening van de eerdere AND-gate uit #1272");
        });
    }

    [Theory]
    [MemberData(nameof(SportlinkMutatieEndpoints))]
    public async Task Sportlink_AlleenWedstrijdzaken_PasseertDeAdminPoort(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetProductieOmgeving(async () =>
        {
            AdminEndpoint.PoortGepasseerdVoorTests = _ => new PoortGepasseerdResult();

            var result = await Roep(endpoint, Principal(("roles", "Wedstrijdzaken")));

            result.Should().BeOfType<PoortGepasseerdResult>(
                $"{endpoint} moet mét alleen de rol Wedstrijdzaken (geen admin) de tweede poort " +
                "passeren (#1400, fix van de AND-gate-bevinding uit #1379) — vóór #1400 eiste die " +
                "poort altijd admin, ook al liet de eerste poort Wedstrijdzaken al door sinds #1376");
        });
    }

    [Theory]
    [MemberData(nameof(SportlinkMutatieEndpoints))]
    public async Task Sportlink_AlleenUser_WordtGeweigerdOpDeWedstrijdzakenPoort(string naam)
    {
        var endpoint = Endpoint(naam);
        await MetProductieOmgeving(async () =>
        {
            AdminEndpoint.PoortGepasseerdVoorTests = _ => new PoortGepasseerdResult();

            var result = await Roep(endpoint, Principal(("roles", "user")));

            StatusVan(result).Should().Be(403,
                $"{endpoint} moet een gewone 'user' (geen Wedstrijdzaken, geen admin) blijven " +
                "weigeren — #1400 opent alleen viewing (SportlinkMatchGet/PublicMatchIdGet) voor " +
                "elke ingelogde rol, niet de mutatie-endpoints");
        });
    }

    // ── De wrapper zelf ────────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task AdminEndpoint_ZonderPrincipal_RoeptWerkNietAan()
    {
        await MetProductieOmgeving(async () =>
        {
            var werkAangeroepen = false;
            var result = await AdminEndpoint.ExecuteAsync(Verzoek(null), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, "test",
                _ => { werkAangeroepen = true; return Task.FromResult<IActionResult>(new OkResult()); });

            result.Should().BeOfType<UnauthorizedResult>();
            werkAangeroepen.Should().BeFalse();
        });
    }

    [Fact]
    public async Task AdminEndpoint_ZonderDatabase_ZonderPrincipal_RoeptWerkNietAan()
    {
        await MetProductieOmgeving(async () =>
        {
            var werkAangeroepen = false;
            var result = await AdminEndpoint.ExecuteZonderDatabaseAsync(Verzoek(null), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, "test",
                () => { werkAangeroepen = true; return Task.FromResult<IActionResult>(new OkResult()); });

            result.Should().BeOfType<UnauthorizedResult>();
            werkAangeroepen.Should().BeFalse();
        });
    }

    [Fact]
    public async Task AdminEndpoint_ZonderDatabase_MetAdmin_RoeptWerkAanZonderDatabase()
    {
        // Geen testhaak hier: dit bewijst dat de DB-loze variant het werk echt bereikt zonder
        // POSTGRES_CONNECTION_STRING of een databaseverbinding nodig te hebben.
        await MetProductieOmgeving(async () =>
        {
            var werkAangeroepen = false;
            var result = await AdminEndpoint.ExecuteZonderDatabaseAsync(
                Verzoek(Principal(("roles", "admin"))), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, "test",
                () => { werkAangeroepen = true; return Task.FromResult<IActionResult>(new OkResult()); });

            result.Should().BeOfType<OkResult>();
            werkAangeroepen.Should().BeTrue();
        });
    }

    [Fact]
    public async Task AdminEndpoint_ZonderDatabase_UitzonderingInWerk_Geeft500ZonderDetails()
    {
        await MetProductieOmgeving(async () =>
        {
            var result = await AdminEndpoint.ExecuteZonderDatabaseAsync(
                Verzoek(Principal(("roles", "admin"))), Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, "test",
                () => throw new InvalidOperationException("geheim detail"));

            var obj = result.Should().BeOfType<ObjectResult>().Which;
            obj.StatusCode.Should().Be(500);
            obj.Value!.ToString().Should().NotContain("geheim detail");
        });
    }

    // ── Hulpmiddelen ───────────────────────────────────────────────────────────────────────────

    /// <summary>Sentinel dat alleen de testhaak kan opleveren — geen enkel productiepad maakt dit type.</summary>
    public sealed class PoortGepasseerdResult : IActionResult
    {
        public Task ExecuteResultAsync(ActionContext context) => Task.CompletedTask;
    }

    // ── EgressGuard (#1676) ────────────────────────────────────────────────────────────────────

    [Fact]
    public async Task UitgaandeEndpoints_BuitenProductieZonderOptIn_GevenServiceUnavailable()
    {
        var origSite = Environment.GetEnvironmentVariable(AzureVar);
        var origSchakelaar = Environment.GetEnvironmentVariable(SchakelaarVar);
        var origAllow = Environment.GetEnvironmentVariable("AllowExternalIntegrations");
        try
        {
            // Lokale ontwikkelmodus (#1700): de poort laat door, de EgressGuard blijft dicht.
            Environment.SetEnvironmentVariable(AzureVar, null);
            Environment.SetEnvironmentVariable(SchakelaarVar, "true");
            Environment.SetEnvironmentVariable("AllowExternalIntegrations", null);

            var geocode = Verzoek(null);
            geocode.QueryString = new QueryString("?plaatsnaam=Voorbeeldstad");
            StatusVan(await AdminSettingsFunction.Geocode(geocode, FunctieContext()))
                .Should().Be(503, "uitgaande integraties zijn buiten productie uitgeschakeld");

            var extract = Verzoek(null);
            extract.QueryString = new QueryString("?url=https://voorbeeld.nl");
            StatusVan(await AdminThemeFunction.Extract(extract, FunctieContext()))
                .Should().Be(503, "uitgaande integraties zijn buiten productie uitgeschakeld");
        }
        finally
        {
            Environment.SetEnvironmentVariable(AzureVar, origSite);
            Environment.SetEnvironmentVariable(SchakelaarVar, origSchakelaar);
            Environment.SetEnvironmentVariable("AllowExternalIntegrations", origAllow);
        }
    }

    [Fact]
    public async Task HerstartAanroep_BuitenProductieZonderOptIn_WordtOvergeslagen()
    {
        string[] namen = ["WEBSITE_SITE_NAME", "LOCAL_AUTH_BYPASS", "AllowExternalIntegrations", "AzureSubscriptionId", "AzureResourceGroupName", "AzureFunctionAppName"];
        var origineel = namen.ToDictionary(n => n, Environment.GetEnvironmentVariable);
        try
        {
            foreach (var n in namen) Environment.SetEnvironmentVariable(n, null);
            Environment.SetEnvironmentVariable("AzureSubscriptionId", "proef");
            Environment.SetEnvironmentVariable("AzureResourceGroupName", "proef");
            Environment.SetEnvironmentVariable("AzureFunctionAppName", "proef");

            var log = new LogVerzamelaar();
            var methode = typeof(AdminSettingsFunction).GetMethod(
                "TriggerFunctionAppRestartAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
            var resultaat = await (Task<string?>)methode.Invoke(null, ["0 0 4 * * *", log])!;

            resultaat.Should().BeNull();
            log.Berichten.Should().Contain(b => b.Contains("EgressGuard"),
                "buiten productie wordt de Management-aanroep door de EgressGuard geblokkeerd");
        }
        finally
        {
            foreach (var n in namen) Environment.SetEnvironmentVariable(n, origineel[n]);
        }
    }

    private sealed class LogVerzamelaar : Microsoft.Extensions.Logging.ILogger
    {
        public List<string> Berichten { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId,
            TState state, Exception? exception, Func<TState, Exception?, string> formatter) => Berichten.Add(formatter(state, exception));
    }

    /// <summary>Een omgeving waarin de poort dicht hoort te zijn (#1700).</summary>
    public sealed record AfgedwongenOmgeving(string Naam, string? Azure, string? Schakelaar)
    {
        /// <summary>Alleen in productie (Azure, geen schakelaar) staat de EgressGuard open.</summary>
        public bool EgressOpen => Azure != null && Schakelaar == null;
    }

    /// <summary>
    /// De drie omgevingen waarin platform-auth verplicht is (#1700): productie, buiten Azure zonder
    /// schakelaar (CI, een losse <c>func start</c>, een andere hosting) en Azure mét een geweigerde
    /// schakelaar. Elke test via <see cref="MetProductieOmgeving(Func{Task})"/> bewijst zijn
    /// 401/403/doorlaat-verwachting in alle drie; alleen
    /// <see cref="LokaalMetSchakelaar_ZonderPrincipal_PasseertDePoort"/> bewijst de bypass zelf.
    /// </summary>
    public static readonly AfgedwongenOmgeving[] AfgedwongenOmgevingen =
    [
        new("productie", "func-test-01", null),
        new("buiten Azure zonder schakelaar", null, null),
        new("Azure met geweigerde schakelaar", "func-test-01", "true"),
    ];

    private static Task MetProductieOmgeving(Func<Task> test) => MetProductieOmgeving(_ => test());

    private static async Task MetProductieOmgeving(Func<AfgedwongenOmgeving, Task> test)
    {
        foreach (var omgeving in AfgedwongenOmgevingen)
        {
            try
            {
                await MetOmgeving(omgeving.Azure, omgeving.Schakelaar, () => test(omgeving));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Omgeving '{omgeving.Naam}': {ex.Message}", ex);
            }
        }
    }

    private static async Task MetOmgeving(string? azure, string? schakelaar, Func<Task> test)
    {
        var origSite = Environment.GetEnvironmentVariable(AzureVar);
        var origSchakelaar = Environment.GetEnvironmentVariable(SchakelaarVar);
        try
        {
            Environment.SetEnvironmentVariable(AzureVar, azure);
            Environment.SetEnvironmentVariable(SchakelaarVar, schakelaar);
            await test();
        }
        finally
        {
            Environment.SetEnvironmentVariable(AzureVar, origSite);
            Environment.SetEnvironmentVariable(SchakelaarVar, origSchakelaar);
            AdminEndpoint.PoortGepasseerdVoorTests = null;
        }
    }

    private static string Principal(params (string typ, string val)[] claims)
    {
        var json = JsonSerializer.Serialize(new
        {
            claims = claims.Select(c => new { typ = c.typ, val = c.val }).ToArray()
        });
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
    }

    private static HttpRequest Verzoek(string? principal)
    {
        var context = new DefaultHttpContext();
        if (principal != null)
            context.Request.Headers["X-MS-CLIENT-PRINCIPAL"] = principal;
        context.Request.Body = new MemoryStream();
        return context.Request;
    }

    private static FunctionContext FunctieContext()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        var provider = services.BuildServiceProvider();
        var context = new Mock<FunctionContext>();
        context.Setup(c => c.InstanceServices).Returns(provider);
        return context.Object;
    }

    private static async Task<IActionResult> Roep(HttpEndpoint endpoint, string? principal)
    {
        if (!endpoint.Methode.IsStatic)
            throw new InvalidOperationException(
                $"{endpoint} is een instantiemethode; breid deze test uit met DI-constructie voordat je zo'n endpoint toevoegt.");

        var req = Verzoek(principal);
        var args = endpoint.Methode.GetParameters().Select(p => p.ParameterType switch
        {
            var t when t == typeof(HttpRequest) => (object)req,
            var t when t == typeof(FunctionContext) => FunctieContext(),
            var t when t == typeof(CancellationToken) => CancellationToken.None,
            var t when t == typeof(string) => "proef",
            var t when t == typeof(int) => 1,
            var t when t == typeof(long) => 1L,
            var t when t == typeof(Guid) => Guid.NewGuid(),
            var t when t == typeof(bool) => false,
            var t => throw new InvalidOperationException($"{endpoint}: onbekend parametertype {t.Name} ({p.Name}) — breid de test uit.")
        }).ToArray();

        var uitkomst = endpoint.Methode.Invoke(null, args)
            ?? throw new InvalidOperationException($"{endpoint} gaf null terug");
        if (uitkomst is Task<IActionResult> taak) return await taak;
        if (uitkomst is IActionResult direct) return direct;
        throw new InvalidOperationException($"{endpoint}: onverwacht retourtype {uitkomst.GetType().Name}");
    }

    private static int? StatusVan(IActionResult result) => result switch
    {
        ObjectResult o => o.StatusCode,
        StatusCodeResult s => s.StatusCode,
        _ => null
    };
}
