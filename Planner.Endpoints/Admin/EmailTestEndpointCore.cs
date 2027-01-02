using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Planner.Endpoints.Http;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;

namespace Planner.Endpoints.Admin;

/// <summary>Body van <c>POST /api/test/email</c>.</summary>
public sealed class TestEmailRequest
{
    public string? Onderwerp { get; set; }
    public string? Afzender { get; set; }
    public string? AfzenderNaam { get; set; }
    public string? Body { get; set; }

    /// <summary>
    /// Een bericht uit het e-maillog (#2112). Gevuld: de server leest het bericht zelf en negeert de andere velden.
    /// </summary>
    public int? VerwerkingId { get; set; }

    /// <summary>Ontvangstmoment (UTC) van het opgeslagen bericht; alleen de server zet dit, nooit de request.</summary>
    public DateTime? OntvangenOpUtc { get; internal set; }

    /// <summary>De ontvangst van het opgeslagen bericht, of nu.</summary>
    public DateTime OntvangstDatum => OntvangenOpUtc ?? DateTime.UtcNow;

    /// <summary>Laat de bedrijfsklok bij een opgeslagen bericht vanaf de ontvangst rekenen; anders <c>null</c>.</summary>
    public IDisposable? RekenVanafOntvangst()
        => OntvangenOpUtc is { } moment ? NederlandseBedrijfsKlok.RekenVanaf(new DateTimeOffset(moment, TimeSpan.Zero)) : null;
}

/// <summary>
/// De beleidsgegevens die het eindoordeel van de tester bepalen (#1583): de actuele clubinstelling
/// <c>ZekerheidspoortActief</c>, de uitkomst van het reply-beleid (dat per tier een eigen type heeft) en clubgebonden
/// reviewmodus uit dezelfde database-snapshot als de processor. <c>OpgeslagenBericht</c> (#2112): de proefrun hoort bij
/// een bericht uit het e-maillog; de trace krijgt dan dezelfde opslagvorm als de bewaarde trace, zodat ze te vergelijken zijn.
/// </summary>
public sealed record TesterBeleid(bool PoortActief, bool ReplyMoetVersturen, string? ReplyReden, bool ReviewModus, bool OpgeslagenBericht = false);

/// <summary>
/// Tier-onafhankelijke aansluiting van de e-mailtester (dry-run): rate limiting (max 10 per minuut), het lezen
/// en valideren van de request, de foutvertaling en de vorm van het antwoord. De classificatie en de pipeline
/// blijven per tier (eigen databasetoegang en <c>BerichtPipeline</c>). Samengebracht in #1568 deel C, toen de
/// tester dezelfde stappen als productie ging volgen en beide tiers daarvoor opnieuw dezelfde regels nodig hadden.
/// </summary>
public static class EmailTestEndpointCore
{
    public const int MaxCallsPerMinute = 10;
    public const string AiNietBeschikbaarMelding =
        "E-mailclassificatie is nu niet beschikbaar. Probeer het later opnieuw.";
    private static readonly ConcurrentQueue<DateTime> Calls = new();
    private static readonly object Lock = new();

    /// <summary>Geeft een 429 als de limiet is bereikt, anders <c>null</c> (en telt de aanroep mee).</summary>
    public static IActionResult? ControleerLimiet()
        => TryAcquireSlot()
            ? null
            : new ObjectResult(new { error = $"Rate limit overschreden: max {MaxCallsPerMinute}/min" }) { StatusCode = 429 };

    /// <summary>Returns a safe 503 when classification is not configured or allowed.</summary>
    public static IActionResult? ControleerAiBeschikbaar(IChatClient? chatClient, ILogger log)
    {
        if (chatClient is not null) return null;
        log.LogWarning("E-mailtester-AI niet beschikbaar; classificatie overgeslagen.");
        return new ObjectResult(new { error = AiNietBeschikbaarMelding, aiBeschikbaar = false }) { StatusCode = 503 };
    }

