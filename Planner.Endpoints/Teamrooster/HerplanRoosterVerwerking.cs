using System.Globalization;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>Waar en wanneer het herplanverzoek wordt verwerkt; <paramref name="RechtstreeksVerzenden"/> is waar zonder reviewmodus.</summary>
public sealed record HerplanRoosterOpties(
    int DeadlineDagen, bool RechtstreeksVerzenden, DateOnly Vandaag, DateTimeOffset NuUtc);

/// <summary>
/// Wat alleen een databasetier kan: de bestaande beschikbaarheidscheck op de gewenste datum, de bestaande
/// herplancheck (terugval) en de KNVB-regio als de KNVB-kalender als bijlage meegaat (<c>null</c> = geen bijlage).
/// </summary>
public sealed record HerplanTierFuncties(
    Func<string, Task<IAntwoordBeschikbaarheid>> ControleerGewensteDatumAsync,
    Func<long, Task<object?>> HerplanOptiesAsync,
    Func<Task<string?>> KnvbBijlageRegioAsync);

/// <summary>
/// Het herplanpad van de e-mailverwerking op basis van het teamrooster (#2032), voor beide databasetiers gelijk:
/// wedstrijdbepaling (thuis én uit, ook afgelast), de "te laat"-controle alleen voor een geplande wedstrijd, en
/// zonder gewenste datum hoogstens drie voorstellen uit het rooster. Het resultaat is het plannerresponse (JSON).
/// </summary>
public static class HerplanRoosterVerwerking
{
    public const int MaxVoorstellen = 3;
    public const int MaxVeldChecks = 12;

    public static async Task<string> VerwerkAsync(
        ITeamRoosterPoort poort, BerichtClassificatie classificatie, HerplanRoosterOpties opties, HerplanTierFuncties tier)
    {
        if (OnvoldoendeGegevens(classificatie) is { } fout)
            return fout;
        ModelDatum.TryParse(classificatie.Datum, out var datum);

        var team = await poort.ZoekTeamAsync(null, classificatie.TeamNaam);
        var bepaling = team is null ? null : await BepaalAsync(poort, team, classificatie, datum, opties.Vandaag);
        if (team is null || bepaling is null || bepaling.Uitkomst == BepalingUitkomst.Geen)
            return PlannerAntwoordJson.HerplanWedstrijdNietGevonden(classificatie.TeamNaam, classificatie.Datum);
        if (bepaling.Uitkomst == BepalingUitkomst.Meerdere)
            return RoosterAntwoordJson.Verduidelijking(team.Naam, bepaling.Kandidaten);

        var wedstrijd = bepaling.Wedstrijd!;
        var antwoordWedstrijd = RoosterAntwoordJson.Wedstrijd(team.Naam, wedstrijd);
        if (wedstrijd.Status == WedstrijdStatus.Gepland
            && PlannerAntwoordJson.HerplanTeLaat(antwoordWedstrijd, antwoordWedstrijd.Datum, opties.DeadlineDagen, opties.Vandaag) is { } teLaat)
            return teLaat;

        var vraag = new TeamRoosterVraag(team.TeamId, null, wedstrijd.Wedstrijdcode);
        return string.IsNullOrEmpty(classificatie.GewensteDatum)
            ? await ZonderDatumAsync(poort, classificatie, opties, tier, vraag, antwoordWedstrijd)
            : await MetGewensteDatumAsync(poort, classificatie, opties, tier, vraag, antwoordWedstrijd);
    }

    /// <summary>Het antwoord als team of een bruikbare datum ontbreekt, anders <c>null</c>. De tiers roepen dit aan vóór ze een databasepoort openen.</summary>
    public static string? OnvoldoendeGegevens(BerichtClassificatie classificatie)
        => string.IsNullOrEmpty(classificatie.TeamNaam) || string.IsNullOrEmpty(classificatie.Datum)
            || !ModelDatum.TryParse(classificatie.Datum, out _)
            ? PlannerAntwoordJson.OnvoldoendeHerplanGegevens()
            : null;

