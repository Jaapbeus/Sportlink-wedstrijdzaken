namespace Planner.Shared.Knvb;

/// <summary>Verplaatsen van competitiewedstrijden in categorie A (handboek §2.8 en KNVB Assist).</summary>
internal static class KnvbRegelsCategorieA
{
    private const AkkoordNodig Akkoord = AkkoordNodig.Tegenstander | AkkoordNodig.Knvb;

    public static KnvbUitkomst Beoordeel(
        KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, SpoorKalender kalender, DateOnly vandaag)
    {
        var niveau = KnvbNiveaus.Bepaal(c.Klasse, c.Competitie, c.LeeftijdsCategorie);
        var jaren = KnvbHulp.SeizoenJaren(c.Seizoen);
        if (niveau == KnvbNiveau.Onbekend || jaren is null)
            return b.Onbekend(Akkoord, null, "Het niveau van deze competitie is niet herkend, dus de regels zijn niet te toetsen.");
        if (vandaag > c.OorspronkelijkeDatum.AddDays(-3))
            return b.PastNiet(Akkoord, null, "Een wijziging moet uiterlijk 3 dagen voor de wedstrijd zijn doorgegeven.");
        var speeldagen = kalender.Dagen.Where(d => d.Dagtype == KalenderDagtype.Competitie)
            .Select(d => d.Datum).OrderDescending().ToList();
        var sleutel = KnvbHulp.WeekendSleutel(c.OorspronkelijkeDatum);
        if (speeldagen.Count > 0 && speeldagen[0] == sleutel)
            return b.PastNiet(Akkoord, null, "De laatste speeldag van de competitie kan niet worden verplaatst.");
        if (speeldagen.Count > 1 && speeldagen[1] == sleutel)
            return b.Onbekend(Akkoord, null,
                $"De bronnen spreken elkaar tegen: het {KnvbBronnen2026.HandboekNaam} sluit alleen de laatste speeldag van verplaatsen uit, "
                + $"{KnvbBronnen2026.AssistNaam} sluit de laatste twee speeldagen uit. Dit is de een-na-laatste speeldag.");
        if (niveau == KnvbNiveau.MannenStandaard && kandidaat > c.OorspronkelijkeDatum
            && c.OorspronkelijkeDatum >= new DateOnly(jaren.Value.Tweede, 5, 1))
            return NaEersteMei(b, speeldagen, sleutel, kandidaat);

        return niveau switch
        {
            KnvbNiveau.JeugdDivisie or KnvbNiveau.JeugdHoofdklasse => Jeugd(b, c, kandidaat, jaren.Value),
            KnvbNiveau.MannenStandaard => EerstvolgendeSpeelronde(b, c, kandidaat, kalender),
            KnvbNiveau.Vrouwen2E => TermijnNaOorspronkelijk(b, c, kandidaat, 21, jaren.Value.Tweede),
            _ => TermijnNaOorspronkelijk(b, c, kandidaat, 14, jaren.Value.Tweede)
        };
    }

    private static KnvbUitkomst NaEersteMei(KnvbBeoordeling b, List<DateOnly> speeldagen, DateOnly sleutel, DateOnly kandidaat)
    {
        var volgende = speeldagen.Where(d => d > sleutel).DefaultIfEmpty().Min();
        if (volgende != default && KnvbHulp.WeekendSleutel(kandidaat) >= volgende)
            return b.PastNiet(Akkoord, null, "Een wedstrijd van 1 mei of later moet vóór de eerstvolgende speelronde worden gespeeld en kan niet naar een latere datum.");
        return b.Onbekend(Akkoord, null,
                $"De bronnen spreken elkaar tegen: {KnvbBronnen2026.AssistNaam} laat standaardteams mannen na 1 mei niet naar een latere datum verplaatsen, "
                + $"het {KnvbBronnen2026.HandboekNaam} noemt die grens niet voor standaardteams.");
    }

    private static KnvbUitkomst Jeugd(KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, (int Eerste, int Tweede) jaren)
    {
        var najaar = c.OorspronkelijkeDatum.Year == jaren.Eerste;
        var handboek = najaar ? new DateOnly(jaren.Eerste, 12, 12) : new DateOnly(jaren.Tweede, 5, 15);
        var assist = handboek.AddDays(1);
        if (kandidaat <= handboek)
            return b.Past(Akkoord, handboek, $"Uiterlijk {KnvbHulp.Tekst(handboek)}.");
        if (kandidaat <= assist)
            return b.Onbekend(Akkoord, handboek,
                $"De bronnen spreken elkaar tegen: het {KnvbBronnen2026.HandboekNaam} noemt {KnvbHulp.Tekst(handboek)} als uiterste datum, "
                + $"{KnvbBronnen2026.AssistNaam} noemt {KnvbHulp.Tekst(assist)}.");
        return b.PastNiet(Akkoord, handboek, $"Na de uiterste datum van {KnvbHulp.Tekst(handboek)}.");
    }

    private static KnvbUitkomst EerstvolgendeSpeelronde(KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, SpoorKalender kalender)
    {
        var volgende = kalender.Dagen.Where(d => d.Dagtype == KalenderDagtype.Competitie
                && d.Datum > KnvbHulp.WeekendSleutel(c.OorspronkelijkeDatum))
            .Select(d => (DateOnly?)d.Datum).Min();
        if (volgende is null)
            return b.Onbekend(Akkoord, null, "Er is geen volgende speelronde in de kalender om tegen te toetsen.");
        var uiterste = volgende.Value.AddDays(-1);
        return KnvbHulp.WeekendSleutel(kandidaat) < volgende.Value
            ? b.Past(Akkoord, uiterste, "De wedstrijd wordt gespeeld vóór de eerstvolgende speelronde.")
            : b.PastNiet(Akkoord, uiterste, "De wedstrijd moet vóór de eerstvolgende speelronde worden gespeeld.");
    }

    private static KnvbUitkomst TermijnNaOorspronkelijk(KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, int dagen, int tweedeJaar)
    {
        var uiterste = c.OorspronkelijkeDatum.AddDays(dagen);
        if (kandidaat > c.OorspronkelijkeDatum && c.OorspronkelijkeDatum >= new DateOnly(tweedeJaar, 5, 1))
            return b.PastNiet(Akkoord, null, "Een wedstrijd van 1 mei of later kan niet naar een latere datum.");
        return kandidaat <= uiterste
            ? b.Past(Akkoord, uiterste, $"Uiterlijk {dagen} dagen na de oorspronkelijke datum ({KnvbHulp.Tekst(uiterste)}).")
            : b.PastNiet(Akkoord, uiterste, $"Meer dan {dagen} dagen na de oorspronkelijke datum; uiterlijk {KnvbHulp.Tekst(uiterste)}.");
    }
}
