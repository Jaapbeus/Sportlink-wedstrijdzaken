using Newtonsoft.Json;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Shared.Email;

/// <summary>
/// De wedstrijd zoals het herplanantwoord (#2032) hem uit het teamrooster kent. De propertynamen volgen het
/// plannerresponse van de tiers (<c>Wedstrijd</c>, <c>Datum</c>, <c>AanvangsTijd</c>, <c>VeldNaam</c>), zodat de
/// bestaande antwoorden (te laat, gewenste datum) dit ongewijzigd lezen; <see cref="Uit"/> en de rest zijn extra.
/// </summary>
public sealed record RoosterAntwoordWedstrijd(
    long Wedstrijdcode, string Wedstrijd, string Datum, string AanvangsTijd, string? VeldNaam,
    string Team, string Tegenstander, bool Uit, bool Afgelast) : IAntwoordWedstrijd;

/// <summary>Eén voorgestelde datum. <paramref name="Akkoord"/> gebruikt de waarden van het teamrooster (tegenstander, knvb, thuisclub, melden-bij-knvb).</summary>
public sealed record RoosterAntwoordVoorstel(
    string Datum, string? VeldNaam, string? AanvangsTijd, bool ThuisclubBevestigt,
    IReadOnlyList<string> Akkoord, bool OefenwedstrijdWijkt);

/// <summary>Een kandidaatwedstrijd in de vraag om verduidelijking.</summary>
public sealed record RoosterAntwoordKandidaat(string Datum, string? AanvangsTijd, bool Uit, string Tegenstander);

/// <summary>
/// Wat het antwoord op een herplanverzoek mét gewenste datum erbij zegt over de KNVB-regels en alternatieven.
/// <paramref name="Status"/> (bezet, vrij of programma-onbekend) en <paramref name="StatusReden"/> zeggen of de datum
/// bevestigd kan worden; <paramref name="WieBeslist"/> is clubs, knvb of onbekend. Zonder <paramref name="Status"/> (oudere
/// vorm) gelden de regels van vóór de bevestigingscontrole. <paramref name="Uit"/>: een uitwedstrijd, de thuisclub beslist
/// over veld en tijd.
/// </summary>
public sealed record RoosterAantekening(
    string Datum, string? Oordeel, string? Reden, IReadOnlyList<string> Akkoord, string? UitersteDatum,
    IReadOnlyList<RoosterAntwoordVoorstel> Alternatieven,
    string? Status = null, string? StatusReden = null, string? WieBeslist = null, bool Uit = false, bool ConceptKalender = false)
{
    /// <summary>Waar als de datum volgens het teamrooster bevestigd kan worden: vrij, de KNVB zegt dat het past en de clubs beslissen.</summary>
    public bool Bevestigd => Status == "vrij" && Oordeel == "past" && WieBeslist == "clubs";
}

/// <summary>
/// De JSON-antwoorden van het herplanpad dat het teamrooster gebruikt (#2032), op beide databasetiers gelijk. De
/// vlaggen (<c>wedstrijdVerduidelijking</c>, <c>knvbPlantOpnieuw</c>, <c>roosterVoorstellen</c>,
/// <c>roosterGeenVoorstellen</c>) zijn contract met <see cref="TemplateAntwoordBouwer"/>. Elk antwoord met een
/// bepaalde wedstrijd bevat <c>wedstrijd</c> (<see cref="RoosterAntwoordWedstrijd"/>) en <c>roosterVerwijzing</c>
/// voor het reviewblok.
/// </summary>
public static class RoosterAntwoordJson
{
    public static RoosterAntwoordWedstrijd Wedstrijd(string team, RoosterWedstrijd w)
    {
        var uit = w.ThuisUit == ThuisUit.Uit;
        return new RoosterAntwoordWedstrijd(
            w.Wedstrijdcode ?? 0, uit ? $"{w.Tegenstander} - {team}" : $"{team} - {w.Tegenstander}",
            Datum(w.Datum), Tijd(w.Aanvang), uit ? null : w.Veld, team, w.Tegenstander, uit,
            w.Status == WedstrijdStatus.Afgelast);
    }

