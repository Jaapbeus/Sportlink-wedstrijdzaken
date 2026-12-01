namespace Planner.Shared.Knvb;

/// <summary>Verplaatsen en inhalen van competitiewedstrijden in categorie B (handboek §2.8 en KNVB Assist).</summary>
internal static class KnvbRegelsCategorieB
{
    public static KnvbUitkomst Beoordeel(
        KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat,
        IReadOnlyList<ProgrammaPeriode> perioden, DateOnly vandaag)
    {
        var verplaatsen = c.Situatie == Situatie.Verplaatsen;
        var akkoord = verplaatsen
            ? AkkoordNodig.Tegenstander | ((c.OorspronkelijkeDatum.DayNumber - vandaag.DayNumber) < 8 ? AkkoordNodig.Knvb : AkkoordNodig.Geen)
            : AkkoordNodig.Tegenstander | AkkoordNodig.MeldenBijKnvb;
        if (verplaatsen && vandaag >= c.OorspronkelijkeDatum)
            return b.PastNiet(akkoord, null, "De afspraak moet zijn gemaakt vóór de oorspronkelijke datum.");

        var spoor = c.Spoor ?? "";
        if (spoor.StartsWith("pupillen", StringComparison.Ordinal)) return Pupillen(b, c, kandidaat, perioden, akkoord);
        if (spoor.StartsWith("junioren", StringComparison.Ordinal) || spoor.StartsWith("meiden", StringComparison.Ordinal))
            return JuniorenMeiden(b, c, kandidaat, perioden, akkoord);
        if (spoor.StartsWith("senioren", StringComparison.Ordinal) || spoor.StartsWith("o23", StringComparison.Ordinal))
            return Senioren(b, c, kandidaat, akkoord);
        return b.Onbekend(akkoord, null, "Voor dit spoor zijn geen regels voor categorie B bekend.");
    }

    private static ProgrammaPeriode? ZoekPeriode(IReadOnlyList<ProgrammaPeriode> perioden, int? fase)
        => perioden.FirstOrDefault(p => p.Fase == fase);

    private static KnvbUitkomst Pupillen(
        KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, IReadOnlyList<ProgrammaPeriode> perioden, AkkoordNodig akkoord)
    {
        var periode = ZoekPeriode(perioden, c.Fase);
        if (periode is null) return b.Onbekend(akkoord, null, "De fase van deze wedstrijd is niet in de kalender te vinden.");
        return kandidaat <= periode.TotEnMet
            ? b.Past(akkoord, periode.TotEnMet, "De wedstrijd wordt gespeeld vóór de start van de volgende fase.")
            : b.PastNiet(akkoord, periode.TotEnMet, "Na de start van de volgende fase kan de wedstrijd niet meer worden gespeeld.");
    }

    private static KnvbUitkomst JuniorenMeiden(
        KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, IReadOnlyList<ProgrammaPeriode> perioden, AkkoordNodig akkoord)
    {
        var periode = ZoekPeriode(perioden, c.Fase);
        if (periode?.EersteInhaalNaFase is not { } inhaal)
            return b.Onbekend(akkoord, null, "Het eerste inhaalweekend na deze fase is niet bekend.");
        var zondagErna = kandidaat == inhaal.AddDays(1) && kandidaat.DayOfWeek == DayOfWeek.Sunday;
        return kandidaat <= inhaal || zondagErna
            ? b.Past(akkoord, inhaal, $"Uiterlijk het eerste inhaalweekend na de fase ({KnvbHulp.Tekst(inhaal)}).")
            : b.PastNiet(akkoord, inhaal, $"Na het eerste inhaalweekend na de fase ({KnvbHulp.Tekst(inhaal)}).");
    }

