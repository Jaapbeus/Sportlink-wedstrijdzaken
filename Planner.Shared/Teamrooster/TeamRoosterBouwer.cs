using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

/// <summary>
/// Bouwt het teamrooster (#2032): per speeldag eerst de bezetting, dan of de dag aantoonbaar vrij is, en pas
/// bij een gekozen wedstrijd veld en KNVB-regels. Puur: geen database, geen klok; alle datums komen uit de invoer.
/// </summary>
public static class TeamRoosterBouwer
{
    private const int AantalWekenDoordeweeks = 6;

    public static TeamRoosterResultaat Bouw(TeamRoosterInvoer invoer)
    {
        var (gekozen, knvbContext, wie, ctx) = MaakRijContext(invoer);

        var dagen = SpeeldagDatums(invoer).Select(d => RoosterRijBouwer.Bouw(invoer, d, false, ctx)).ToList();
        if (invoer.DoordeweeksToegestaan && gekozen is not null && wie == WieBeslist.ClubsOnderling)
            dagen.AddRange(DoordeweekseDagen(invoer, dagen, ctx));

        var status = invoer.ConceptKalenderGebruikt ? KalenderStatus.Concept : invoer.Kalender?.Status ?? KalenderStatus.Ontbreekt;
        return new TeamRoosterResultaat
        {
            Team = invoer.Team,
            TeamId = invoer.TeamId,
            Seizoen = invoer.Seizoen,
            Speeldag = invoer.Speeldag,
            Categorie = invoer.Categorie,
            CategorieIsStandaard = invoer.CategorieIsStandaard,
            CategorieBron = invoer.CategorieBron,
            SportlinkMeldtCategorieA = invoer.SportlinkMeldtCategorieA,
            Spoor = invoer.Spoor,
            Regio = invoer.Regio,
            KalenderStatus = status,
            ConceptKalenderGebruikt = invoer.ConceptKalenderGebruikt,
            GekozenWedstrijd = gekozen,
            Situatie = knvbContext?.Situatie,
            Fase = gekozen is null ? null : (invoer.GekozenIndeling ?? FaseHerkenning.Herken(gekozen.Competitie, gekozen.Klasse, gekozen.Poule)),
            WieBeslist = wie,
            Melding = Melding(invoer, gekozen, wie, status),
            Snipperdag = knvbContext is null || invoer.Regelset is null ? null : invoer.Regelset.Snipperdag(knvbContext, invoer.SnipperdagGebruikt),
            AanvangstijdAanwijzing = knvbContext is null ? null : invoer.Regelset?.AanvangstijdAanwijzing(knvbContext, invoer.Vandaag),
            DekkingBijgewerktOpUtc = invoer.Jobs.Where(j => j.Geslaagd).Select(j => (DateTimeOffset?)j.AfgerondOpUtc).Max(),
            Dagen = Rangschik(dagen),
            AfgelastZonderNieuweDatum = MetStatus(invoer, WedstrijdStatus.Afgelast),
            Gestaakt = MetStatus(invoer, WedstrijdStatus.Gestaakt),
            KiesbareWedstrijden = Kiesbaar(invoer),
            VeldNogTeControleren = ctx.VeldNogTeControleren.Distinct().Order().ToList(),
        };
    }

    /// <summary>
    /// Beoordeelt één gewenste datum voor de gekozen wedstrijd met dezelfde rijregels als het raster: bezet, programma
    /// onbekend (dekking of publicatie ontbreekt) of vrij met het KNVB-oordeel. Ook een datum buiten de vaste speeldag.
    /// <paramref name="clubHorizon"/> is de laatste datum van het clubprogramma (zoals bij het raster); erna is de veldbezetting voorlopig.
    /// </summary>
    public static RoosterDatumBeoordeling BeoordeelDatum(TeamRoosterInvoer invoer, DateOnly datum, DateOnly? clubHorizon = null)
    {
        var (gekozen, _, wie, ctx) = MaakRijContext(invoer);
        var dag = RoosterRijBouwer.Bouw(invoer, datum, false, ctx);
        var gedekt = DekkingRegel.Beoordeel(invoer.Jobs, datum, invoer.NuUtc, invoer.MaxDekkingsLeeftijd).Gedekt
            && clubHorizon is { } horizon && datum <= horizon;
        return new RoosterDatumBeoordeling(dag, dag.Knvb?.WieBeslist ?? wie)
        {
            CategorieIsStandaard = invoer.CategorieIsStandaard,
            KalenderRegioOntbreekt = gekozen?.Soort != WedstrijdSoort.Oefenwedstrijd && string.IsNullOrWhiteSpace(invoer.Regio),
            ClubVeldVoorlopig = !gedekt,
        };
    }

    /// <summary>De gekozen wedstrijd, haar KNVB-context, wie beslist en wat alle rijen daarvan delen.</summary>
    private static (RoosterWedstrijd? Gekozen, KnvbWedstrijdContext? Knvb, WieBeslist? Wie, RijContext Ctx) MaakRijContext(TeamRoosterInvoer invoer)
    {
        var gekozen = KiesWedstrijd(invoer);
        var knvbContext = gekozen is null ? null : MaakContext(invoer, gekozen);
        var wie = BepaalWie(invoer, knvbContext);
        return (gekozen, knvbContext, wie, new RijContext { Gekozen = gekozen, Knvb = knvbContext, KnvbBeslist = wie == WieBeslist.Knvb });
    }