    /// <summary>De regel voor het reviewblok: team, wedstrijd en de pagina waar de club het rooster ziet. Geen link: er is geen app-adres ingesteld.</summary>
    public static string Verwijzing(string team, RoosterAntwoordWedstrijd? wedstrijd)
    {
        var wat = wedstrijd is null
            ? "meerdere wedstrijden komen in aanmerking"
            : $"wedstrijd op {AntwoordTekst.Datum(wedstrijd.Datum)} tegen {wedstrijd.Tegenstander}";
        return $"{team}, {wat}. De club kan dit nakijken op de pagina \"Teamrooster\".";
    }

    public static string Verduidelijking(string team, IReadOnlyList<RoosterWedstrijd> kandidaten)
        => JsonConvert.SerializeObject(new
        {
            wedstrijdVerduidelijking = true,
            team,
            kandidaten = kandidaten.OrderBy(k => k.Datum).ThenBy(k => k.Aanvang)
                .Select(k => new RoosterAntwoordKandidaat(Datum(k.Datum), Tijd(k.Aanvang), k.ThuisUit == ThuisUit.Uit, k.Tegenstander)).ToList(),
            roosterVerwijzing = Verwijzing(team, null),
        });

    public static string KnvbPlantOpnieuw(RoosterAntwoordWedstrijd wedstrijd)
        => JsonConvert.SerializeObject(new
        {
            knvbPlantOpnieuw = true, wedstrijd, roosterVerwijzing = Verwijzing(wedstrijd.Team, wedstrijd),
        });

    /// <summary><paramref name="conceptKalender"/>: de voorstellen komen uit een conceptkalender (#2045); alleen de reviewmail waarschuwt daarvoor.</summary>
    public static string Voorstellen(RoosterAntwoordWedstrijd wedstrijd, IReadOnlyList<RoosterDag> dagen, bool conceptKalender = false)
        => JsonConvert.SerializeObject(new
        {
            roosterVoorstellen = true, wedstrijd, voorstellen = dagen.Select(Voorstel).ToList(), roosterConceptKalender = conceptKalender,
            roosterVerwijzing = Verwijzing(wedstrijd.Team, wedstrijd),
        });

    /// <summary>Het antwoord zonder datums; <paramref name="reden"/> is een optionele zin in gewone taal (bijvoorbeeld een andere speeldag, #2045).</summary>
    public static string GeenVoorstellen(RoosterAntwoordWedstrijd wedstrijd, string? reden = null)
        => JsonConvert.SerializeObject(new
        {
            roosterGeenVoorstellen = true, wedstrijd, roosterGeenVoorstellenReden = reden,
            roosterVerwijzing = Verwijzing(wedstrijd.Team, wedstrijd),
        });

    /// <summary>De reden bij een team met een andere speeldag dan de club (#2045).</summary>
    public const string ConceptKalenderWaarschuwing =
        "De KNVB-kalender van dit spoor is nog niet gecontroleerd: de voorgestelde data komen uit een conceptkalender. "
        + "Loop de KNVB-regels zelf na voordat je dit antwoord verstuurt.";

    public const string RedenAndereSpeeldag =
        "Dit team speelt op een andere dag dan de gewone speeldag van de club, dus we stellen hiervoor geen datums voor.";

    /// <summary>Het bestaande antwoord met gewenste datum, aangevuld met het KNVB-oordeel en eventuele alternatieven.</summary>
    public static string MetGewensteDatum(
        RoosterAntwoordWedstrijd wedstrijd, string gewensteDatum, object? beschikbaarheid, RoosterAantekening? aantekening)
        => JsonConvert.SerializeObject(new
        {
            wedstrijd, gewensteDatum, beschikbaarheid, roosterAantekening = aantekening,
            roosterVerwijzing = Verwijzing(wedstrijd.Team, wedstrijd),
        });

