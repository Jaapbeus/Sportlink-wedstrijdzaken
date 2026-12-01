using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>Wat de aanvrager vraagt: een team (id of naam) en optioneel een wedstrijd en een portie velddagen.</summary>
public sealed record TeamRoosterVraag(
    int? TeamId, string? TeamNaam, long? Wedstrijdcode = null, DateOnly? VeldVanaf = null, int VeldAantal = TeamRoosterOrkestratie.StandaardVeldAantal);

public enum TeamRoosterUitkomstSoort { Gevonden, TeamNietGevonden, GeenSeizoen }

/// <summary><paramref name="Voorstellen"/> is alleen gevuld door <c>HaalVoorstellenOpAsync</c>.</summary>
public sealed record TeamRoosterUitkomst(
    TeamRoosterUitkomstSoort Soort, TeamRoosterResultaat? Resultaat, IReadOnlyList<RoosterDag> Voorstellen)
{
    /// <summary>Er zijn voorstellen gedaan op basis van een conceptkalender (#2045): de beoordelaar moet de KNVB-regels zelf nalopen.</summary>
    public bool ConceptKalenderGebruikt => Resultaat is { ConceptKalenderGebruikt: true } && Voorstellen.Count > 0;
}

/// <summary>
/// Tier-onafhankelijke control flow van het teamrooster (#2032): gegevens ophalen via <see cref="ITeamRoosterPoort"/>,
/// de kern in <c>Planner.Shared</c> laten rekenen en de veldcheck alleen aanroepen voor vrije thuisdagen.
/// </summary>
public static partial class TeamRoosterOrkestratie
{
    public const int StandaardVeldAantal = 8;
    public const int MaxVeldAantal = 12;
    private static readonly TimeSpan MaxDekkingsLeeftijd = TimeSpan.FromHours(48);
    private static readonly TimeSpan JobTerugblik = TimeSpan.FromDays(14);
    private const string DagdeelDoordeweeks = "avond";

    private sealed record Voorbereiding(TeamRoosterInvoer Invoer, RoosterTeam Team, TimeOnly? GekozenAanvang, DateOnly? ClubHorizon);

