namespace Planner.Shared.Teamrooster;

/// <summary>Kiest het seizoen waar het teamrooster bij hoort (#2032). Puur: de datum komt als parameter.</summary>
public static class Seizoenskeuze
{
    /// <summary>
    /// Het seizoen dat <paramref name="peildatum"/> omvat; valt de datum tussen twee seizoenen, dan het
    /// eerstvolgende seizoen dat daarna begint; anders null.
    /// </summary>
    public static SeizoenPeriode? Kies(IReadOnlyList<SeizoenPeriode> seizoenen, DateOnly peildatum)
    {
        var huidig = seizoenen
            .Where(s => s.Van <= peildatum && peildatum <= s.TotEnMet)
            .OrderBy(s => s.Van)
            .FirstOrDefault();
        if (huidig is not null)
            return huidig;

        return seizoenen
            .Where(s => s.Van > peildatum)
            .OrderBy(s => s.Van)
            .FirstOrDefault();
    }
}
