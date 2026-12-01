using Planner.Shared.Teamrooster;

namespace Planner.Shared.Knvb;

/// <summary>Snipperdagmelding en aanwijzing over alleen de aanvangstijd wijzigen (seizoen 2026/2027).</summary>
internal static class KnvbSnipperdagRegel
{
    public static SnipperdagUitkomst Beoordeel(KnvbWedstrijdContext c, bool gebruikt)
    {
        ArgumentNullException.ThrowIfNull(c);
        var jaren = KnvbHulp.SeizoenJaren(c.Seizoen);
        var info = LeeftijdInfo.Parse(c.LeeftijdsCategorie, c.Klasse, c.Competitie);
        var reden = Uitsluiting(c, info);
        if (reden is not null || jaren is null)
            return Niet(gebruikt, reden ?? "Het seizoen is niet te lezen, dus een snipperdag is niet te beoordelen.");

        var grens = new DateOnly(jaren.Value.Tweede, 3, c.Speeldag == DayOfWeek.Sunday ? 7 : 6);
        if (c.OorspronkelijkeDatum > grens)
            return new SnipperdagUitkomst(false, gebruikt, grens, null,
                $"Een snipperdag kan alleen voor wedstrijden tot en met {KnvbHulp.Tekst(grens)}.");
        if (gebruikt)
            return new SnipperdagUitkomst(false, true, grens, null, "De snipperdag van dit team is dit seizoen al gebruikt.");

        var deadline = KnvbHulp.LaatsteDinsdagVoor(c.OorspronkelijkeDatum);
        return new SnipperdagUitkomst(true, false, grens, deadline.ToDateTime(new TimeOnly(23, 59)),
            $"Een snipperdag kan voor deze wedstrijd tot en met dinsdag {KnvbHulp.Tekst(deadline)} 23.59 uur worden aangevraagd; "
            + $"hij kan voor wedstrijden tot en met {KnvbHulp.Tekst(grens)}.");
    }

    private static SnipperdagUitkomst Niet(bool gebruikt, string melding)
        => new(false, gebruikt, null, null, melding);

    private static string? Uitsluiting(KnvbWedstrijdContext c, LeeftijdInfo info)
    {
        if (c.Categorie != TeamCategorie.B) return "Een snipperdag geldt alleen voor categorie B.";
        if (c.Soort != WedstrijdSoort.Competitie) return "Een snipperdag geldt alleen voor competitiewedstrijden.";
        if (c.Situatie != Situatie.Verplaatsen) return "Een snipperdag geldt alleen voor het verplaatsen van een geplande wedstrijd.";
        if (info.Groep == LeeftijdGroep.Onbekend) return "De leeftijdscategorie is niet herkend, dus een snipperdag is niet te beoordelen.";
        if (info.IsPupil) return "Voor pupillen is geen snipperdag mogelijk.";
        if (info.Groep == LeeftijdGroep.Meiden && info.Leeftijd is >= 13 and <= 20)
            return "Voor MO13 t/m MO20 is geen snipperdag mogelijk.";
        if (info.Groep == LeeftijdGroep.Jongens && info.Leeftijd is >= 13 and <= 19 && c.Fase == 1)
            return "Voor junioren O13 t/m O19 is in fase 1 geen snipperdag mogelijk.";
        return null;
    }

    public static string? AanvangstijdAanwijzing(KnvbWedstrijdContext c, DateOnly vandaag)
    {
        ArgumentNullException.ThrowIfNull(c);
        if (c.Soort == WedstrijdSoort.Oefenwedstrijd) return null;
        if (c.OorspronkelijkeDatum.DayNumber - vandaag.DayNumber < 8) return null;
        if (c.Categorie == TeamCategorie.A)
        {
            var niveau = KnvbNiveaus.Bepaal(c.Klasse, c.Competitie, c.LeeftijdsCategorie);
            if (niveau is KnvbNiveau.Onbekend or KnvbNiveau.MannenStandaard or KnvbNiveau.VrouwenTopTot1E or KnvbNiveau.JeugdDivisie)
                return null;
        }
        var laatste = c.OorspronkelijkeDatum.AddDays(-8);
        return $"Alleen de aanvangstijd kan eenzijdig worden gewijzigd tot acht dagen voor de wedstrijd (uiterlijk {KnvbHulp.Tekst(laatste)}).";
    }
}
