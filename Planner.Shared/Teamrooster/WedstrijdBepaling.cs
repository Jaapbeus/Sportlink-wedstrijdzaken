namespace Planner.Shared.Teamrooster;

/// <summary>Stelt vast welke wedstrijd een e-mail bedoelt (#2032): thuis én uit, ook afgelast zonder nieuwe datum.</summary>
public static class WedstrijdBepaling
{
    public static WedstrijdBepalingResultaat Bepaal(
        IReadOnlyList<RoosterWedstrijd> wedstrijden, WedstrijdAanwijzing aanwijzing, DateOnly vandaag)
    {
        var kandidaten = wedstrijden
            .Where(w => w.Status == WedstrijdStatus.Afgelast
                || (w.Status == WedstrijdStatus.Gepland && w.Datum >= vandaag))
            .ToList();

        if (aanwijzing.Datum is { } datum)
            kandidaten = kandidaten.Where(w => w.Datum == datum).ToList();

        if (!string.IsNullOrWhiteSpace(aanwijzing.Tegenstander) && kandidaten.Count > 1)
        {
            var smal = kandidaten
                .Where(w => w.Tegenstander.Contains(aanwijzing.Tegenstander.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (smal.Count > 0)
                kandidaten = smal;
        }

        return kandidaten.Count switch
        {
            0 => new WedstrijdBepalingResultaat(BepalingUitkomst.Geen, null, kandidaten),
            1 => new WedstrijdBepalingResultaat(BepalingUitkomst.Een, kandidaten[0], kandidaten),
            _ => new WedstrijdBepalingResultaat(BepalingUitkomst.Meerdere, null, kandidaten),
        };
    }
}