    /// <summary>Checks the host's optional AI registration before entering the dry-run pipeline.</summary>
    public static IActionResult? ControleerAiRegistratie(IServiceProvider services, ILogger log)
        => ControleerAiBeschikbaar(services.GetService<IChatClient>(), log);

    private static bool TryAcquireSlot()
    {
        lock (Lock)
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-1);
            while (Calls.TryPeek(out var first) && first < cutoff)
                Calls.TryDequeue(out _);
            if (Calls.Count >= MaxCallsPerMinute) return false;
            Calls.Enqueue(DateTime.UtcNow);
            return true;
        }
    }

    /// <summary>
    /// Leest een begrensde UTF-8 JSON-request; lege of ongeldige invoer geeft een veilige 400. Met een
    /// <c>verwerkingId</c> komt de inhoud uit het e-maillog van de eigen club (#2112).
    /// </summary>
    /// <param name="haalRij">De verwerkingsrij van deze club, of <c>null</c>.</param>
    /// <param name="haalUitgesloten">De actuele uitsluitingslijst van deze club.</param>
    public static async Task<(TestEmailRequest? Dto, IActionResult? Fout)> LeesRequestAsync(HttpRequest req,
        Func<int, Task<Dictionary<string, object?>?>> haalRij, Func<Task<HashSet<string>>> haalUitgesloten)
    {
        var result = await BoundedRequestBodyReader.ReadJsonAsync<TestEmailRequest>(
            req, BoundedRequestBodyReader.DefaultJsonMaxBytes);
        if (!result.IsSuccess)
            return (null, BoundedRequestBodyReader.ToActionResult(result.Error));

        var dto = result.Value;
        if (dto?.VerwerkingId is { } id) return VanOpgeslagen(id, await haalRij(id), await haalUitgesloten());
        return dto == null || string.IsNullOrWhiteSpace(dto.Body)
            ? (null, new BadRequestObjectResult(new { error = "Onderwerp/afzender/body verplicht" }))
            : (dto, null);
    }

    public const string NietNaarAiMelding =
        "Dit bericht gaat niet naar de AI: de afzender is uitgesloten of automatisch. Opnieuw beoordelen kan daarom niet.";
    public const string GeenTekstMelding = "Van dit bericht is geen tekst bewaard. Opnieuw beoordelen kan daarom niet.";

    /// <summary>
    /// Bouwt de proefrun uit een rij van het e-maillog (#2112). Dezelfde grens als de verwerking: een uitgesloten
    /// (ook als dat pas later gebeurde) of automatische afzender gaat nooit naar de AI-provider.
    /// </summary>
    private static (TestEmailRequest? Dto, IActionResult? Fout) VanOpgeslagen(
        int id, Dictionary<string, object?>? rij, HashSet<string> uitgesloten)
    {
        if (rij is null) return (null, new NotFoundObjectResult(new { error = EmailLogEndpointCore.NietGevondenTekst }));

        var afzender = (rij["Afzender"] as string ?? "").Trim();
        if (rij["VerzoekType"] is nameof(AfvalReden.UitgeslotenAdres) or nameof(AfvalReden.AutomatischeAfzender)
            || uitgesloten.Contains(afzender, StringComparer.OrdinalIgnoreCase))
            return (null, new ConflictObjectResult(new { error = NietNaarAiMelding }));
        if (rij["EmailBody"] is not string body || string.IsNullOrWhiteSpace(body))
            return (null, new ConflictObjectResult(new { error = GeenTekstMelding }));

        return (new TestEmailRequest
        {
            VerwerkingId = id, Afzender = afzender, Onderwerp = rij["Onderwerp"] as string, Body = body,
            OntvangenOpUtc = DateTime.SpecifyKind((DateTime)rij["OntvangstDatum"]!, DateTimeKind.Utc)
        }, null);
    }

    /// <summary>
    /// Bouwt een nog lege teamlijst eenmalig op voor vrije invoer in de tester. Dat is de enige schrijfactie van de
    /// dry-run; een bericht uit het e-maillog (#2112) slaat haar over en schrijft dus nooit iets.
    /// </summary>
    public static async Task ZorgVoorTeamlijstAsync(
        TestEmailRequest dto, Func<Task<bool>> heeftActieveTeams, Func<Task> bouwOp)
    {
        if (dto.VerwerkingId is null && !await heeftActieveTeams())
            await bouwOp();
    }

    /// <summary>
    /// Lokaal is het exceptietype in de melding het enige diagnosemiddel van de e-mailtester; in productie blijft de
    /// tekst generiek (#1350). "Lokaal" betekent sinds #1700 de expliciete lokale bypass, niet het ontbreken van een
    /// platformvariabele: zonder schakelaar blijft de tekst generiek.
    /// </summary>
    public static IActionResult Fout(Exception ex, ILogger log)
    {
        log.LogError(ex, "Fout bij dry-run email");
        var isLocal = Planner.Shared.Infrastructure.LokaleOntwikkelomgeving.BypassActief();
        var errorMsg = isLocal ? $"Dry-run mislukt: {ex.GetType().Name}: {ex.Message}" : "Dry-run mislukt";
        return new ObjectResult(new { error = errorMsg }) { StatusCode = 500 };
    }

    /// <summary>
    /// Het antwoord van de tester. <c>leersuggestie</c> is de gesaneerde samenvatting als voorzet voor "Verzoektype
    /// corrigeren" (#1568 deel C); de beheerder redigeert hem en de server saneert hem bij het opslaan nogmaals.
    /// <para>
    /// #1583: het <c>eindoordeel</c> weegt de actuele instelling van de zekerheidspoort mee en volgt de volgorde van de
    /// productieverwerking: eerst het reply-beleid, daarna de poort. Alleen als het reply-beleid een antwoord toestaat
    /// komt de poortstap in de trace (zoals in productie). De tester blijft een dry-run: er wordt niets opgeslagen.
    /// </para>
    /// </summary>
    public static IActionResult Antwoord(
        object classificatie, string verzoekType, string samenvatting, string plannerResponseJson,
        TraceBuilder trace, TesterBeleid beleid, string voorbeeldOnderwerp, string voorbeeldBody)
    {
        var (poortActief, replyMoetVersturen, replyReden, reviewModus, opgeslagenBericht) = beleid;
        // Zoals in productie: bij reviewmodus komt het antwoord nooit bij de poort, dus geen poortstap in de trace.
        if (replyMoetVersturen && !reviewModus) ZekerheidsPoort.Bepaal(poortActief, trace);
        var bouw = trace.Bouw();
        var eindoordeel = TesterEindoordeel.Bepaal(reviewModus, replyMoetVersturen, replyReden, poortActief, bouw.Oordeel.IsZeker);

        return new OkObjectResult(new
        {
            dryRun = true,
            opmerking = "Dit verstuurt niets en slaat niets op",
            classificatie,
            plannerResponse = JsonDocument.Parse(plannerResponseJson).RootElement,
            trace = (opgeslagenBericht ? TraceOpslagProjectie.Projecteer(bouw) : bouw).ToJsonElement(),
            eindoordeel = new
            {
                uitkomst = eindoordeel.Uitkomst.ToString(),
                titel = eindoordeel.Titel,
                toelichting = eindoordeel.Toelichting,
                waarschuwing = eindoordeel.Waarschuwing,
                conceptLabel = eindoordeel.ConceptLabel,
                zekerheidspoortActief = poortActief,
                reviewModusActief = reviewModus
            },
            leersuggestie = new
            {
                verzoekType,
                samenvatting = TraceBuilder.Saneer(samenvatting, LeermomentInvoer.MaxSamenvattingLengte)
            },
            voorbeeldAntwoord = new { onderwerp = voorbeeldOnderwerp, body = voorbeeldBody }
        });
    }
}