    private static KnvbUitkomst Senioren(KnvbBeoordeling b, KnvbWedstrijdContext c, DateOnly kandidaat, AkkoordNodig akkoord)
    {
        var jaren = KnvbHulp.SeizoenJaren(c.Seizoen);
        if (jaren is null) return b.Onbekend(akkoord, null, "Het seizoen van deze wedstrijd is niet te lezen.");
        var (eerste, tweede) = jaren.Value;
        var oorspronkelijk = c.OorspronkelijkeDatum;
        var vrouwenDerde = LeeftijdInfo.Parse(c.LeeftijdsCategorie, c.Klasse, c.Competitie).Groep == LeeftijdGroep.Vrouwen
            && KnvbNiveaus.KlasseNummer($"{c.Klasse} {c.Competitie}".ToLowerInvariant()) == 3;

        if (vrouwenDerde && oorspronkelijk >= new DateOnly(tweede, 1, 1) && kandidaat > oorspronkelijk)
        {
            var uitkomst = Vrouwen3eKlasseLater(b, oorspronkelijk, kandidaat, akkoord, tweede);
            if (uitkomst is not null) return uitkomst;
        }
        if (vrouwenDerde && oorspronkelijk >= new DateOnly(tweede, 1, 1) && oorspronkelijk <= new DateOnly(tweede, 5, 1))
        {
            var grens = new DateOnly(tweede, 5, 9);
            return kandidaat <= grens
                ? b.Past(akkoord, grens, $"Vrouwen 3e klasse: uiterlijk {KnvbHulp.Tekst(grens)}.")
                : b.PastNiet(akkoord, grens, $"Vrouwen 3e klasse: uiterlijk {KnvbHulp.Tekst(grens)}.");
        }
        if (oorspronkelijk >= new DateOnly(eerste, 9, 21) && oorspronkelijk <= new DateOnly(eerste, 12, 31))
            return Najaarsdatum(b, kandidaat, akkoord, new DateOnly(tweede, 1, 31));
        if (oorspronkelijk >= new DateOnly(tweede, 1, 1) && oorspronkelijk <= new DateOnly(tweede, 6, 1))
        {
            var grens = new DateOnly(tweede, 6, 21);
            return kandidaat < grens
                ? b.Past(akkoord, grens.AddDays(-1), $"Gespeeld vóór {KnvbHulp.Tekst(grens)}.")
                : b.PastNiet(akkoord, grens.AddDays(-1), $"Gespeeld vóór {KnvbHulp.Tekst(grens)} is nodig.");
        }
        return b.Onbekend(akkoord, null, "De oorspronkelijke datum valt buiten de periodes waarvoor een regel bekend is.");
    }

    /// <summary>Vrouwen 3e klasse, kandidaat later dan de oorspronkelijke datum: punt 7 en 8 van het handboek rond 1 mei.</summary>
    private static KnvbUitkomst? Vrouwen3eKlasseLater(
        KnvbBeoordeling b, DateOnly oorspronkelijk, DateOnly kandidaat, AkkoordNodig akkoord, int tweede)
    {
        var eersteMei = new DateOnly(tweede, 5, 1);
        if (oorspronkelijk > eersteMei)
            return b.PastNiet(akkoord, null, "Vrouwen 3e klasse: een wedstrijd van 1 mei of later kan niet naar een latere datum.");
        if (oorspronkelijk == eersteMei)
            return b.Onbekend(akkoord, null,
                $"De bronnen spreken elkaar tegen: punt 7 van het {KnvbBronnen2026.HandboekNaam} laat een wedstrijd van 1 mei verplaatsen tot en met 9 mei, "
                + $"punt 8 van hetzelfde handboek laat een wedstrijd van 1 mei of later niet naar later gaan; {KnvbBronnen2026.AssistNaam} volgt punt 8.");
        return null;
    }

    private static KnvbUitkomst Najaarsdatum(KnvbBeoordeling b, DateOnly kandidaat, AkkoordNodig akkoord, DateOnly grens)
    {
        if (kandidaat < grens) return b.Past(akkoord, grens.AddDays(-1), $"Vóór {KnvbHulp.Tekst(grens)}.");
        if (kandidaat == grens)
            return b.Onbekend(akkoord, grens.AddDays(-1),
                $"De bronnen spreken elkaar tegen: het {KnvbBronnen2026.HandboekNaam} zegt \"vóór {KnvbHulp.Tekst(grens)}\", "
                + $"{KnvbBronnen2026.AssistNaam} zegt \"uiterlijk {KnvbHulp.Tekst(grens)}\".");
        return b.PastNiet(akkoord, grens.AddDays(-1), $"Na {KnvbHulp.Tekst(grens)}.");
    }
}