    public static async Task<TeamRoosterUitkomst> HaalOpAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, DateOnly vandaag, DateTimeOffset nuUtc)
    {
        var (fout, voorbereiding) = await BereidVoorAsync(poort, vraag, vandaag, nuUtc);
        if (voorbereiding is null)
            return fout!;

        var eerste = TeamRoosterBouwer.Bouw(voorbereiding.Invoer);
        var aantal = Math.Clamp(vraag.VeldAantal, 1, MaxVeldAantal);
        var doelen = eerste.VeldNogTeControleren
            .Where(d => vraag.VeldVanaf is not { } vanaf || d >= vanaf)
            .Where(d => IsVrij(eerste, d))
            .Take(aantal)
            .ToList();

        var uitkomsten = new Dictionary<DateOnly, VeldUitkomst>();
        foreach (var datum in doelen)
            uitkomsten[datum] = await ControleerVeldAsync(poort, voorbereiding, eerste, datum);

        var resultaat = TeamRoosterBouwer.Bouw(voorbereiding.Invoer with { VeldUitkomsten = uitkomsten });
        return new TeamRoosterUitkomst(TeamRoosterUitkomstSoort.Gevonden, resultaat, []);
    }

    /// <summary>
    /// Voor het e-mailantwoord: controleert de velddagen één voor één, vroegste eerst, tot
    /// <see cref="RoosterVoorstellen.Kies"/> <paramref name="maxVoorstellen"/> rijen geeft, er niets meer te controleren
    /// valt of <paramref name="maxVeldChecks"/> checks zijn gedaan. Dagen die nooit voorgesteld kunnen worden (doordeweeks, of een datum
    /// die volgens de KNVB niet past) worden niet gecontroleerd. Bij rechtstreeks verzenden met een standaardcategorie volgt geen enkele veldcheck.
    /// </summary>
    public static async Task<TeamRoosterUitkomst> HaalVoorstellenOpAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, DateOnly vandaag, DateTimeOffset nuUtc,
        int maxVoorstellen, int maxVeldChecks, bool rechtstreeksVerzenden)
    {
        // #2045: in reviewmodus (een beoordelaar ziet elk antwoord) telt een conceptkalender voor de voorstellen; rechtstreeks niet.
        var (fout, voorbereiding) = await BereidVoorAsync(poort, vraag, vandaag, nuUtc, conceptKalenderToestaan: !rechtstreeksVerzenden);
        if (voorbereiding is null)
            return fout!;

        var resultaat = TeamRoosterBouwer.Bouw(voorbereiding.Invoer);
        if (rechtstreeksVerzenden && resultaat.CategorieIsStandaard)
            return new TeamRoosterUitkomst(TeamRoosterUitkomstSoort.Gevonden, resultaat, []);

        var uitkomsten = new Dictionary<DateOnly, VeldUitkomst>();
        var gekozen = RoosterVoorstellen.Kies(resultaat, maxVoorstellen, rechtstreeksVerzenden);
        for (var checks = 0; gekozen.Count < maxVoorstellen && checks < maxVeldChecks; checks++)
        {
            var volgende = resultaat.VeldNogTeControleren
                .Where(d => KanVoorstelbaarWorden(resultaat, d))
                .Select(d => (DateOnly?)d)
                .FirstOrDefault();
            if (volgende is not { } datum)
                break;

            uitkomsten[datum] = await ControleerVeldAsync(poort, voorbereiding, resultaat, datum);
            resultaat = TeamRoosterBouwer.Bouw(voorbereiding.Invoer with { VeldUitkomsten = new Dictionary<DateOnly, VeldUitkomst>(uitkomsten) });
            gekozen = RoosterVoorstellen.Kies(resultaat, maxVoorstellen, rechtstreeksVerzenden);
        }

        return new TeamRoosterUitkomst(TeamRoosterUitkomstSoort.Gevonden, resultaat, gekozen);
    }

    private static bool IsVrij(TeamRoosterResultaat resultaat, DateOnly datum) =>
        resultaat.Dagen.Any(d => d.Datum == datum && d.Status == DagStatus.Vrij);

    /// <summary>Alleen een vrije, niet-doordeweekse dag waarvan de KNVB zegt dat de datum past, kan nog voorstelbaar worden.</summary>
    private static bool KanVoorstelbaarWorden(TeamRoosterResultaat resultaat, DateOnly datum) =>
        resultaat.Dagen.Any(d => d.Datum == datum && d.Status == DagStatus.Vrij && !d.Doordeweeks
            && d.Knvb?.Oordeel == DatumOordeel.Past);

    private static async Task<VeldUitkomst> ControleerVeldAsync(
        ITeamRoosterPoort poort, Voorbereiding voorbereiding, TeamRoosterResultaat resultaat, DateOnly datum)
    {
        var dag = resultaat.Dagen.First(d => d.Datum == datum);
        var vraag = new VeldControleVraag(
            datum, voorbereiding.Team.Naam, voorbereiding.Team.LeeftijdsCategorie,
            dag.Doordeweeks ? null : voorbereiding.GekozenAanvang,
            dag.Doordeweeks ? DagdeelDoordeweeks : null,
            dag.Oefenwedstrijd);
        var antwoord = await poort.ControleerVeldAsync(vraag);
        var invoer = voorbereiding.Invoer;
        var gedekt = DekkingRegel.Beoordeel(invoer.Jobs, datum, invoer.NuUtc, MaxDekkingsLeeftijd).Gedekt
            && voorbereiding.ClubHorizon is { } horizon && datum <= horizon;
        return VeldUitkomstVertaling.Uit(antwoord, vraag.GewensteAanvang, dag.Oefenwedstrijd is not null, gedekt);
    }

    private static async Task<(TeamRoosterUitkomst? Fout, Voorbereiding? Klaar)> BereidVoorAsync(
        ITeamRoosterPoort poort, TeamRoosterVraag vraag, DateOnly vandaag, DateTimeOffset nuUtc, bool conceptKalenderToestaan = false)
    {
        var team = await poort.ZoekTeamAsync(vraag.TeamId, vraag.TeamNaam);
        if (team is null)
            return (Zonder(TeamRoosterUitkomstSoort.TeamNietGevonden), null);

        var seizoenen = await poort.HaalSeizoenenOpAsync();
        var (seizoen, wedstrijden) = await KiesSeizoenEnWedstrijdenAsync(poort, team, seizoenen, vraag.Wedstrijdcode, vandaag);
        if (seizoen is null || wedstrijden is null)
            return (Zonder(TeamRoosterUitkomstSoort.GeenSeizoen), null);

        var instellingen = await poort.HaalClubInstellingenOpAsync();
        var referentie = KiesReferentieWedstrijd(wedstrijden, vraag.Wedstrijdcode, vandaag);
        var (categorie, bron) = KnvbCategorieBepaling.Bepaal(team.HandmatigeCategorie, referentie?.Competitie, referentie?.Klasse);
        // #2045: alleen senioren hebben het speelschema van de poule nodig voor hun spoor.
        var speelschema = KnvbSporen.IsSenioren(team.LeeftijdsCategorie, referentie?.Competitie, referentie?.Klasse)
            ? await poort.HaalSpeelschemaOpAsync(team) : null;
        var spoor = KnvbSporen.Bepaal(team.LeeftijdsCategorie, categorie, referentie?.Competitie, referentie?.Klasse, speelschema);
        var regio = await poort.HaalTeamRegioOpAsync(team.TeamId, seizoen.Naam) ?? instellingen.IngesteldeKalenderRegio;
        var kalender = regio is null || spoor is null ? null : await poort.HaalKalenderOpAsync(seizoen.Naam, regio, spoor);
        // Alleen status concept; alleen-startdatum en ontbrekend blijven altijd zonder voorstellen.
        var conceptGebruikt = conceptKalenderToestaan && kalender is { Status: KalenderStatus.Concept };
        if (conceptGebruikt)
            kalender = kalender! with { Status = KalenderStatus.Gecontroleerd };
        var jobs = await poort.HaalDekkingJobsOpAsync(nuUtc - JobTerugblik);

        var invoer = new TeamRoosterInvoer
        {
            Team = team.Naam,
            TeamId = team.TeamId,
            Wedstrijden = wedstrijden,
            Seizoen = seizoen,
            Speeldag = instellingen.Speeldag,
            CategorieBron = bron,
            SportlinkMeldtCategorieA = KnvbCategorieBepaling.MeldtSportlinkCategorieA(team.HandmatigeCategorie, referentie?.Competitie, referentie?.Klasse),
            Vandaag = vandaag,
            NuUtc = nuUtc,
            Jobs = jobs,
            MaxDekkingsLeeftijd = MaxDekkingsLeeftijd,
            Kalender = kalender,
            ConceptKalenderGebruikt = conceptGebruikt,
            Perioden = kalender is null ? [] : SpoorPerioden.Bepaal(kalender, seizoen.Van, seizoen.TotEnMet),
            Regelset = KnvbRegelsets.VoorSeizoen(seizoen.Naam),
            Categorie = categorie,
            CategorieIsStandaard = bron == CategorieBron.Standaard,
            LeeftijdsCategorie = team.LeeftijdsCategorie,
            Spoor = spoor,
            Regio = regio,
            GekozenWedstrijdcode = vraag.Wedstrijdcode,
            DoordeweeksToegestaan = instellingen.DoordeweeksToegestaan,
            SnipperdagGebruikt = await poort.IsSnipperdagGebruiktAsync(team.TeamId, seizoen.Naam),
        };
        var gekozen = vraag.Wedstrijdcode is null ? null : wedstrijden.FirstOrDefault(w =>
            w.Wedstrijdcode == vraag.Wedstrijdcode && w.Status is WedstrijdStatus.Gepland or WedstrijdStatus.Afgelast);
        return (null, new Voorbereiding(invoer, team, gekozen?.Aanvang, await poort.HaalClubProgrammaHorizonAsync()));
    }

    /// <summary>Met een wedstrijdcode: het seizoen van die wedstrijd; anders (of als ze niet bestaat) het seizoen van vandaag.</summary>
    private static async Task<(SeizoenPeriode? Seizoen, IReadOnlyList<RoosterWedstrijd>? Wedstrijden)> KiesSeizoenEnWedstrijdenAsync(
        ITeamRoosterPoort poort, RoosterTeam team, IReadOnlyList<SeizoenPeriode> seizoenen, long? wedstrijdcode, DateOnly vandaag)
    {
        if (seizoenen.Count == 0)
            return (null, null);

        IReadOnlyList<RoosterWedstrijd>? alle = null;
        SeizoenPeriode? seizoen = null;
        if (wedstrijdcode is { } code)
        {
            alle = await poort.HaalWedstrijdenOpAsync(team, seizoenen.Min(s => s.Van), seizoenen.Max(s => s.TotEnMet));
            var wedstrijd = alle.FirstOrDefault(w => w.Wedstrijdcode == code);
            seizoen = wedstrijd is null ? null : seizoenen.FirstOrDefault(s => s.Van <= wedstrijd.Datum && wedstrijd.Datum <= s.TotEnMet);
        }

        seizoen ??= Seizoenskeuze.Kies(seizoenen, vandaag);
        if (seizoen is null)
            return (null, null);

        var wedstrijden = alle is null
            ? await poort.HaalWedstrijdenOpAsync(team, seizoen.Van, seizoen.TotEnMet)
            : alle.Where(w => seizoen.Van <= w.Datum && w.Datum <= seizoen.TotEnMet).ToList();
        return (seizoen, wedstrijden);
    }

    /// <summary>Gekozen wedstrijd, anders de eerstvolgende competitiewedstrijd, anders de meest recente.</summary>
    private static RoosterWedstrijd? KiesReferentieWedstrijd(IReadOnlyList<RoosterWedstrijd> wedstrijden, long? wedstrijdcode, DateOnly vandaag)
    {
        if (wedstrijdcode is { } code && wedstrijden.FirstOrDefault(w => w.Wedstrijdcode == code) is { } gekozen)
            return gekozen;

        var competitie = wedstrijden.Where(w => w.Soort == WedstrijdSoort.Competitie).ToList();
        return competitie.Where(w => w.Datum >= vandaag).OrderBy(w => w.Datum).FirstOrDefault()
            ?? competitie.OrderByDescending(w => w.Datum).FirstOrDefault();
    }

    private static TeamRoosterUitkomst Zonder(TeamRoosterUitkomstSoort soort) => new(soort, null, []);
}
