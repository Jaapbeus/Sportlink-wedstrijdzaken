using System.Globalization;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>Waar en wanneer het herplanverzoek wordt verwerkt; <paramref name="RechtstreeksVerzenden"/> is waar zonder reviewmodus.</summary>
public sealed record HerplanRoosterOpties(
    int DeadlineDagen, bool RechtstreeksVerzenden, DateOnly Vandaag, DateTimeOffset NuUtc);

/// <summary>
/// Wat alleen een databasetier kan: de bestaande beschikbaarheidscheck op de gewenste datum (alleen voor een thuiswedstrijd), de bestaande
/// herplancheck (terugval) en de clubinstelling voor het meesturen van de KNVB-kalender als bijlage.
/// </summary>
public sealed record HerplanTierFuncties(
    Func<string, Task<IAntwoordBeschikbaarheid>> ControleerGewensteDatumAsync,
    Func<long, Task<object?>> HerplanOptiesAsync,
    bool KnvbBijlageIngeschakeld);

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
        // #2045: een team met een andere speeldag dan de club staat niet in de teamkeuze van het rooster en krijgt
        // geen voorgestelde datums: het rooster zou de verkeerde dag tonen.
        var andereDag = TeamSpeeldag.IsAndereDag(
            await poort.HaalTeamSpeeldagenOpAsync(team), (await poort.HaalClubInstellingenOpAsync()).Speeldag);
        if (andereDag && string.IsNullOrEmpty(classificatie.GewensteDatum))
            return RoosterAntwoordJson.GeenVoorstellen(antwoordWedstrijd, RoosterAntwoordJson.RedenAndereSpeeldag);
        return string.IsNullOrEmpty(classificatie.GewensteDatum)
            ? await ZonderDatumAsync(poort, classificatie, opties, tier, vraag, antwoordWedstrijd)
            : await MetGewensteDatumAsync(poort, classificatie, opties, tier, vraag, antwoordWedstrijd, andereDag);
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
        if (uitkomst.Soort == TeamRoosterUitkomstSoort.WedstrijdNietEenduidig)
            return RoosterAntwoordJson.GeenVoorstellen(wedstrijd);
        if (uitkomst.Soort != TeamRoosterUitkomstSoort.Gevonden || uitkomst.Resultaat is not { } resultaat)
            return RoosterAntwoordJson.HerplanOpties(wedstrijd, await tier.HerplanOptiesAsync(wedstrijd.Wedstrijdcode));

        // De KNVB-kalender gaat mee zoals bij het eerdere "verzet zonder datum": alleen als de tegenstander vraagt.
        if (classificatie.NamensWie == NamensWie.Tegenstander && tier.KnvbBijlageIngeschakeld
            && resultaat.GekozenWedstrijd?.Wedstrijdcode == wedstrijd.Wedstrijdcode
            && !string.IsNullOrWhiteSpace(resultaat.Regio))
        {
            classificatie.VoegKnvbPdfBijlageToe = true;
            classificatie.KnvbBijlageRegio = resultaat.Regio;
            classificatie.KnvbBijlageSeizoen = resultaat.Seizoen.Naam;
        }

        if (resultaat.WieBeslist == WieBeslist.Knvb)
            return RoosterAntwoordJson.KnvbPlantOpnieuw(wedstrijd);
        return uitkomst.Voorstellen.Count > 0
            ? RoosterAntwoordJson.Voorstellen(wedstrijd, uitkomst.Voorstellen, uitkomst.ConceptKalenderGebruikt)
            : RoosterAntwoordJson.GeenVoorstellen(wedstrijd);
    }

    /// <summary>
    /// Herplannen naar een gewenste datum. Eerst beoordeelt het teamrooster de datum (bezet, programma onbekend, KNVB-oordeel):
    /// plant de KNVB zelf opnieuw in, dan volgt het antwoord zonder datums. Alleen een bevestigde datum (vrij, KNVB zegt dat het
    /// past, de clubs beslissen) mag met de beschikbaarheid van de eigen velden positief worden gepresenteerd, en die
    /// controle volgt alleen voor een thuiswedstrijd; bij een uitwedstrijd bevestigt de thuisclub veld en tijd.
    /// </summary>
    private static async Task<string> MetGewensteDatumAsync(
        ITeamRoosterPoort poort, BerichtClassificatie classificatie, HerplanRoosterOpties opties, HerplanTierFuncties tier,
        TeamRoosterVraag vraag, RoosterAntwoordWedstrijd wedstrijd, bool andereSpeeldag)
    {
        var gewenst = classificatie.GewensteDatum!;
        if (!DateOnly.TryParseExact(gewenst, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gewensteDatum))
            return RoosterAntwoordJson.MetGewensteDatum(wedstrijd, gewenst, await tier.ControleerGewensteDatumAsync(gewenst), null);

        var beoordeling = await TeamRoosterOrkestratie.HaalDatumBeoordelingOpAsync(poort, vraag, gewensteDatum, opties.Vandaag, opties.NuUtc);
        if (beoordeling?.KnvbPlantOpnieuw == true)
            return RoosterAntwoordJson.KnvbPlantOpnieuw(wedstrijd);

        // Dezelfde eigenaarsvoorwaarde als zonder datum: rechtstreeks verzenden vraagt een bewust gekozen categorie, en een
        // voorlopige clubveldbezetting (na de horizon) is nooit positief. Dan geen eigenveldcontrole en geen positief antwoord.
        var nietBevestigdReden = beoordeling?.NietBevestigdReden(opties.RechtstreeksVerzenden, wedstrijd.Uit);
        var bevestigd = beoordeling?.IsPositief == true && nietBevestigdReden is null;
        if (!bevestigd || wedstrijd.Uit)
        {
            var zonderVeld = bevestigd ? Alternatieven.Geen : await AlternatievenAsync(poort, vraag, opties, gewensteDatum, andereSpeeldag);
            return RoosterAntwoordJson.GewensteDatumZonderVeld(
                wedstrijd, gewenst,
                RoosterAntwoordJson.Aantekening(gewensteDatum, beoordeling, wedstrijd.Uit, zonderVeld.Dagen, nietBevestigdReden) with { ConceptKalender = zonderVeld.Concept });
        }

        var beschikbaarheid = await tier.ControleerGewensteDatumAsync(gewenst);
        var alternatieven = beschikbaarheid.Beschikbaar ? Alternatieven.Geen : await AlternatievenAsync(poort, vraag, opties, gewensteDatum, andereSpeeldag);
        var aantekening = RoosterAntwoordJson.Aantekening(gewensteDatum, beoordeling, false, alternatieven.Dagen) with { ConceptKalender = alternatieven.Concept };
        return RoosterAntwoordJson.MetGewensteDatum(wedstrijd, gewenst, beschikbaarheid, aantekening);
    }

    /// <summary>Hoogstens drie voorstelbare data, zonder de gewenste datum zelf; geen enkele voor een team met een andere speeldag (#2045).</summary>
    private static async Task<Alternatieven> AlternatievenAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, HerplanRoosterOpties opties, DateOnly gewensteDatum, bool andereSpeeldag)
    {
        if (andereSpeeldag)
            return Alternatieven.Geen;
        var uitkomst = await TeamRoosterOrkestratie.HaalVoorstellenOpAsync(
            poort, vraag, opties.Vandaag, opties.NuUtc, MaxVoorstellen + 1, MaxVeldChecks, opties.RechtstreeksVerzenden);
        var dagen = uitkomst.Voorstellen.Where(d => d.Datum != gewensteDatum).Take(MaxVoorstellen).ToList();
        return new Alternatieven(dagen, uitkomst.ConceptKalenderGebruikt && dagen.Count > 0);
    }

    /// <summary>De alternatieve data bij een gewenste datum; <paramref name="Concept"/>: ze komen uit een niet-gecontroleerde conceptkalender (#2045).</summary>
    private sealed record Alternatieven(IReadOnlyList<RoosterDag> Dagen, bool Concept)
    {
        public static readonly Alternatieven Geen = new([], false);
    }
}
