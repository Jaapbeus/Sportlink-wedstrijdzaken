using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Shared;

public partial class TeamfaseVolgenBulk : IDisposable
{
    [Parameter] public TeamKenmerkenOverzicht? Overzicht { get; set; }
    [Parameter] public EventCallback OnOpgeslagen { get; set; }
    [Parameter] public EventCallback<bool> BezigGewijzigd { get; set; }
    [Parameter] public bool Geblokkeerd { get; set; }
    [Inject] private TeamsApiClient Api { get; set; } = default!;

    private sealed record Dekking(string Naam, int Bekend, int HandmatigGelijk, int HandmatigAfwijkend, int Onbekend);
    private Dekking[] _dekking = [];
    private TeamKenmerkenOverzicht? _geladen;
    private List<(string Team, TeamFaseOvernameRij Rij)> _voorstellen = [];
    private readonly HashSet<int> _categorie = [];
    private readonly HashSet<int> _regio = [];
    private bool _bezig;
    private bool _verwijderd;
    private bool GeblokkeerdeInvoer => Geblokkeerd || _bezig;
    private string? _melding;

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(_geladen, Overzicht)) return;
        _geladen = Overzicht;
        WisSelectie();
        _melding = null;
        _voorstellen = [];
        var teams = Overzicht?.Teams ?? [];
        _dekking = [
            TelDekking("Categorie A/B", teams.Select(t => (t.ActieveIndeling?.Categorie, t.EffectieveCategorie, t.CategorieBron))),
            TelDekking("Kalenderregio", teams.Select(t => (t.ActieveIndeling?.KalenderRegio, t.EffectieveRegio, t.RegioBron)))
        ];
        foreach (var team in teams)
            if (TeamFaseOvername.Voorstel(team) is { } rij) _voorstellen.Add((team.Teamnaam, rij));
    }

    private static Dekking TelDekking(string naam, IEnumerable<(string? Bron, string? Effectief, string? Herkomst)> waarden)
    {
        int bekend = 0, gelijk = 0, afwijkend = 0, onbekend = 0;
        foreach (var (bron, effectief, herkomst) in waarden)
        {
            if (bron is null) { onbekend++; continue; }
            bekend++;
            if (herkomst != "handmatig") continue;
            if (bron == effectief) gelijk++;
            else afwijkend++;
        }
        return new(naam, bekend, gelijk, afwijkend, onbekend);
    }

    private void WisSelectie() { _categorie.Clear(); _regio.Clear(); }

    private void SelecteerAlle()
    {
        foreach (var (_, rij) in _voorstellen)
        {
            if (rij.Categorie is not null) _categorie.Add(rij.TeamId);
            if (rij.KalenderRegio is not null) _regio.Add(rij.TeamId);
        }
    }

    private static void Kies(HashSet<int> selectie, int teamId, ChangeEventArgs e)
    {
        if (e.Value is true) selectie.Add(teamId);
        else selectie.Remove(teamId);
    }

    private async Task OpslaanAsync()
    {
        if (GeblokkeerdeInvoer || Overzicht?.Seizoen is not { } seizoen) return;
        var overzicht = Overzicht;
        var rijen = _voorstellen.Select(x => x.Rij with
        {
            Categorie = _categorie.Contains(x.Rij.TeamId) ? x.Rij.Categorie : null,
            KalenderRegio = _regio.Contains(x.Rij.TeamId) ? x.Rij.KalenderRegio : null
        }).Where(x => x.Categorie is not null || x.KalenderRegio is not null).ToList();
        if (rijen.Count == 0) return;
        _bezig = true;
        try
        {
            await BezigGewijzigd.InvokeAsync(true);
            var resultaat = await Api.VolgBevestigdeIndelingenAsync(new(seizoen, rijen));
            if (_verwijderd || !ReferenceEquals(overzicht, Overzicht)) return;
            if (resultaat.Success || resultaat.StatusCode == 409) await OnOpgeslagen.InvokeAsync();
            _melding = resultaat.Success ? $"Sportlink volgen opgeslagen voor {resultaat.Data?.GewijzigdeTeams} teams."
                : resultaat.ErrorMessage ?? "Overname mislukt. Controleer de indelingen opnieuw.";
        }
        finally
        {
            _bezig = false;
            if (!_verwijderd) await BezigGewijzigd.InvokeAsync(false);
        }
    }
    public void Dispose() => _verwijderd = true;
}