    /// <summary>Alle wedstrijden met Sportlink-code van het team in het seizoen van de datum; zelf geplande oefenwedstrijden zonder code vallen af.</summary>
    private static async Task<WedstrijdBepalingResultaat?> BepaalAsync(
        ITeamRoosterPoort poort, RoosterTeam team, BerichtClassificatie classificatie, DateOnly datum, DateOnly vandaag)
    {
        var seizoen = Seizoenskeuze.Kies(await poort.HaalSeizoenenOpAsync(), datum);
        if (seizoen is null)
            return null;

        var wedstrijden = (await poort.HaalWedstrijdenOpAsync(team, seizoen.Van, seizoen.TotEnMet))
            .Where(w => w.Wedstrijdcode is not null).ToList();
        return WedstrijdBepaling.Bepaal(wedstrijden, new WedstrijdAanwijzing(datum, classificatie.Tegenstander), vandaag);
    }

    private static async Task<string> ZonderDatumAsync(
        ITeamRoosterPoort poort, BerichtClassificatie classificatie, HerplanRoosterOpties opties, HerplanTierFuncties tier,
        TeamRoosterVraag vraag, RoosterAntwoordWedstrijd wedstrijd)
    {
        var uitkomst = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(
            poort, vraag, opties.Vandaag, opties.NuUtc, MaxVoorstellen, MaxVeldChecks, opties.RechtstreeksVerzenden);
        if (uitkomst.Soort != TeamRoosterUitkomstSoort.Gevonden || uitkomst.Resultaat is not { } resultaat)
            return RoosterAntwoordJson.HerplanOpties(wedstrijd, await tier.HerplanOptiesAsync(wedstrijd.Wedstrijdcode));

        // De KNVB-kalender gaat mee zoals bij het eerdere "verzet zonder datum": alleen als de tegenstander vraagt.
        if (classificatie.NamensWie == NamensWie.Tegenstander && await tier.KnvbBijlageRegioAsync() is { } regio)
        {
            classificatie.VoegKnvbPdfBijlageToe = true;
            classificatie.KnvbBijlageRegio = regio;
        }

        if (resultaat.WieBeslist == WieBeslist.Knvb)
            return RoosterAntwoordJson.KnvbPlantOpnieuw(wedstrijd);
        return uitkomst.Voorstellen.Count > 0
            ? RoosterAntwoordJson.Voorstellen(wedstrijd, uitkomst.Voorstellen)
            : RoosterAntwoordJson.GeenVoorstellen(wedstrijd);
    }

    private static async Task<string> MetGewensteDatumAsync(
        ITeamRoosterPoort poort, BerichtClassificatie classificatie, HerplanRoosterOpties opties, HerplanTierFuncties tier,
        TeamRoosterVraag vraag, RoosterAntwoordWedstrijd wedstrijd)
    {
        var gewenst = classificatie.GewensteDatum!;
        var beschikbaarheid = await tier.ControleerGewensteDatumAsync(gewenst);
        RoosterAantekening? aantekening = null;
        if (DateOnly.TryParseExact(gewenst, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gewensteDatum))
        {
            var knvb = await TeamRoosterOrkestratie.HaalDatumOordeelOpAsync(poort, vraag, gewensteDatum, opties.Vandaag, opties.NuUtc);
            var geenVeld = !wedstrijd.Uit && !beschikbaarheid.Beschikbaar;
            var alternatieven = knvb is null or { Oordeel: not DatumOordeel.Past } || geenVeld
                ? await AlternatievenAsync(poort, vraag, opties, gewensteDatum, knvb)
                : [];
            aantekening = RoosterAntwoordJson.Aantekening(gewensteDatum, knvb, alternatieven);
        }

        return RoosterAntwoordJson.MetGewensteDatum(wedstrijd, gewenst, beschikbaarheid, aantekening);
    }

    /// <summary>Hoogstens drie voorstelbare data, zonder de gewenste datum zelf; niets als de KNVB zelf herplant.</summary>
    private static async Task<IReadOnlyList<RoosterDag>> AlternatievenAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, HerplanRoosterOpties opties, DateOnly gewensteDatum, KnvbUitkomst? knvb)
    {
        if (knvb?.WieBeslist == WieBeslist.Knvb)
            return [];
        var uitkomst = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(
            poort, vraag, opties.Vandaag, opties.NuUtc, MaxVoorstellen + 1, MaxVeldChecks, opties.RechtstreeksVerzenden);
        return uitkomst.Voorstellen.Where(d => d.Datum != gewensteDatum).Take(MaxVoorstellen).ToList();
    }
}
