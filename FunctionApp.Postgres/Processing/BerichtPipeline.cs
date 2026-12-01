using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Planner.Shared.TeamResolution;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;
using FunctionApp.Postgres.Email;
using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using FunctionApp.Postgres.Sync;

namespace FunctionApp.Postgres.Processing;

/// <summary>
/// Postgres-tier-tegenhanger van <c>FunctionApp/Processing/BerichtPipeline.cs</c> (#889). Kanaal-
/// agnostische verwerkingspipeline voor inkomende berichten — geoefend door zowel het dry-run pad
/// (<c>EmailTestFunction</c>) als, sinds de #972-hotfix (#1044), de echte mailbox-getriggerde
/// <c>EmailProcessorFunction</c>.
///
/// <para>
/// Drie eerder gedocumenteerde afwijkingen ten opzichte van het SQL Server-origineel zijn
/// inmiddels vertaald: het "opponent kan ons team alsnog vinden"-pad sinds #1139
/// (<see cref="PlannerMatchRepository.FindMatchByOpponentAsync"/>, zie de
/// <c>BeschikbaarheidCheck</c>-tak hieronder), <c>TeamContactOpvragen</c>/<c>coachGevonden</c>
/// sinds #1140 (<see cref="AllstarsTestDataRepository.GetTeamleiderContactAsync"/>, zie die tak
/// hieronder), en het "verzet zonder datum"-pad (#561, KNVB-bijlage + vrije-zaterdagen-voorzet)
/// sinds #1141 (sinds #2032 op het teamrooster, zie <see cref="KnvbBijlageRegioAsync"/>; <see cref="KnvbKalenderRepository"/>
/// en <see cref="PostgresSeasonHelper.GetCurrentKnvbSeizoenAsync"/>.
/// </para>
/// </summary>
internal static partial class BerichtPipeline
{
    /// <summary>
    /// Corrigeert de datum van de AI-classificatie op basis van onderwerp en body. De regels
    /// (expliciete datum in onderwerp &gt; in de eigen tekst &gt; AI-datum met dagnaamcorrectie) staan sinds
    /// #1716 één keer in <see cref="BerichtDatumHeuristiek.CorrigeerDagDatum"/>.
    /// </summary>
    internal static void ValideerDagDatum(BerichtClassificatie classificatie, string emailBody, string onderwerp)
        => BerichtDatumHeuristiek.ValideerClassificatieDatum(classificatie, emailBody, onderwerp);

    /// <summary>
    /// Vertaalt de AI-classificatie naar de juiste Availability-/RescheduleService-aanroep.
    /// </summary>
    /// <param name="clubCode">
    /// Expliciete club-override (#677) — gebruikt door het dry-run pad (EmailTestFunction) om de
    /// GUI-clubswitcher (bijv. AllStars FC) te respecteren.
    /// </param>
    /// <param name="teamResolver">
    /// Teamnaam→TeamId-vertaallaag (#692/#889). Enige pad waarlangs een team wordt herkend.
    /// </param>
    internal static async Task<string> VerwerkMetPlannerAsync(
        BerichtClassificatie classificatie, InkomendBericht bericht, ILogger log,
        ITeamResolver teamResolver,
        string? clubCode = null, ClubAppSettingsSnapshot? clubSettings = null, TraceBuilder? trace = null, Func<ITeamFixtureContextRepository>? fixtureContextFactory = null, IAfzenderTeamBron? afzenderTeamBron = null)
    {
        var cc = ResolveHeuristicClubCode(clubCode);
        var eigenTeamHerkend = await EigenTeamBepaling.BereidPlannerVoorAsync(classificatie, teamResolver, cc, log, trace,
            fixtureContextFactory ?? (() => new FunctionApp.Postgres.TeamResolution.TeamFixtureContextRepository(PostgresDatabaseConfig.ConnectionString)),
            new AfzenderOpzoeking(afzenderTeamBron ?? new FunctionApp.Postgres.TeamResolution.PostgresAfzenderTeamBron(), bericht.Afzender, AfzenderTeamBepaling.ReplyToUitHeaders(bericht.InternetHeaders)));
        return await BerichtPlannerAfhandeling.VerwerkAsync(classificatie,
            () => VerwerkBeschikbaarheidAsync(classificatie, bericht, log, eigenTeamHerkend, clubCode, trace),
            () => VerwerkHerplanAsync(classificatie, bericht, log, cc, clubCode, clubSettings),
            () => VerwerkTeamContactAsync(classificatie, clubCode));
    }

    /// <summary>
    /// De KNVB-regio als de KNVB-kalender als bijlage meegaat (#561/#1141/#2032): alleen met een ingestelde
    /// <c>knvbStandaardRegio</c>, de PDF-bijlage-instelling aan en een (toekomstig) seizoen in <c>public.clubseason</c>;
    /// anders <c>null</c>. Nooit een regio gokken of hardcoden.
    /// </summary>
    private static async Task<string?> KnvbBijlageRegioAsync(ClubAppSettingsSnapshot? clubSettings, string clubCode, ILogger log)
    {
        var regio = clubSettings != null ? clubSettings.KnvbStandaardRegio : PostgresAppSettings.GetSetting("knvbStandaardRegio");
        var raw = clubSettings == null ? PostgresAppSettings.GetSetting("knvbPdfBijlageIngeschakeld") : null;
        var bijlageAan = clubSettings != null
            ? clubSettings.KnvbPdfBijlageIngeschakeld ?? false
            : !(string.IsNullOrWhiteSpace(raw) || raw == "0" || string.Equals(raw, "false", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(regio) || !bijlageAan)
        {
            log.LogInformation("VERZET-ZONDER-DATUM - geen knvbStandaardRegio ingesteld of KNVB-PDF-bijlage staat uit; geen bijlage");
            return null;
        }

        var seizoen = await PostgresSeasonHelper.GetCurrentKnvbSeizoenAsync(log, clubCode);
        return string.IsNullOrWhiteSpace(seizoen) ? null : regio;
    }

    /// <summary>
    /// Bouwt het antwoord via templates op basis van het classificatietype en response.
    /// Probeert eerst een DB-override op te halen via EmailTemplateService (#287).
    /// Valt terug op hardcoded defaults als er geen override is.
    /// </summary>
    internal static Task<(string onderwerp, string body)> BouwTemplateAntwoord(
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
    /// Club-heuristiek-resolver voor niet-SQL "eigen team"-herkenning (#677/#889). Bewust geen
    /// <c>PostgresClubScope.Resolve</c>: die gooit zonder primaire club, terwijl dit pad juist een
    /// lege uitkomst gracieus moet afhandelen (zie <see cref="BepaalEigenTeamEnTegenstanderAsync"/>).
    /// </summary>
    private static string ResolveHeuristicClubCode(string? clubCodeOverride)
        => !string.IsNullOrWhiteSpace(clubCodeOverride) ? clubCodeOverride : (PostgresAppSettings.GetSetting("clubCode") ?? "");

}
