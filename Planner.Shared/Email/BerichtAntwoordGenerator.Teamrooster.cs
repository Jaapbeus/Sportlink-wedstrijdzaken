namespace Planner.Shared.Email;

// Tekstdelen van de herplanantwoorden die het teamrooster gebruiken (#2032): kandidatenlijst, voorgestelde
// data met akkoord en de aanvulling bij een gewenste datum. De sjablonen staan in AntwoordSjabloonCatalogus;
// hier alleen de placeholders. Geen clubspecifieke waarden: alle gegevens komen uit het plannerresponse.
public static partial class BerichtAntwoordGenerator
{
    /// <summary>De wedstrijd plus <c>bijlage_zin</c> (alleen gevuld als de KNVB-kalender als bijlage meegaat).</summary>
    public static Dictionary<string, string> RoosterWedstrijdPlaceholders(IAntwoordWedstrijd? wedstrijd, bool knvbBijlage)
    {
        var placeholders = WedstrijdPlaceholders(wedstrijd);
        placeholders["bijlage_zin"] = knvbBijlage ? KnvbBijlageZin : "";
        return placeholders;
    }

    /// <summary>De wedstrijd, <c>bijlage_zin</c> en <c>reden_zin</c> (een voorafgaande spatie plus de reden, of leeg; #2045).</summary>
    public static Dictionary<string, string> RoosterGeenVoorstellenPlaceholders(IAntwoordWedstrijd? wedstrijd, bool knvbBijlage, string? reden)
    {
        var placeholders = RoosterWedstrijdPlaceholders(wedstrijd, knvbBijlage);
        placeholders["reden_zin"] = string.IsNullOrWhiteSpace(reden) ? "" : " " + reden.Trim();
        return placeholders;
    }

    /// <summary>De wedstrijd, <c>bijlage_zin</c> en <c>voorstellen</c>: de data met veld, tijd, benodigd akkoord en de slotzin.</summary>
    public static Dictionary<string, string> RoosterVoorstellenPlaceholders(
        IAntwoordWedstrijd? wedstrijd, IReadOnlyList<RoosterAntwoordVoorstel> voorstellen, bool knvbBijlage)
    {
        var placeholders = RoosterWedstrijdPlaceholders(wedstrijd, knvbBijlage);
        placeholders["voorstellen"] = VoorstellenTekst(voorstellen);
        return placeholders;
    }

    /// <summary>De wedstrijd plus <c>gewenste_datum</c> en <c>mogelijkheden</c> zonder beschikbaarheid van de eigen velden (zie <see cref="GewensteDatumZonderVeldTekst"/>).</summary>
    public static Dictionary<string, string> RoosterGewensteDatumPlaceholders(IAntwoordWedstrijd? wedstrijd, RoosterAantekening aantekening)
    {
        var placeholders = WedstrijdPlaceholders(wedstrijd);
        placeholders["gewenste_datum"] = FormatDatum(aantekening.Datum);
        placeholders["mogelijkheden"] = GewensteDatumZonderVeldTekst(aantekening);
        return placeholders;
    }

    /// <summary>
    /// Wat we over de gewenste datum kunnen zeggen zonder veldbeschikbaarheid. Eerst of de datum te bevestigen is: het team
    /// speelt al, het programma is onbekend, het KNVB-oordeel ontbreekt of is onbekend of de KNVB zegt nee. Is de datum te
    /// bevestigen en de wedstrijd een uitwedstrijd, dan bevestigt de thuisclub veld en tijd (het KNVB-oordeel staat in
    /// <see cref="RoosterAanvullingTekst"/>). Nooit een claim over de eigen velden.
    /// </summary>
    public static string GewensteDatumZonderVeldTekst(RoosterAantekening a)
    {
        var datum = FormatDatum(a.Datum);
        var reden = string.IsNullOrWhiteSpace(a.Reden) ? "" : $" {a.Reden.Trim()}";
        var statusReden = string.IsNullOrWhiteSpace(a.StatusReden) ? "" : $" {a.StatusReden.Trim()}";
        if (a.Status == "bezet")
            return $"Het team speelt op {datum} al een wedstrijd, dus die datum kan niet.";
        if (a.Status == "programma-onbekend")
            return $"Of de wedstrijd op {datum} kan, kunnen we nog niet bevestigen.{statusReden}";
        if (a.Oordeel == "past-niet")
            return $"Volgens de KNVB-regels kan de wedstrijd niet op {datum}.{reden}";
        if (!a.Bevestigd)
            return $"Of de wedstrijd op {datum} kan, kunnen we nog niet bevestigen.{reden}";
        return $"Op {datum} is dit een uitwedstrijd: de thuisclub bevestigt veld en tijd.";
    }

