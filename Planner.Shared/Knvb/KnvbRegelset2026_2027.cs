using Planner.Shared.Teamrooster;

namespace Planner.Shared.Knvb;

/// <summary>
/// De verplaatsingsregels van seizoen 2026/2027 (handboek §2.8 en KNVB Assist). De regels per groep staan in
/// <see cref="KnvbRegelsCategorieA"/> en <see cref="KnvbRegelsCategorieB"/>; de bronnen staan als gegevens in
/// <see cref="Regels"/>. Ontbreekt kalender, spoor of niveau, dan is het oordeel Onbekend.
/// </summary>
public sealed class KnvbRegelset2026_2027 : IKnvbRegelset
{
    public string Seizoen => "2026/2027";

    public string Bronversie => $"{KnvbBronnen2026.HandboekNaam} ({KnvbBronnen2026.HandboekVindplaats}); {KnvbBronnen2026.AssistNaam}";

    /// <summary>Alle regels met hun bronnen.</summary>
    public IReadOnlyList<KnvbRegel> Regels => KnvbBronnen2026.Regels;

    public WieBeslist WieBeslist(KnvbWedstrijdContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.Situatie == Situatie.Inhalen && context.Categorie == TeamCategorie.A
            && context.Soort == WedstrijdSoort.Competitie
            ? Knvb.WieBeslist.Knvb
            : Knvb.WieBeslist.ClubsOnderling;
    }

    public KnvbUitkomst Beoordeel(
        KnvbWedstrijdContext context, DateOnly kandidaat, SpoorKalender? kalender,
        IReadOnlyList<ProgrammaPeriode> perioden, DateOnly vandaag)
    {
        ArgumentNullException.ThrowIfNull(context);
        var wie = WieBeslist(context);
        var b = new KnvbBeoordeling(context, wie, false);
        if (kandidaat <= vandaag)
            return b.PastNiet(AkkoordNodig.Geen, null, "De datum ligt niet na vandaag.");
        if (wie == Knvb.WieBeslist.Knvb)
            return b.Onbekend(AkkoordNodig.Knvb, null, "De KNVB plant deze wedstrijd opnieuw in.");
        // Een afgelaste wedstrijd wordt ingehaald, dus nooit op of vóór de datum waarop hij niet doorging.
        if (context.Situatie == Situatie.Inhalen && kandidaat <= context.OorspronkelijkeDatum)
            return b.PastNiet(AkkoordNodig.Geen, null, "Een afgelaste wedstrijd wordt ingehaald na de oorspronkelijke datum.");
        if (context.Soort == WedstrijdSoort.Oefenwedstrijd)
            return b.Past(AkkoordNodig.Tegenstander, null, "Voor een oefenwedstrijd gelden geen KNVB-regels; overleg met de tegenstander.");

        var kalenderBezwaar = KalenderBezwaar(context, kalender);
        if (kalenderBezwaar is not null) return b.Onbekend(AkkoordNodig.Geen, null, kalenderBezwaar);

        var dag = ZoekDag(kalender!, kandidaat);
        if (dag is null && kandidaat.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            return b.Onbekend(AkkoordNodig.Geen, null, "Deze datum staat niet in de speeldagenkalender van het spoor.");
        // Een feestdag zonder rij is geen gewone weekdag: de KNVB-kalender markeert die dagen als vrij of voorwaardelijk.
        if (dag is null && NederlandseFeestdagen.IsDoordeweekseFeestdag(kandidaat))
            return b.Onbekend(AkkoordNodig.Tegenstander | AkkoordNodig.Knvb, null,
                "Feestdag zonder vermelding in de speeldagenkalender; alleen in overleg met de KNVB.");
        if (dag?.Dagtype is KalenderDagtype.Vrij or KalenderDagtype.Nacompetitie)
            return b.Onbekend(AkkoordNodig.Tegenstander | AkkoordNodig.Knvb, null, "KNVB-vrij weekend; alleen in overleg.");
        b = b.MetInhaaldag(dag?.Dagtype is KalenderDagtype.Inhaal or KalenderDagtype.InhaalOfBeker);

        if (context.Soort == WedstrijdSoort.Beker) return BekerRegel(b, context, kandidaat);
        return context.Categorie == TeamCategorie.A
            ? KnvbRegelsCategorieA.Beoordeel(b, context, kandidaat, kalender!, vandaag)
            : KnvbRegelsCategorieB.Beoordeel(b, context, kandidaat, perioden, vandaag);
    }

    public SnipperdagUitkomst Snipperdag(KnvbWedstrijdContext context, bool gebruikt)
        => KnvbSnipperdagRegel.Beoordeel(context, gebruikt);

    public string? AanvangstijdAanwijzing(KnvbWedstrijdContext context, DateOnly vandaag)
        => KnvbSnipperdagRegel.AanvangstijdAanwijzing(context, vandaag);

    private static string? KalenderBezwaar(KnvbWedstrijdContext context, SpoorKalender? kalender)
    {
        if (context.Spoor is null) return "Het spoor van deze wedstrijd is niet vast te stellen.";
        if (kalender is null || kalender.Status == KalenderStatus.Ontbreekt)
            return "Voor dit spoor is geen speeldagenkalender bekend.";
        if (kalender.Status == KalenderStatus.AlleenStartdatum)
            return "Startdatum bekend, verplaatsingsregels nog onbekend.";
        if (!kalender.IsGecontroleerd) return "De speeldagenkalender van dit spoor is nog niet gecontroleerd.";
        return null;
    }

    private static SpoorDag? ZoekDag(SpoorKalender kalender, DateOnly kandidaat)
    {
        var sleutel = KnvbHulp.WeekendSleutel(kandidaat);
        return kalender.Dagen.FirstOrDefault(d => d.Datum == sleutel);
    }

    private static KnvbUitkomst BekerRegel(KnvbBeoordeling b, KnvbWedstrijdContext context, DateOnly kandidaat)
    {
        var akkoord = AkkoordNodig.Tegenstander | AkkoordNodig.Knvb;
        if (context.Situatie == Situatie.Inhalen)
            return b.Onbekend(AkkoordNodig.Knvb, null, "Voor een afgelaste bekerwedstrijd is geen vaste regel bekend; de KNVB beslist.");
        return kandidaat < context.OorspronkelijkeDatum
            ? b.Past(akkoord, context.OorspronkelijkeDatum.AddDays(-1), "Een bekerwedstrijd moet vóór de oorspronkelijke datum; de KNVB moet akkoord gaan.")
            : b.PastNiet(akkoord, context.OorspronkelijkeDatum.AddDays(-1), "Een bekerwedstrijd kan alleen naar een datum vóór de bekerronde.");
    }
}
