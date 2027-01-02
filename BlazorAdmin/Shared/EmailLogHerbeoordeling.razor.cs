using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;

namespace BlazorAdmin.Shared;

public partial class EmailLogHerbeoordeling
{
    [Inject] private EmailApiClient Api { get; set; } = default!;

    [Parameter, EditorRequired] public EmailLogDetailDto Detail { get; set; } = default!;

    private bool _bezig;
    private string? _fout;
    private TestEmailResponse? _resultaat;

    private bool TeamKwamVanAfzender => Detail.Trace?.Trace?.Stappen
        .Any(s => s.Code == "begeleiding-afzender" && s.Uitkomst == "Eigen team afgeleid") == true;

    private IEnumerable<(string Titel, string Tekst)> Antwoorden =>
    [
        ("Antwoord toen", EmailWeergave.ZonderHtml(Detail.AntwoordEmail)),
        ("Antwoord nu (proefrun)", EmailWeergave.ZonderHtml(_resultaat?.VoorbeeldAntwoord?.Body))
    ];

    private async Task BeoordeelAsync()
    {
        _bezig = true;
        _fout = null;

        var r = await Api.HerbeoordeelEmailAsync(Detail.Id);
        _bezig = false;
        if (r is { Success: true, Data: not null }) _resultaat = r.Data;
        else _fout = r.ErrorMessage ?? "De proefrun gaf geen resultaat.";
    }
}