    private static RoosterWedstrijd? KiesWedstrijd(TeamRoosterInvoer invoer)
    {
        if (invoer.GekozenWedstrijdcode is not { } code)
            return null;
        return invoer.Wedstrijden.FirstOrDefault(w =>
            w.Wedstrijdcode == code && w.Status is WedstrijdStatus.Gepland or WedstrijdStatus.Afgelast);
    }

    /// <summary>De KNVB-context van de gekozen wedstrijd; ook voor een oordeel over een datum buiten het raster (e-mail, #2032).</summary>
    public static KnvbWedstrijdContext MaakContext(TeamRoosterInvoer invoer, RoosterWedstrijd gekozen) => new(
        gekozen.Status == WedstrijdStatus.Afgelast ? Situatie.Inhalen : Situatie.Verplaatsen,
        gekozen.Soort, gekozen.Datum, gekozen.ThuisUit, invoer.Categorie, invoer.CategorieIsStandaard,
        invoer.LeeftijdsCategorie, invoer.GekozenCompetitie ?? gekozen.Competitie, invoer.GekozenKlasse ?? gekozen.Klasse, invoer.Spoor,
        (invoer.GekozenIndeling ?? FaseHerkenning.Herken(gekozen.Competitie, gekozen.Klasse, gekozen.Poule)).Fase,
        invoer.Seizoen.Naam, invoer.Seizoen.TotEnMet, invoer.Speeldag);

    private static WieBeslist? BepaalWie(TeamRoosterInvoer invoer, KnvbWedstrijdContext? context)
    {
        if (context is null)
            return null;
        return invoer.Regelset?.WieBeslist(context) ?? WieBeslist.Onbekend;
    }

    private static string? Melding(TeamRoosterInvoer invoer, RoosterWedstrijd? gekozen, WieBeslist? wie, KalenderStatus status)
    {
        if (wie == WieBeslist.Knvb)
            return "De KNVB plant deze wedstrijd opnieuw in.";
        if (status == KalenderStatus.AlleenStartdatum)
            return "Startdatum bekend, verplaatsingsregels nog onbekend.";
        if (invoer.GekozenWedstrijdcode is not null && gekozen is null)
            return "De gekozen wedstrijd is niet gevonden of staat niet meer gepland of afgelast.";
        return null;
    }

    private static IEnumerable<DateOnly> SpeeldagDatums(TeamRoosterInvoer invoer)
    {
        for (var d = invoer.Vandaag; d <= invoer.Seizoen.TotEnMet; d = d.AddDays(1))
            if (d.DayOfWeek == invoer.Speeldag)
                yield return d;
    }

    private static IEnumerable<RoosterDag> DoordeweekseDagen(TeamRoosterInvoer invoer, List<RoosterDag> speeldagen, RijContext ctx)
    {
        var eersteMaandag = invoer.Vandaag.AddDays(-(((int)invoer.Vandaag.DayOfWeek + 6) % 7));
        for (var week = 0; week < AantalWekenDoordeweeks; week++)
        {
            var maandag = eersteMaandag.AddDays(7 * week);
            var zondag = maandag.AddDays(6);
            if (speeldagen.Any(r => r.Datum >= maandag && r.Datum <= zondag && r.Voorstelbaar))
                continue;
            for (var i = 0; i < 4; i++)
            {
                var datum = maandag.AddDays(i);
                if (datum > invoer.Vandaag && datum <= invoer.Seizoen.TotEnMet)
                    yield return RoosterRijBouwer.Bouw(invoer, datum, true, ctx);
            }
        }
    }

    private static IReadOnlyList<RoosterDag> Rangschik(List<RoosterDag> dagen)
    {
        var geordend = dagen.OrderBy(d => d.Datum).ToList();
        var rang = geordend
            .Select((d, index) => (d, index))
            .Where(x => x.d.Voorstelbaar)
            .OrderBy(x => x.d.Datum)
            .ThenBy(x => x.d.Knvb?.IsInhaaldag == true ? 0 : 1)
            .ThenBy(x => x.d.Veld?.Slot?.AfwijkendVanGebruikelijk == true ? 1 : 0)
            .ThenBy(x => x.d.Oefenwedstrijd is null ? 0 : 1)
            .Select((x, n) => (x.index, rang: n + 1))
            .ToDictionary(x => x.index, x => x.rang);
        return geordend.Select((d, index) => rang.TryGetValue(index, out var r) ? d with { Rang = r } : d).ToList();
    }

    /// <summary>Elke geplande wedstrijd na vandaag (ook buiten de vaste speeldag) en elke afgelaste; zelf geplande oefenwedstrijden zonder code vallen af.</summary>
    private static IReadOnlyList<RoosterWedstrijd> Kiesbaar(TeamRoosterInvoer invoer) =>
        invoer.Wedstrijden
            .Where(w => !(w.ZelfGepland && w.Wedstrijdcode is null))
            .Where(w => w.Status == WedstrijdStatus.Afgelast || (w.Status == WedstrijdStatus.Gepland && w.Datum > invoer.Vandaag))
            .OrderBy(w => w.Datum).ThenBy(w => w.Aanvang)
            .ToList();

    private static IReadOnlyList<RoosterWedstrijd> MetStatus(TeamRoosterInvoer invoer, WedstrijdStatus status) =>
        invoer.Wedstrijden.Where(w => w.Status == status).OrderBy(w => w.Datum).ToList();
}
