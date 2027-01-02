using FunctionApp.Postgres.Email;
using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.TeamResolution;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;

namespace FunctionApp.Postgres.Processing;

// #1628: de verwerking per verzoektype van VerwerkMetPlannerAsync (CA1502), met dezelfde volgorde van
// controles, JSON-uitvoer en trace-regels als voorheen. Alleen de indeling is veranderd.
internal static partial class BerichtPipeline
{
    /// <summary>
    /// Beschikbaarheidscheck (#1861): eerst een herkend eigen team (anders de wedervraag om het team, of het
    /// antwoord dat de wedstrijd tegen de genoemde tegenstander op die datum al staat), dan een bruikbare datum,
    /// dan een bekende speelduur (anders handmatige planning), en pas dan multi-datum of de enkelvoudige check.
    /// De keuzes staan in <see cref="BeschikbaarheidVoorwaarden"/>; hier alleen de opzoekingen.
    /// </summary>
    private static async Task<string> VerwerkBeschikbaarheidAsync(
        BerichtClassificatie classificatie, InkomendBericht bericht, ILogger log,
        bool eigenTeamHerkend, string? clubCode, TraceBuilder? trace)
    {
        var alleDatums = BerichtDatumHeuristiek.ExpandDoordeweeksDatums(
            classificatie.GetAlleDatums(), bericht.Onderwerp, bericht.Body ?? "");
        trace?.Datum(alleDatums);

        // De connectiestring wordt pas gelezen als er echt een query volgt: uitgangen zonder query (geen team en
        // geen tegenstander, geen datum) werken ook zonder databaseconfiguratie (#1816).
        if (!eigenTeamHerkend)
            return await BeschikbaarheidVoorwaarden.ZonderEigenTeamAsync(classificatie, alleDatums,
                (tegenstander, datum) => PlannerMatchRepository.FindMatchByOpponentAsync(
                    PostgresDatabaseConfig.ConnectionString, tegenstander, datum, clubCode), trace);

        // #1730: elke modeldatum wordt strikt gevalideerd vóór plannercheck en antwoord; de keuze
        // (lijst vóór losse datum, zonder bruikbare datum "datumOnbekend") staat in Planner.Shared.
        var datums = ModelDatum.VoorBeschikbaarheid(alleDatums, classificatie.Datum);
        if (datums.Count == 0) return PlannerAntwoordJson.DatumOnbekend();

        var cs = PostgresDatabaseConfig.ConnectionString;
        var handmatig = await BeschikbaarheidVoorwaarden.ControleerSpeelduurAsync(classificatie,
            categorie => PlannerSettingsRepository.GetSpeeltijdAsync(cs, categorie, PostgresClubScope.Resolve(clubCode)), trace);
        if (handmatig != null) return handmatig;

        if (datums.Count > 1)
            return await PlannerAntwoordJson.MultiDatumAsync(datums, async datum =>
                await AvailabilityService.CheckAvailabilityAsync(cs, BouwBeschikbaarheidRequest(classificatie, datum), log, clubCode));

        // Dezelfde datum als de datumcontrole hierboven: anders loopt de plannercheck over een andere
        // datum dan de rest van de verwerking.
        classificatie.Datum = datums[0];

        var checkResponse = await AvailabilityService.CheckAvailabilityAsync(
            cs, BouwBeschikbaarheidRequest(classificatie, datums[0]), log, clubCode);
        return JsonConvert.SerializeObject(checkResponse);
    }

    /// <summary>De klok van het herplanpad; alleen de tests zetten hem vast (datumafhankelijke velden en regels).</summary>
    internal static Func<DateTimeOffset> HerplanKlok { get; set; } = NederlandseBedrijfsKlok.NuUtc;

    /// <summary>
    /// Herplanverzoek (#2032): de afhandeling staat in <see cref="HerplanRoosterVerwerking"/> (wedstrijdbepaling,
    /// deadline, voorstellen uit het teamrooster); deze tier levert de poort en de eigen planner-aanroepen.
    /// </summary>
    private static Task<string> VerwerkHerplanAsync(
        BerichtClassificatie classificatie, InkomendBericht bericht, ILogger log, string cc, string? clubCode,
        ClubAppSettingsSnapshot? clubSettings)
    {
        if (HerplanRoosterVerwerking.OnvoldoendeGegevens(classificatie) is { } onvoldoende)
            return Task.FromResult(onvoldoende);

        var cs = PostgresDatabaseConfig.ConnectionString;
        var deadlineDagen = clubSettings?.HerplanDeadlineDagen
            ?? (int.TryParse(PostgresAppSettings.GetSetting("herplanDeadlineDagen"), out var dd) ? dd : 8);
        var nuUtc = HerplanKlok().ToUniversalTime();
        var opties = new HerplanRoosterOpties(deadlineDagen, clubSettings is { EmailReviewModusActief: false },
            NederlandseBedrijfsKlok.Vandaag(nuUtc, TimeZoneInfo.FindSystemTimeZoneById), nuUtc);
        var poort = new PostgresTeamRoosterPoort(cs, PostgresClubScope.Resolve(clubCode), log, opties.Vandaag);
        var tier = new HerplanTierFuncties(
            async datum => await AvailabilityService.CheckAvailabilityAsync(cs, new CheckAvailabilityRequest
            {
                Datum = datum, LeeftijdsCategorie = classificatie.LeeftijdsCategorie,
                TeamNaam = classificatie.TeamNaam, Dagdeel = classificatie.Dagdeel
            }, log, clubCode, uitTeSluitenOefenwedstrijd: null, opties.Vandaag),
            async code => await RescheduleService.CheckRescheduleAvailabilityAsync(cs, new HerplanCheckRequest
            {
                Wedstrijdcode = code, VoorkeurTijd = classificatie.AanvangsTijd, Dagdeel = classificatie.Dagdeel,
                Richting = BerichtTekstHeuristiek.DetecteerRichting(bericht.Onderwerp, bericht.Body ?? "")
            }, log, clubCode),
            KnvbBijlageIngeschakeld(clubSettings));
        return HerplanRoosterVerwerking.VerwerkAsync(poort, classificatie, opties, tier);
    }

    private static async Task<string> VerwerkTeamContactAsync(
        BerichtClassificatie classificatie, string? clubCode)
    {
        if (string.IsNullOrWhiteSpace(classificatie.TeamNaam))
            return PlannerAntwoordJson.TeamContact(null, false);

        // clubCode meegeven zodat een dry-run met de demoklub geselecteerd niet de
        // begeleidingscontacten van de productieclub raadpleegt (#677/#706), zelfde
        // reden als het SQL Server-origineel.
        var contact = await AllstarsTestDataRepository.GetTeamleiderContactAsync(
            PostgresDatabaseConfig.ConnectionString, classificatie.TeamNaam, clubCode);
        return PlannerAntwoordJson.TeamContact(classificatie.TeamNaam, contact != null);
    }
}
