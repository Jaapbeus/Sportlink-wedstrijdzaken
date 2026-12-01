namespace Planner.Shared.Knvb;

/// <summary>Verdeelt de kalender van een spoor in programmaperioden (fasen, of het hele seizoen).</summary>
public static class SpoorPerioden
{
    public static IReadOnlyList<ProgrammaPeriode> Bepaal(SpoorKalender kalender, DateOnly seizoenVan, DateOnly seizoenTotEnMet)
    {
        ArgumentNullException.ThrowIfNull(kalender);
        if (kalender.Dagen.Count == 0) return [];

        var fasen = kalender.Dagen.Where(d => d.Fase.HasValue)
            .GroupBy(d => d.Fase!.Value).OrderBy(g => g.Key)
            .Select(g => (Fase: g.Key, Van: g.Min(d => d.Datum))).ToList();

        if (fasen.Count == 0)
        {
            var van = Max(kalender.Dagen.Min(d => d.Datum), seizoenVan);
            var totEnMet = Min(kalender.Dagen.Max(d => d.Datum), seizoenTotEnMet);
            return [Periode(kalender, null, van, totEnMet)];
        }

        var perioden = new List<ProgrammaPeriode>();
        for (var i = 0; i < fasen.Count; i++)
        {
            var totEnMet = i + 1 < fasen.Count ? fasen[i + 1].Van.AddDays(-1) : seizoenTotEnMet;
            perioden.Add(Periode(kalender, fasen[i].Fase, fasen[i].Van, totEnMet));
        }
        return perioden;
    }

    private static ProgrammaPeriode Periode(SpoorKalender kalender, int? fase, DateOnly van, DateOnly totEnMet)
    {
        var binnen = kalender.Dagen.Where(d => d.Datum >= van && d.Datum <= totEnMet).ToList();
        var laatsteCompetitie = binnen.Where(d => d.Dagtype == KalenderDagtype.Competitie
                && (fase is null || d.Fase == fase))
            .Select(d => (DateOnly?)d.Datum).Max();
        DateOnly? eersteInhaal = laatsteCompetitie is null ? null
            : binnen.Where(d => d.Dagtype is KalenderDagtype.Inhaal or KalenderDagtype.InhaalOfBeker
                    && d.Datum > laatsteCompetitie)
                .Select(d => (DateOnly?)d.Datum).Min();
        return new ProgrammaPeriode(fase, van, totEnMet, eersteInhaal);
    }

    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;

    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
