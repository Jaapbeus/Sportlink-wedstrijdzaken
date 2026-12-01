using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Planner.Shared.Planning;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace BlazorAdmin.Pages;

/// <summary>Code-behind van <c>Planning.razor</c>: beheert de datum-invoer en laadt de directe
/// veldbezetting die in Sportlink gepland staat. Gantt-weergavehelpers zijn gedeeld met
/// <c>VeldOptimalisatie.razor.cs</c>; de Sportlink-uitklap- en deeplinkstate staat in
/// <see cref="SportlinkActieKolomState"/>.</summary>
public partial class Planning : ClubSelectorPageBase
{
    [Inject] private ClubInstellingenCache InstellingenCache { get; set; } = default!;
    [Inject] private PlanningApiClient PlanningApi { get; set; } = default!;
    [Inject] private SportlinkApiClient SportlinkApi { get; set; } = default!;
    [Inject] private IAuthService Auth { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;

    private DateTime _datumDt;

    /// <summary>#1468: het inline aanmaakformulier is open.</summary>
    private bool _toonAanmaken;
    private void ToggleAanmaken() => _toonAanmaken = !_toonAanmaken;

    // Directe veldbezetting (#566)
    private List<VeldbezettingItemDto> _veldbezetting = new();
    private SportlinkVeldplannerStatusDto? _sportlinkStatus;
    private bool _veldbezettingBezig;
    private bool _veldbezettingVernieuwen;
    private PlanningVoorlaadCache _voorladen = default!;
    private bool _planningDisposed;
    private string? _veldbezettingError;
    private readonly Dictionary<(string? Club, string Datum), VeldbezettingAntwoordDto> _geslaagdeDagen = new();
    private (string? Club, string Datum)? _getoondeDag;
    private DateTime? _laatstGeslaagdOpUtc;
    private bool _bevroren;

    private bool BlokkeerActies => _bevroren || _veldbezettingBezig || _veldbezettingVernieuwen;
    private const string Uitvalmelding = PlanningUitval.Melding;

    // Hover-correlatie tussen tijdlijnblok en tabelregel (#1315, generiek gemaakt bij #1398):
    // dezelfde WedstrijdCode licht in beide op, zodat een wedstrijd uit de lijst visueel terug te
    // vinden is in de tijdlijn erboven. Gedeelde implementatie, ook gebruikt door VeldOptimalisatie.
    private readonly GanttHoverState _hover = new();

    // Sportlink-kolom (#989/#991/#1361): alleen de vlag blijft hier; uitklap-/deeplinkstate staat in
    // SportlinkActieKolomState, het paneel zelf is SportlinkMatchPanel (#1122).
    private bool _pdfExportIngeschakeld;
    private readonly LookupGeneratieGuard _pdfExportLoadGuard = new();
    private bool _sportlinkExtensionEnabled;
    private readonly LookupGeneratieGuard _sportlinkExtensionLoadGuard = new();
    private readonly LookupGeneratieGuard _veldbezettingLoadGuard = new();
    private readonly SportlinkActieKolomState _sportlinkKolom = new();

    private string ExportBestandsNaam => $"veldbezetting-{DatumStr}";
    // Club zit in de sleutel: na een clubwissel moet de preview opnieuw worden opgehaald (#1461).
    private string ExportSleutel => $"{ClubSelector.SelectedClubCode}|{DatumStr}";
    private string DatumStr => _datumDt.ToString("yyyy-MM-dd");

    protected override void OnInitialized()
    {
        base.OnInitialized();
        _voorladen = new PlanningVoorlaadCache(PlanningApi.GetVeldbezettingAsync, haalVooraf: PlanningApi.GetVeldbezettingVoorafAsync);
        _datumDt = DagplanningWeergaveHelpers.VolgendeZaterdag().ToDateTime(TimeOnly.MinValue);
    }

    protected override async Task OnInitializedAsync()
    {
        await LoadVeldbezettingAsync();

        await LaadSportlinkExtensionStatusAsync();
        await LaadPdfExportStatusAsync();
    }

    // Opnieuw bij een clubwissel (#1872).
    private Task LaadSportlinkExtensionStatusAsync() =>
        LaadSportlinkExtensionVlagAsync(_sportlinkExtensionLoadGuard, InstellingenCache, aan => _sportlinkExtensionEnabled = aan);

    private Task OnDatumChanged() => LaadPlanningAsync();

    // Een eigen mutatie wist ook lopende en vooraf geladen antwoorden.
    private Task LoadVeldbezettingAsync()
    {
        if (_planningDisposed) return Task.CompletedTask;
        _voorladen.Wis();
        return LaadPlanningAsync();
    }

    private Task VerversNaVeldwijzigingAsync()
    {
        if (_planningDisposed) return Task.CompletedTask;
        _voorladen.Wis();
        return LaadPlanningAsync();
    }

    private Task VerversNaPlanningFoutAsync(string dagSleutel)
        => ExportSleutel == dagSleutel ? VerversNaVeldwijzigingAsync() : Task.CompletedTask;

    private async Task LaadPlanningAsync()
    {
        var dag = (Club: ClubSelector.SelectedClubCode, Datum: DatumStr);
        _voorladen.KiesClub(dag.Club);
        _voorladen.StopVoorladen();
        var generatie = _veldbezettingLoadGuard.Start(dag.Club);
        var andereDag = _getoondeDag != dag;
        if (andereDag)
        {
            _getoondeDag = dag;
            _toonAanmaken = _bevroren = false;
            _sportlinkStatus = null;
        }
        var kopie = _voorladen.Lees(dag.Datum) ?? _geslaagdeDagen.GetValueOrDefault(dag);
        BewaarGeslaagdeDag(dag, kopie);
        if (andereDag || kopie != null)
            ToonWedstrijden(kopie);
        _veldbezettingError = null;
        _veldbezettingBezig = kopie == null && !_bevroren && _sportlinkStatus == null && _veldbezetting.Count == 0;
        _veldbezettingVernieuwen = !_veldbezettingBezig;
        StateHasChanged();
        try
        {
            var result = await _voorladen.LaadZichtbaarAsync(dag.Datum);
            if (_planningDisposed || !IsActueleClubLoad(_veldbezettingLoadGuard, generatie, dag.Club)) return;

            if (result.StatusCode is 401 or 403)
                VerwijderClubkopie(dag.Club);

            _sportlinkStatus = result.Data?.Sportlink;
            _bevroren = !result.Success || (_sportlinkStatus is { } status
                && PlanningUitval.BevriestPlanning(status.Geraadpleegd, status.Reden));
            if (_bevroren) _toonAanmaken = false;

            BewaarGeslaagdeDag(dag, result.Data);
            ToonWedstrijden(_bevroren ? _geslaagdeDagen.GetValueOrDefault(dag) : result.Data);
            _veldbezettingError = result.Success ? null : result.ErrorMessage ?? "Ophalen veldbezetting mislukt.";
            _veldbezettingBezig = _veldbezettingVernieuwen = false;
            StateHasChanged();
            if (_sportlinkStatus?.Geraadpleegd == true)
                _ = _voorladen.LaadVolgendeZaterdagenAsync(DateOnly.FromDateTime(_datumDt));
        }
        catch (OperationCanceledException) { /* Clubwisseling, mutatie of navigatie. */ }
    }

    private void BewaarGeslaagdeDag((string? Club, string Datum) dag, VeldbezettingAntwoordDto? antwoord)
    {
        if (antwoord?.Sportlink is { Geraadpleegd: true })
            _geslaagdeDagen[dag] = antwoord;
    }

    private void VerwijderClubkopie(string? club)
    {
        foreach (var sleutel in _geslaagdeDagen.Keys.Where(k => k.Club == club).ToArray())
            _geslaagdeDagen.Remove(sleutel);
        _voorladen.Wis();
    }

    private void ToonWedstrijden(VeldbezettingAntwoordDto? antwoord)
    {
        _veldbezetting = antwoord?.Wedstrijden ?? new();
        _laatstGeslaagdOpUtc = antwoord?.Sportlink?.GeraadpleegdOpUtc;
    }

    protected override void Dispose(bool disposing)
    {
        _planningDisposed = true;
        if (disposing) _voorladen?.Dispose();
        base.Dispose(disposing);
    }

    protected override async Task OnClubChangedAsync()
    {
        await LoadVeldbezettingAsync();
        await LaadSportlinkExtensionStatusAsync();
        await LaadPdfExportStatusAsync();
    }

    /// <summary>
    /// #1459: de PDF-knop verschijnt alleen als de gekozen club PDF-export heeft ingeschakeld
    /// (standaard uit). Via het voor elke ingelogde rol open endpoint — niet via de admin-only
    /// instellingen — en opnieuw bij een clubwissel.
    /// </summary>
    private Task LaadPdfExportStatusAsync() => LaadClubgebondenBooleanAsync(
        _pdfExportLoadGuard,
        PlanningApi.IsPdfExportIngeschakeldAsync,
        ingeschakeld => _pdfExportIngeschakeld = ingeschakeld);

    // Gantt-blokken voor de directe veldbezetting-weergave (#566) — geen optimalisatie, alleen wat er
    // al gepland staat. Hergebruikt dezelfde GanttItem/helpers als Veld optimalisatie.
    /// <summary>Eigen regels die Sportlink niet kent (#1582): een zichtbare afwijking tussen onze gegevens en de veldplanner.</summary>
    /// <summary>#1774: de rode "Sportlink niet geraadpleegd"-melding (nooit voor de demo-club).</summary>
    private bool ToonSportlinkWaarschuwing => DagplanningWeergaveHelpers.ToonSportlinkWaarschuwing(_sportlinkStatus);

    /// <summary>#1774: tijdstip van de raadpleging in lokale tijd, voor de bronregel.</summary>
    private string? SportlinkBronTekst => _laatstGeslaagdOpUtc is { } utc
        ? $"Bron: Sportlink-veldplanner, geraadpleegd om {DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime():HH:mm}"
        : null;

    private int AantalNietInSportlink => _veldbezetting.Count(w => w.NietInSportlink);

    private List<DagplanningWeergaveHelpers.GanttItem> BouwVeldbezettingGanttItems()
    {
        var items = new List<DagplanningWeergaveHelpers.GanttItem>();
        foreach (var w in _veldbezetting.Where(w => w.DuurMinuten > 0))
        {
            if (string.IsNullOrWhiteSpace(w.Veld) || string.IsNullOrWhiteSpace(w.AanvangsTijd)) continue;
            if (!TimeOnly.TryParse(w.AanvangsTijd, out var t)) continue;
            var (veldBase, sub) = DagplanningWeergaveHelpers.GanttSplitVeld(w.Veld);
            items.Add(new DagplanningWeergaveHelpers.GanttItem(veldBase, sub, t, t.AddMinutes(w.DuurMinuten),
                w.Veldafmeting, DagplanningWeergaveHelpers.GanttMatchLabel(w.Wedstrijd, w.TeamNaam),
                w.NietInSportlink ? "wijziging" : "ongewijzigd", w.DuurMinuten, null, null, WedstrijdCode: w.WedstrijdCode));
        }
        return items;
    }
}
