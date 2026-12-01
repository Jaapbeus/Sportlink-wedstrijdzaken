using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Pages;

public partial class KnvbKalender : ClubSelectorPageBase
{
    [Inject] private TeamsApiClient Api { get; set; } = default!;
    [Inject] private NavigationManager Navigatie { get; set; } = default!;
    [SupplyParameterFromQuery(Name = "seizoen")] private string? GevraagdSeizoen { get; set; }

    private readonly LookupGeneratieGuard _loadGuard = new();
    private KalenderGridDto? _data;
    private List<string> _seizoenen = [];
    private List<string> _sporen = [];
    private int? _teamId;
    private string? _spoor = KalenderGridSelectie.SeniorenB12;
    private string? _seizoen;
    private string? _urlSeizoen;
    private string? _fout;
    private bool _gestart;
    private bool _laden = true;

    public static string PadVoorSeizoen(string? seizoen) => string.IsNullOrEmpty(seizoen)
        ? "knvb-kalender" : "knvb-kalender?seizoen=" + Uri.EscapeDataString(seizoen);

    protected override Task OnParametersSetAsync()
    {
        if (_gestart && _urlSeizoen == GevraagdSeizoen) return Task.CompletedTask;
        _gestart = true;
        _urlSeizoen = GevraagdSeizoen;
        return LaadAsync(GevraagdSeizoen);
    }

    protected override Task OnClubChangedAsync()
    {
        _teamId = null;
        _seizoenen = [];
        _spoor = KalenderGridSelectie.SeniorenB12;
        if (GevraagdSeizoen is null) return LaadAsync(null);
        _loadGuard.Start(ClubSelector.SelectedClubCode);
        _data = null;
        _laden = true;
        Navigatie.NavigateTo(PadVoorSeizoen(null), replace: true);
        return Task.CompletedTask;
    }

    private async Task LaadAsync(string? seizoen)
    {
        _seizoen = seizoen;
        _data = null;
        _fout = null;
        _laden = true;
        StateHasChanged();
        await LaadClubgebondenAsync(_loadGuard, () => Api.GetKalenderGridAsync(seizoen), resultaat =>
        {
            _laden = false;
            if (!resultaat.Success || resultaat.Data is not { } grid)
            {
                _fout = resultaat.StatusCode == 403
                    ? "Alleen een beheerder of wedstrijdzaken kan de KNVB-kalenders bekijken."
                    : resultaat.ErrorMessage ?? "Ophalen van de KNVB-kalenders mislukt.";
                return;
            }

            _data = grid;
            _seizoenen = grid.Seizoenen;
            _seizoen = grid.Seizoen;
            _sporen = KalenderGridSelectie.VergelijkbareSporen(grid);
            if (_spoor is not null && !_sporen.Contains(_spoor))
                _spoor = _sporen.FirstOrDefault();
            if (!grid.Teams.Any(t => t.TeamId == _teamId)) _teamId = null;
        });
    }
}
