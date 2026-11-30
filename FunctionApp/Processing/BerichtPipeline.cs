using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Planner.Shared.TeamResolution;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;
using SportlinkFunction.Email;
using SportlinkFunction.Planner;

namespace SportlinkFunction.Processing;

/// <summary>
/// Kanaal-agnostische verwerkingspipeline voor inkomende berichten.
/// Bevat classificatie-validatie, plannerlogica en antwoordgeneratie,
/// onafhankelijk van het kanaal (email, dry-run, WhatsApp, etc.).
/// </summary>
public static partial class BerichtPipeline
{
    /// <summary>
    /// Corrigeert de datum van de AI-classificatie op basis van onderwerp en body. De regels
    /// (expliciete datum in onderwerp &gt; in de eigen tekst &gt; AI-datum met dagnaamcorrectie) staan sinds
    /// #1716 één keer in <see cref="BerichtDatumHeuristiek.CorrigeerDagDatum"/>.
    /// </summary>
    public static void ValideerDagDatum(BerichtClassificatie classificatie, string emailBody, string onderwerp)
        => BerichtDatumHeuristiek.ValideerClassificatieDatum(classificatie, emailBody, onderwerp);

    /// <summary>
    /// Vertaalt de AI-classificatie naar de juiste PlannerService-aanroep.
    /// </summary>
    /// <param name="clubCode">
    /// Expliciete club-override (#677) — gebruikt door het dry-run pad (EmailTestFunction) om de
    /// GUI-clubswitcher (bijv. AllStars FC) te respecteren. Blijft <c>null</c> voor de echte
    /// e-mailpipeline (EmailProcessorFunction, geen clubswitcher), die daardoor exact als voorheen
    /// op de primaire club van deze deployment blijft resolven.
    /// </param>
    /// <param name="teamResolver">
    /// Teamnaam→TeamId-vertaallaag (#692). Sinds #700 is dit het <b>enige</b> pad waarlangs een team
    /// wordt herkend: de oude regex-normalisatie en stringheuristieken zijn verwijderd, en er is geen
    /// uitrolstand meer die de laag kan uitzetten. De parameter is daarom verplicht — een ontbrekende
    /// resolver zou betekenen dat er helemaal geen team meer herkend wordt.
    /// </param>
    public static async Task<string> VerwerkMetPlannerAsync(
        BerichtClassificatie classificatie, InkomendBericht bericht, ILogger log,
        ITeamResolver teamResolver,
        string? clubCode = null, ClubAppSettingsSnapshot? clubSettings = null, TraceBuilder? trace = null, Func<ITeamFixtureContextRepository>? fixtureContextFactory = null, IAfzenderTeamBron? afzenderTeamBron = null)
    {
        var cc = ResolveHeuristicClubCode(clubCode);
        var eigenTeamHerkend = await EigenTeamBepaling.BereidPlannerVoorAsync(classificatie, teamResolver, cc, log, trace,
            fixtureContextFactory ?? (() => new SportlinkFunction.TeamResolution.TeamFixtureContextRepository(SystemUtilities.DatabaseConfig.ConnectionString)),
            new AfzenderOpzoeking(afzenderTeamBron ?? new SportlinkFunction.TeamResolution.SqlAfzenderTeamBron(), bericht.Afzender, AfzenderTeamBepaling.ReplyToUitHeaders(bericht.InternetHeaders)));
        return await BerichtPlannerAfhandeling.VerwerkAsync(classificatie,
            () => VerwerkBeschikbaarheidAsync(classificatie, bericht, log, eigenTeamHerkend, clubCode, trace),
            () => VerwerkHerplanAsync(classificatie, bericht, log, clubCode, clubSettings),
            () => VerwerkTeamContactAsync(classificatie, clubCode));
    }

