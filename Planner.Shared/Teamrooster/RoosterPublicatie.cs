using Planner.Shared.Knvb;

namespace Planner.Shared.Teamrooster;

/// <summary>
/// Is het programma van het team rond een datum gepubliceerd (#2032)? Met een gecontroleerde kalender
/// beslist de programmaperiode van de datum; zonder bruikbare kalender alleen een datum tússen twee
/// wedstrijden van dezelfde competitie.
/// </summary>
internal static class RoosterPublicatie
{
    public static bool IsGepubliceerd(TeamRoosterInvoer invoer, DateOnly datum)
    {
        var competitie = invoer.Wedstrijden.Where(w => w.Soort == WedstrijdSoort.Competitie).ToList();
        if (competitie.Count == 0)
            return false;

        if (invoer.Kalender is { Status: KalenderStatus.Gecontroleerd } && invoer.Perioden.Count > 0)
            return MetKalender(invoer.Perioden, competitie, datum);
        return TussenTweeWedstrijden(competitie, datum);
    }

    private static bool MetKalender(IReadOnlyList<ProgrammaPeriode> perioden, List<RoosterWedstrijd> competitie, DateOnly datum)
    {
        var periode = perioden.FirstOrDefault(p => p.Van <= datum && datum <= p.TotEnMet);
        if (periode is null)
            return false;

        return competitie.Any(w =>
        {
            if (w.Datum < periode.Van || w.Datum > periode.TotEnMet)
                return false;
            var fase = FaseHerkenning.Herken(w.Competitie, w.Klasse, w.Poule).Fase;
            return periode.Fase is null || fase is null || periode.Fase == fase;
        });
    }

    private static bool TussenTweeWedstrijden(List<RoosterWedstrijd> competitie, DateOnly datum) =>
        competitie
            .Where(w => !string.IsNullOrWhiteSpace(w.Competitie))
            .GroupBy(w => w.Competitie!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Any(g => g.Any(w => w.Datum < datum) && g.Any(w => w.Datum > datum));
}
