using Cronos;
using Microsoft.AspNetCore.Mvc;
using Planner.Shared.Sync;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Admin;

/// <summary>
/// De inhoudelijke validatie van <c>PUT /api/beheer/settings</c> (#1459), gedeeld door beide
/// <c>AdminSettingsFunction</c>-bestanden. Tot #1459 stond deze controle woordelijk in beide tiers
/// (codekwaliteitsregel 1); het toevoegen van de PDF-export-schakelaar maakte die kopie zichtbaar in
/// de tier-duplicatiemeting. Per tier blijft alleen de witte lijst van velden (de kolommen verschillen
/// per tier) en het wegschrijven.
/// </summary>
public static class AppSettingsValidatieCore
{
    /// <summary>Geldige waarden voor <c>KnvbStandaardRegio</c> — de PK-waarden van de KNVB-kalendertabel.</summary>
    public static readonly IReadOnlyList<string> GeldigeKnvbRegios =
        ["West", "Noord", "Oost", "Zuid", "Landelijk", "LandelijkJeugd"];

    /// <summary>Breedte van de kolom <c>SportlinkSpelactiviteit</c> (#1437).</summary>
    public const int MaxSpelactiviteitLengte = 100;

    /// <summary>Breedte van de kolom <c>FetchSchedule</c> in beide databasetiers.</summary>
    public const int MaxFetchScheduleLengte = 50;

    /// <summary>
    /// Geeft de 400-respons voor de eerste ongeldige wijziging, of <c>null</c> als alles klopt.
    /// <paramref name="changes"/> bevat alleen velden die de tier al door zijn witte lijst heeft gelaten.
    /// </summary>
    public static IActionResult? Valideer(IReadOnlyDictionary<string, string?> changes)
    {
        if (changes.TryGetValue("FetchSchedule", out var nieuweSchedule))
        {
            // Beide kolommen zijn NOT NULL en maximaal 50 tekens breed. Cronos accepteert ook
            // syntactisch geldige combinaties zonder enig volgend uitvoermoment.
            if (string.IsNullOrWhiteSpace(nieuweSchedule) || nieuweSchedule.Length > MaxFetchScheduleLengte
                || !CronExpression.TryParse(nieuweSchedule, CronFormat.IncludeSeconds, out var cron)
                || cron.GetNextOccurrence(DateTime.UtcNow) is null)
                return Fout($"FetchSchedule moet een uitvoerbare CRON-expressie van maximaal {MaxFetchScheduleLengte} tekens met 6 velden zijn.");
        }

        if (changes.TryGetValue("KnvbStandaardRegio", out var nieuweRegio)
            && !string.IsNullOrWhiteSpace(nieuweRegio)
            && !GeldigeKnvbRegios.Contains(nieuweRegio, StringComparer.Ordinal))
            return Fout($"Ongeldige KnvbStandaardRegio: '{nieuweRegio}'. Toegestaan: {string.Join(", ", GeldigeKnvbRegios)}.");

        // #2032: de kolom heeft een check-constraint; alleen "zaterdag" of "zondag" is geldig.
        if (changes.TryGetValue("Speeldag", out var nieuweSpeeldag) && !SpeeldagInstelling.IsGeldig(nieuweSpeeldag))
            return Fout("Speeldag moet zaterdag of zondag zijn.");

        // #2032: NOT NULL; alleen een expliciete aan/uit-waarde is geldig.
        if (changes.TryGetValue("DoordeweeksToegestaan", out var nieuweDoordeweeks) && nieuweDoordeweeks is not ("0" or "1" or "true" or "false"))
            return Fout("DoordeweeksToegestaan moet 0/1 (aan/uit) zijn.");

        // #1437: de kolom is 100 tekens breed; een te lange waarde geeft anders een databasefout (500).
        if (changes.TryGetValue("SportlinkSpelactiviteit", out var nieuweActiviteit) && nieuweActiviteit is { Length: > MaxSpelactiviteitLengte })
            return Fout($"Spelactiviteit mag maximaal {MaxSpelactiviteitLengte} tekens bevatten.");

        // #1459: de kolom is NOT NULL; alleen een expliciete aan/uit-waarde is geldig.
        if (changes.TryGetValue("PdfExportIngeschakeld", out var nieuwePdf) && nieuwePdf is not ("0" or "1" or "true" or "false"))
            return Fout("PdfExportIngeschakeld moet 0/1 (aan/uit) zijn.");

        // #1568 deel D: zelfde regel; een ontbrekende waarde telt elders als aan, dus nooit een vrije tekst toelaten.
        if (changes.TryGetValue("ZekerheidspoortActief", out var nieuwePoort) && nieuwePoort is not ("0" or "1" or "true" or "false"))
            return Fout("ZekerheidspoortActief moet 0/1 (aan/uit) zijn.");

        // #1715: de seizoensstartmaand is een geheel getal 1 t/m 12 (de kolom is NOT NULL); een lege of
        // vrije waarde zou het seizoenseinde en de bewaartermijn van persoonsgegevens verschuiven.
        if (changes.TryGetValue("SeasonStartMonth", out var nieuweMaand) && !SeizoenStartMaand.TryParse(nieuweMaand, out _))
            return Fout("SeasonStartMonth moet een maandnummer van 1 (januari) tot en met 12 (december) zijn.");

        if (changes.TryGetValue("OptimalisatieAanvang", out var aanvang)
            && !string.IsNullOrWhiteSpace(aanvang)
            && !TimeOnly.TryParseExact(aanvang, "HH:mm", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out _))
            return Fout("OptimalisatieAanvang moet een tijd in HH:mm zijn.");

        return null;
    }

    private static BadRequestObjectResult Fout(string melding) => new(new { error = melding });
}