    /// <summary>
    /// Het antwoord op een gewenste datum zonder beschikbaarheid van de eigen velden: de datum is niet te bevestigen
    /// (programma onbekend, KNVB-oordeel ontbreekt of is onbekend, KNVB zegt nee, het team speelt al), of de wedstrijd is
    /// een uitwedstrijd en de thuisclub bevestigt veld en tijd. Bewust zonder <c>beschikbaarheid</c>: dan bestaat er geen
    /// positieve veldsuggestie om per ongeluk te tonen.
    /// </summary>
    public static string GewensteDatumZonderVeld(RoosterAntwoordWedstrijd wedstrijd, string gewensteDatum, RoosterAantekening aantekening)
        => JsonConvert.SerializeObject(new
        {
            roosterGewensteDatum = true, wedstrijd, gewensteDatum, roosterAantekening = aantekening,
            roosterVerwijzing = Verwijzing(wedstrijd.Team, wedstrijd),
        });

    /// <summary>Het herplanantwoord met de opties van de bestaande herplancheck (terugval als het rooster niet beschikbaar is).</summary>
    public static string HerplanOpties(RoosterAntwoordWedstrijd wedstrijd, object? herplanOpties)
        => JsonConvert.SerializeObject(new
        {
            wedstrijd, herplanOpties, roosterVerwijzing = Verwijzing(wedstrijd.Team, wedstrijd),
        });

    public static RoosterAantekening Aantekening(DateOnly datum, KnvbUitkomst? knvb, IReadOnlyList<RoosterDag> alternatieven)
        => new(Datum(datum), knvb is null ? null : Oordeel(knvb.Oordeel), knvb?.Reden,
            knvb is null ? [] : Akkoord(knvb.Akkoord), knvb?.UitersteDatum is { } d ? Datum(d) : null,
            alternatieven.Select(Voorstel).ToList());

    /// <summary>De aantekening bij een beoordeelde datum, met de status van de dag en wie beslist (voor de bevestigingscontrole).</summary>
    public static RoosterAantekening Aantekening(
        DateOnly datum, RoosterDatumBeoordeling? beoordeling, bool uit, IReadOnlyList<RoosterDag> alternatieven,
        string? nietBevestigdReden = null)
    {
        var basis = Aantekening(datum, beoordeling?.Dag.Knvb, alternatieven);
        if (beoordeling is null)
            return basis with { Status = "onbekend", Uit = uit };
        return basis with
        {
            Status = nietBevestigdReden is not null ? "programma-onbekend"
                : beoordeling.Dag.Status switch { DagStatus.Bezet => "bezet", DagStatus.Vrij => "vrij", _ => "programma-onbekend" },
            StatusReden = nietBevestigdReden ?? beoordeling.Dag.StatusReden,
            WieBeslist = beoordeling.WieBeslist switch { WieBeslist.ClubsOnderling => "clubs", WieBeslist.Knvb => "knvb", _ => "onbekend" },
            Uit = uit,
        };
    }

    public static RoosterAntwoordVoorstel Voorstel(RoosterDag dag)
    {
        var uit = dag.Veld?.Oordeel == VeldOordeel.Uitwedstrijd;
        return new RoosterAntwoordVoorstel(
            Datum(dag.Datum), uit ? null : dag.Veld?.Slot?.VeldNaam,
            uit ? null : dag.Veld?.Slot is { } slot ? Tijd(slot.Aanvang) : null, uit,
            dag.Knvb is null ? [] : Akkoord(dag.Knvb.Akkoord),
            dag.Veld?.MogelijkAlsOefenwedstrijdWijkt == true);
    }

    private static string Oordeel(DatumOordeel oordeel) => oordeel switch
    {
        DatumOordeel.Past => "past",
        DatumOordeel.PastNiet => "past-niet",
        _ => "onbekend",
    };

    /// <summary>De waarden van het benodigde akkoord zoals het teamrooster ze noemt.</summary>
    public static List<string> Akkoord(AkkoordNodig akkoord)
    {
        var lijst = new List<string>();
        if (akkoord.HasFlag(AkkoordNodig.Tegenstander)) lijst.Add("tegenstander");
        if (akkoord.HasFlag(AkkoordNodig.Knvb)) lijst.Add("knvb");
        if (akkoord.HasFlag(AkkoordNodig.ThuisclubVeldEnTijd)) lijst.Add("thuisclub");
        if (akkoord.HasFlag(AkkoordNodig.MeldenBijKnvb)) lijst.Add("melden-bij-knvb");
        return lijst;
    }

    private static string Datum(DateOnly d) => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    private static string Tijd(TimeOnly? t) => t?.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture) ?? "";
}