    /// <summary>
    /// Bouwt het antwoord via templates op basis van het classificatietype en PlannerService response.
    /// Probeert eerst een DB-override op te halen via EmailTemplateService (#287).
    /// Valt terug op hardcoded defaults als er geen override is.
    /// </summary>
    /// <param name="clubSettings">
    /// Club-specifieke AppSettings-snapshot (#677) — gebruikt door het dry-run pad zodat de
    /// auto-reply handtekening (afzendernaam, coördinator, voetnoot) van de in de GUI geselecteerde
    /// club komt in plaats van de proces-globale cache. <c>null</c> voor de echte e-mailpipeline:
    /// die blijft de globale cache gebruiken, exact als voorheen.
    /// </param>
    /// <param name="clubCode">
    /// Expliciete club-override (#706) voor het ophalen van de DB-templates. Zonder deze waarde
    /// leest <see cref="Email.EmailTemplateService"/> de primaire club van de deployment, waardoor
    /// een dry-run met de democlub geselecteerd de templates van de productieclub gebruikt.
    /// Blijft <c>null</c> voor de echte e-mailpipeline (geen club-switcher).
    /// </param>
    public static Task<(string onderwerp, string body)> BouwTemplateAntwoord(
        BerichtClassificatie classificatie,
        string plannerResponseJson,
        InkomendBericht bericht,
        ILogger? log = null,
        ClubAppSettingsSnapshot? clubSettings = null,
        string? clubCode = null,
        TraceBuilder? trace = null,
        Func<string, Task<EmailTemplate?>>? sjabloonBron = null)
    {
        // #1627: de takkeuze staat in Planner.Shared (TemplateAntwoordBouwer); deze tier levert alleen
        // de vertaling naar BerichtResponseGenerator/DTO's (TemplateAntwoordBron) en de sjabloonopslag.
        sjabloonBron ??= sleutel => Email.EmailTemplateService.GetTemplateAsync(sleutel, clubCode, log);
        var bron = new TemplateAntwoordBron(classificatie, bericht, clubSettings, trace, sjabloonBron);
        return TemplateAntwoordBouwer.BouwAsync(classificatie.Type.ToString(), plannerResponseJson, bron, trace);
    }

    // ── Private helpers ──

    /// <summary>
    /// De KNVB-regio als de KNVB-kalender als bijlage meegaat (#561/#2032): alleen met een ingestelde
    /// <c>knvbStandaardRegio</c>, de PDF-bijlage-instelling aan en een (toekomstig) seizoen in <c>dbo.ClubSeason</c>;
    /// anders <c>null</c>. Nooit een regio gokken of hardcoden.
    /// </summary>
    private static async Task<string?> KnvbBijlageRegioAsync(ClubAppSettingsSnapshot? clubSettings, string? clubCode, ILogger log)
    {
        var regio = clubSettings != null ? clubSettings.KnvbStandaardRegio : SystemUtilities.AppSettings.GetSetting("knvbStandaardRegio");
        var raw = clubSettings == null ? SystemUtilities.AppSettings.GetSetting("knvbPdfBijlageIngeschakeld") : null;
        var bijlageAan = clubSettings != null
            ? clubSettings.KnvbPdfBijlageIngeschakeld ?? false
            : !(string.IsNullOrWhiteSpace(raw) || raw == "0" || string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(regio) || !bijlageAan)
        {
            log.LogInformation("VERZET-ZONDER-DATUM - geen knvbStandaardRegio ingesteld of KNVB-PDF-bijlage staat uit; geen bijlage");
            return null;
        }

        var seizoen = await SystemUtilities.SeasonHelper.GetCurrentKnvbSeizoenAsync(log, clubCode);
        return string.IsNullOrWhiteSpace(seizoen) ? null : regio;
    }

    /// <summary>
    /// Het plannerverzoek voor één datum van een beschikbaarheidscheck. Geeft het door de afzender genoemde
    /// dagdeel door (#1587), zodat de planner vensters en alternatieven binnen dat dagdeel zoekt in plaats
    /// van het standaardvenster van de hele dag.
    /// </summary>
    internal static CheckAvailabilityRequest BouwBeschikbaarheidRequest(BerichtClassificatie classificatie, string datum)
        => new()
        {
            Datum = datum,
            AanvangsTijd = classificatie.AanvangsTijd,
            Dagdeel = classificatie.Dagdeel,
            LeeftijdsCategorie = classificatie.LeeftijdsCategorie,
            TeamNaam = classificatie.TeamNaam,
            Tegenstander = classificatie.Tegenstander,
            HeelVeld = classificatie.HeelVeld
        };

    /// <summary>
    /// Club-heuristiek-resolver voor niet-SQL "eigen team"-herkenning (#677). Een expliciet
    /// meegegeven clubCode-override (dry-run vanuit de GUI-clubswitcher, bijv. AllStars FC) heeft
    /// voorrang boven de proces-globale AppSettings-cache. Gebruik dit NOOIT voor SQL-filters —
    /// daarvoor gaat de clubCode al rechtstreeks als parameter naar PlannerDataAccess/PlannerService.
    /// </summary>
    private static string ResolveHeuristicClubCode(string? clubCodeOverride)
        => !string.IsNullOrWhiteSpace(clubCodeOverride) ? clubCodeOverride : SystemUtilities.AppSettings.GetOptionalClubCode();

}
