using System.Globalization;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Pages;

public partial class KnvbKalenderTabel
{
    [Parameter, EditorRequired] public IReadOnlyList<KalenderGridKolom> Kolommen { get; set; } = [];
    [Parameter, EditorRequired] public string Seizoen { get; set; } = "";

    private static readonly CultureInfo Nederlands = CultureInfo.GetCultureInfo("nl-NL");
    private sealed record Rij(DateOnly Datum, KalenderGridDag?[] Cellen, HashSet<string?> VerschillendeSporen);
    private List<Rij> _rijen = [];

    protected override void OnParametersSet()
    {
        var perDatum = Kolommen.Select(k => k.Dagen.ToDictionary(d => d.Datum)).ToList();
        var vergelijkbareSporen = Kolommen.Select((k, index) => (k.Spoor, Index: index))
            .Where(k => k.Spoor is not null)
            .GroupBy(k => k.Spoor)
            .Where(g => g.Count() > 1)
            .ToList();

        _rijen = [];
        foreach (var datum in perDatum.SelectMany(d => d.Keys).Distinct().Order())
        {
            var cellen = perDatum.Select(d => d.GetValueOrDefault(datum)).ToArray();
            var verschillen = vergelijkbareSporen
                .Where(g => g.Select(k => cellen[k.Index]).OfType<KalenderGridDag>()
                    .Select(d => (d.Dagtype, d.Fase)).Distinct().Skip(1).Any())
                .Select(g => g.Key).ToHashSet();
            _rijen.Add(new(datum, cellen, verschillen));
        }
    }

    private static string DatumTekst(DateOnly datum) => datum.ToString("ddd d MMM yyyy", Nederlands);

    private static string StatusTekst(KalenderGridKolom kolom) => kolom.Status switch
    {
        "alleen-startdatum" when kolom.Startdatum is { } start => $"Alleen startdatum ({DatumTekst(start)})",
        "ontbreekt" => "Kalender ontbreekt",
        _ => TeamroosterWeergave.KalenderStatusTekst(kolom.Status)
    };

    private static string DagtypeTekst(string type) => type switch
    {
        "InhaalOfBeker" => "Inhaal / beker",
        "NC" => "Nacompetitie",
        _ => type
    };
}
