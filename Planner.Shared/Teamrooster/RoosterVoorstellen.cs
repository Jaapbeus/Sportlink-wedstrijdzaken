namespace Planner.Shared.Teamrooster;

/// <summary>Kiest de dagen die pagina en e-mail voorstellen (#2032), in dezelfde volgorde.</summary>
public static class RoosterVoorstellen
{
    /// <summary>
    /// Leeg bij rechtstreeks verzenden voor een team met standaardcategorie (B (standaard)); anders de
    /// voorstelbare niet-doordeweekse dagen op <see cref="RoosterDag.Rang"/>, hoogstens <paramref name="maximum"/>.
    /// </summary>
    public static IReadOnlyList<RoosterDag> Kies(TeamRoosterResultaat resultaat, int maximum, bool rechtstreeksVerzenden)
    {
        if (rechtstreeksVerzenden && resultaat.CategorieIsStandaard)
            return [];

        return resultaat.Dagen
            .Where(d => d.Voorstelbaar && !d.Doordeweeks)
            .OrderBy(d => d.Rang ?? int.MaxValue)
            .Take(Math.Max(0, maximum))
            .ToList();
    }
}