    /// <summary><c>kandidaten</c>: per wedstrijd datum, tijd, thuis of uit en de tegenstander.</summary>
    public static Dictionary<string, string> RoosterKandidatenPlaceholders(IReadOnlyList<RoosterAntwoordKandidaat> kandidaten)
    {
        var placeholders = NieuwePlaceholders();
        placeholders["kandidaten"] = string.Concat(kandidaten.Select(k =>
            $"- {FormatDatum(k.Datum)}{(string.IsNullOrEmpty(k.AanvangsTijd) ? "" : $" om {k.AanvangsTijd}")}, "
            + $"{(k.Uit ? "uit" : "thuis")} tegen {k.Tegenstander}\n")).TrimEnd();
        return placeholders;
    }

    /// <summary>De data met een slotzin dat de tegenstander nog akkoord moet geven; ook de placeholder <c>voorstellen</c>.</summary>
    internal static string VoorstellenTekst(IReadOnlyList<RoosterAntwoordVoorstel> voorstellen)
    {
        var tekst = string.Concat(voorstellen.Select(VoorstelRegel));
        return tekst + "\nDit zijn voorstellen: de tegenstander moet hier nog mee akkoord gaan.";
    }

    private static string VoorstelRegel(RoosterAntwoordVoorstel v)
    {
        var regel = $"- {FormatDatum(v.Datum)}";
        if (v.ThuisclubBevestigt)
            regel += ": de thuisclub bevestigt veld en tijd";
        else if (!string.IsNullOrEmpty(v.AanvangsTijd))
            regel += $" om {v.AanvangsTijd}{(string.IsNullOrEmpty(v.VeldNaam) ? "" : $" op {v.VeldNaam}")}";

        var akkoord = AkkoordZin(v.Akkoord, v.ThuisclubBevestigt);
        if (akkoord.Length > 0)
            regel += $". {akkoord}";
        if (v.OefenwedstrijdWijkt)
            regel += ". Let op: de oefenwedstrijd van het team op die dag moet dan wijken";
        return regel + "\n";
    }

    /// <summary>Het benodigde akkoord in gewone taal; leeg als er niets nodig is.</summary>
    internal static string AkkoordZin(IReadOnlyList<string> akkoord, bool thuisclubAlGenoemd)
    {
        var delen = new List<string>();
        if (akkoord.Contains("tegenstander")) delen.Add("akkoord van de tegenstander");
        if (akkoord.Contains("knvb")) delen.Add("akkoord van de KNVB");
        if (akkoord.Contains("thuisclub") && !thuisclubAlGenoemd) delen.Add("bevestiging van veld en tijd door de thuisclub");
        if (akkoord.Contains("melden-bij-knvb")) delen.Add("melding bij de KNVB");
        return delen.Count == 0 ? "" : "Nodig: " + string.Join(", ", delen);
    }

    /// <summary>
    /// De aanvulling onder het antwoord op een gewenste datum: wat de KNVB-regels voor die datum zeggen en,
    /// als die datum niet past of onzeker is, alternatieven. Leeg als er niets te melden is.
    /// </summary>
    public static string RoosterAanvullingTekst(RoosterAantekening? aantekening)
    {
        if (aantekening is null)
            return "";

        var datum = FormatDatum(aantekening.Datum);
        var tekst = "";
        // Bij een aantekening met status staat het oordeel in de tekst zelf (GewensteDatumZonderVeldTekst), behalve als de datum bevestigd is.
        if (aantekening.Oordeel is not null && (aantekening.Status is null || aantekening.Bevestigd))
        {
            var reden = string.IsNullOrWhiteSpace(aantekening.Reden) ? "" : $" {aantekening.Reden.Trim()}";
            var akkoord = AkkoordZin(aantekening.Akkoord, false);
            tekst = aantekening.Oordeel switch
            {
                "past" => $"Volgens de KNVB-regels kan de wedstrijd op {datum}.{reden}{(akkoord.Length > 0 ? " " + akkoord + "." : "")}",
                "past-niet" => $"Volgens de KNVB-regels kan de wedstrijd niet op {datum}.{reden}",
                _ => $"Of de wedstrijd op {datum} volgens de KNVB-regels kan, weten we nog niet.{reden}",
            };
        }

        if (aantekening.Alternatieven.Count > 0)
            tekst += (tekst.Length > 0 ? "\n\n" : "") + "Als alternatief kunnen we de volgende data voorstellen:\n"
                + VoorstellenTekst(aantekening.Alternatieven);
        return tekst;
    }

    /// <summary>De waarschuwing in het reviewblok (alleen coördinator) dat de voorstellen uit een niet-gecontroleerde conceptkalender komen (#2045).</summary>
    internal static string TeamroosterWaarschuwingRegel(BerichtClassificatie classificatie)
        => string.IsNullOrWhiteSpace(classificatie.TeamroosterWaarschuwing) ? "" : $"LET OP: {classificatie.TeamroosterWaarschuwing}\n";

    /// <summary>De regel in het reviewblok (alleen coördinator): team, wedstrijd en de pagina Teamrooster.</summary>
    internal static string TeamroosterReviewRegel(BerichtClassificatie classificatie)
        => string.IsNullOrWhiteSpace(classificatie.TeamroosterVerwijzing) ? "" : $"Teamrooster: {classificatie.TeamroosterVerwijzing}\n";
}
