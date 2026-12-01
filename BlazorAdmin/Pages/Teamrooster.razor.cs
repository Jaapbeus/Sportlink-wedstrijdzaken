using BlazorAdmin.Models;
using BlazorAdmin.Services;
using Microsoft.AspNetCore.Components;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Pages;

/// <summary>
/// Code-behind van <c>Teamrooster.razor</c> (#2032): team- en wedstrijdkeuze, het raster van speeldagen,
/// de markering van open wijzigingsverzoeken en het vakje "snipperdag gebruikt". Presentatieregels staan in
/// <see cref="TeamroosterRaster"/>, <see cref="TeamroosterWeergave"/> en <see cref="WijzigingsverzoekMarkering"/>.
/// </summary>
public partial class Teamrooster : ClubSelectorPageBase
{
    [Inject] private PlanningApiClient PlanningApi { get; set; } = default!;
    [Inject] private TeamsApiClient TeamsApi { get; set; } = default!;
    [Inject] private LerenApiClient LerenApi { get; set; } = default!;
    [Inject] private SportlinkApiClient SportlinkApi { get; set; } = default!;
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    [Parameter, SupplyParameterFromQuery(Name = "teamId")] public int? TeamIdQuery { get; set; }
    [Parameter, SupplyParameterFromQuery(Name = "wedstrijdcode")] public long? WedstrijdcodeQuery { get; set; }

    private List<TeamKeuzeDto> _teams = new();
    private bool _teamsLaden = true;
    private string? _teamsFout;
    private string _teamZoek = "";

    private int? _teamId;
    private long? _wedstrijdcode;
    private TeamRoosterResponse? _antwoord;
    private List<TeamRoosterDagDto> _dagen = new();
    private IReadOnlyList<TeamroosterRaster.WedstrijdKeuze> _keuzes = [];

    /// <summary>Datums die nog geen veldoordeel hebben (server-lijst min wat de client al heeft); stuurt "Meer velden controleren".</summary>
    private List<string> _veldRest = [];
    private TeamRoosterWedstrijdDto? _gekozen;
    private bool _laden;
    private string? _fout;
    private bool _meerLaden;
    private string? _meerFout;

    private bool _alleenVoorstelbaar = true;
    private bool _alleenVrij;

    // null = de raadpleging van de wijzigingsverzoeken is niet gelukt: "niet gecontroleerd", nooit "geen verzoek".
    private List<SportlinkChangeRequestDto>? _verzoeken;
    private VerzoekControle _gekozenControle = VerzoekControle.NietGecontroleerd;
    private IReadOnlySet<DateOnly> _gevraagdeDatums = new HashSet<DateOnly>();
    private bool _verzoekenGeladen;

    private bool _snipperdagBezig;
    private string? _snipperdagFout;
    private int _snipperdagSleutel;

    private readonly LookupGeneratieGuard _roosterGuard = new();
    private readonly LookupGeneratieGuard _teamsGuard = new();
    private readonly LookupGeneratieGuard _verzoekenGuard = new();

    private string TeamZoek
    {
        get => _teamZoek;
        set => _teamZoek = value ?? "";
    }

    private IReadOnlyList<TeamKeuzeDto> TeamOpties => TeamroosterRaster.FilterTeams(_teams, _teamZoek);
    private bool WedstrijdGekozen => _wedstrijdcode.HasValue;
    private int AantalKolommen => WedstrijdGekozen ? 7 : 3;

    private IReadOnlyList<TeamroosterRaster.Rij> Rijen =>
        TeamroosterRaster.Rijen(TeamroosterRaster.Filter(_dagen, _alleenVoorstelbaar, _alleenVrij, WedstrijdGekozen));

    protected override async Task OnInitializedAsync()
    {
        ClubSelector.OnSportlinkExtensionChange += OnExtensieVlagGewijzigd;
        await LaadTeamsAsync();
    }

    protected override async Task OnParametersSetAsync()
    {
        // Deeplink of terug/vooruit in de browser: alleen laden als de URL iets anders zegt dan de pagina toont.
        if (_teamsLaden || _teamsFout != null) return;
        if (TeamIdQuery == _teamId && WedstrijdcodeQuery == _wedstrijdcode) return;
        _teamId = TeamIdQuery;
        _wedstrijdcode = _teamId.HasValue ? WedstrijdcodeQuery : null;
        if (!_teamId.HasValue)
        {
            WisRooster();
            return;
        }
        await LaadRoosterAsync();
    }

    protected override async Task OnClubChangedAsync()
    {
        _verzoekenGeladen = false;
        _verzoeken = null;
        _teamId = null;
        _wedstrijdcode = null;
        WisRooster();
        Navigation.NavigateTo(Navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
        {
            ["teamId"] = null,
            ["wedstrijdcode"] = null,
        }), replace: true);
        await LaadTeamsAsync();
    }

    private void OnExtensieVlagGewijzigd() => _ = InvokeAsync(async () =>
    {
        // De menuvlag kan na het openen van de pagina binnenkomen; een eerdere "niet gecontroleerd" klopt dan niet meer.
        if (_antwoord == null || !ClubSelector.SportlinkExtensionEnabled) return;
        _verzoekenGeladen = false;
        await LaadVerzoekenAsync();
        StateHasChanged();
    });

    protected override void Dispose(bool disposing)
    {
        if (disposing) ClubSelector.OnSportlinkExtensionChange -= OnExtensieVlagGewijzigd;
        base.Dispose(disposing);
    }

    private async Task LaadTeamsAsync()
    {
        var clubCode = ClubSelector.SelectedClubCode;
        var generatie = _teamsGuard.Start(clubCode);
        _teamsLaden = true;
        _teamsFout = null;
        var result = await LerenApi.GetTeamKeuzelijstVoorTeamroosterAsync();
        if (!IsActueleClubLoad(_teamsGuard, generatie, clubCode)) return;
        if (result.Success) _teams = result.Data ?? new();
        else _teamsFout = result.ErrorMessage ?? "Ophalen teams mislukt.";
        _teamsLaden = false;
    }

    private void WisRooster()
    {
        _roosterGuard.Start(null);
        _antwoord = null;
        _dagen = new();
        _keuzes = [];
        _gekozen = null;
        _fout = null;
        _meerFout = null;
        _snipperdagFout = null;
        _gekozenControle = VerzoekControle.NietGecontroleerd;
        _gevraagdeDatums = new HashSet<DateOnly>();
    }

    private async Task OnTeamGekozenAsync(ChangeEventArgs e)
    {
        _teamId = int.TryParse(e.Value?.ToString(), out var id) ? id : null;
        _wedstrijdcode = null;
        _keuzes = [];
        ZetUrl();
        if (!_teamId.HasValue)
        {
            WisRooster();
            return;
        }
        await LaadRoosterAsync();
    }

    private async Task OnWedstrijdGekozenAsync(ChangeEventArgs e)
        => await KiesWedstrijdAsync(long.TryParse(e.Value?.ToString(), out var code) ? code : null);

    private async Task KiesWedstrijdAsync(long? code)
    {
        _wedstrijdcode = code;
        _alleenVoorstelbaar = true;
        ZetUrl();
        await LaadRoosterAsync();
    }

    /// <summary>Houdt de URL gelijk aan de keuze (deeplink); vervangt de huidige historie-invoer.</summary>
    private void ZetUrl() => Navigation.NavigateTo(Navigation.GetUriWithQueryParameters(new Dictionary<string, object?>
    {
        ["teamId"] = _teamId,
        ["wedstrijdcode"] = _wedstrijdcode,
    }), replace: true);

    private async Task LaadRoosterAsync()
    {
        if (!_teamId.HasValue) return;
        var teamId = _teamId.Value;
        var code = _wedstrijdcode;
        var clubCode = ClubSelector.SelectedClubCode;
        var generatie = _roosterGuard.Start($"{clubCode}|{teamId}|{code}");
        _laden = true;
        _fout = null;
        _meerFout = null;
        _snipperdagFout = null;
        StateHasChanged();

        var result = await PlanningApi.GetTeamRoosterAsync(teamId, code);
        if (!IsActueleClubLoad(_roosterGuard, generatie, clubCode)) return;

        if (result.Success && result.Data != null)
        {
            _antwoord = result.Data;
            _dagen = _antwoord.Speeldagen;
            _veldRest = TeamroosterRaster.RestVeldDatums(_antwoord.VeldNogTeControleren, _dagen);
            // De wedstrijdlijst blijft gelijk bij een keuze; alleen bij een nieuw team of een deeplink wordt hij gevuld.
            if (_keuzes.Count == 0) _keuzes = TeamroosterRaster.WedstrijdKeuzes(_antwoord);
        }
        else
        {
            _antwoord = null;
            _dagen = new();
            _fout = result.ErrorMessage ?? "Ophalen van het teamrooster mislukt.";
        }
        _laden = false;

        if (_antwoord != null && !_verzoekenGeladen) await LaadVerzoekenAsync();
        BepaalMarkering();
    }

    /// <summary>
    /// Raadpleegt de bestaande route voor wijzigingsverzoeken (geen nieuwe Sportlink-aanroep). Een mislukte,
    /// verboden of uitgeschakelde raadpleging laat <c>_verzoeken</c> op <c>null</c> staan: "niet gecontroleerd".
    /// </summary>
    private async Task LaadVerzoekenAsync()
    {
        var clubCode = ClubSelector.SelectedClubCode;
        var generatie = _verzoekenGuard.Start(clubCode);
        _verzoeken = null;
        _verzoekenGeladen = true;
        if (!ClubSelector.SportlinkExtensionEnabled)
        {
            BepaalMarkering();
            return;
        }

        var result = await SportlinkApi.GetSportlinkChangeRequestsAsync();
        if (!IsActueleClubLoad(_verzoekenGuard, generatie, clubCode)) return;
        _verzoeken = result.Success ? result.Data ?? new() : null;
        BepaalMarkering();
    }

    private void BepaalMarkering()
    {
        _gekozen = _antwoord?.GekozenWedstrijd;
        _gekozenControle = WijzigingsverzoekMarkering.Bepaal(_verzoeken, _wedstrijdcode);
        _gevraagdeDatums = WijzigingsverzoekMarkering.GevraagdeDatums(_verzoeken, _wedstrijdcode);
    }

    private async Task MeerVeldenAsync()
    {
        if (_antwoord == null || !_teamId.HasValue || _meerLaden) return;
        var vanaf = TeamroosterRaster.VolgendeVeldVanaf(_veldRest);
        if (vanaf == null) return;

        var teamId = _teamId.Value;
        var code = _wedstrijdcode;
        var clubCode = ClubSelector.SelectedClubCode;
        var generatie = _roosterGuard.Start($"{clubCode}|{teamId}|{code}|meer");
        _meerLaden = true;
        _meerFout = null;
        var result = await PlanningApi.GetTeamRoosterAsync(teamId, code, veldVanaf: vanaf);
        if (!IsActueleClubLoad(_roosterGuard, generatie, clubCode)) return;

        if (result.Success && result.Data != null)
        {
            (_dagen, _veldRest) = TeamroosterRaster.VerwerkVeldPortie(_dagen, result.Data);
        }
        else
        {
            _meerFout = result.ErrorMessage ?? "Meer velden controleren is mislukt.";
        }
        _meerLaden = false;
    }

    private async Task OnSnipperdagGewijzigdAsync(ChangeEventArgs e)
    {
        if (_antwoord?.Snipperdag == null || !_antwoord.TeamId.HasValue || _snipperdagBezig) return;
        var gebruikt = e.Value is true || string.Equals(e.Value?.ToString(), "true", StringComparison.OrdinalIgnoreCase);
        var teamId = _antwoord.TeamId.Value;
        var clubCode = ClubSelector.SelectedClubCode;
        _snipperdagBezig = true;
        _snipperdagFout = null;

        var result = await TeamsApi.ZetTeamSnipperdagAsync(teamId, gebruikt, _antwoord.Seizoen);
        _snipperdagBezig = false;
        if (IsClubGewisseld(clubCode) || _antwoord?.TeamId != teamId) return;

        if (result.Success)
        {
            // De vlag beïnvloedt de melding en de voorstellen: haal het rooster opnieuw op.
            await LaadRoosterAsync();
            return;
        }

        _snipperdagFout = result.StatusCode == 403
            ? "Alleen een beheerder of wedstrijdzaken mag de snipperdag wijzigen."
            : result.ErrorMessage ?? "Opslaan van de snipperdag mislukt.";
        // Een nieuwe sleutel bouwt het vakje opnieuw op, zodat het weer de opgeslagen waarde toont.
        _snipperdagSleutel++;
    }

    private bool IsGevraagdeDatum(TeamRoosterDagDto dag)
    {
        var datum = TeamroosterTijd.ParseDatum(dag.Datum);
        return datum.HasValue && _gevraagdeDatums.Contains(datum.Value);
    }

    private static string MarkeringKlasse(VerzoekControle controle) => controle switch
    {
        VerzoekControle.InAanvraag => "badge teamrooster-badge-aanvraag",
        VerzoekControle.GeenOpenVerzoek => "badge teamrooster-badge-geen",
        _ => "badge teamrooster-badge-onbekend",
    };

    private static string RijKlasse(TeamRoosterDagDto dag)
    {
        var klasse = dag.Doordeweeks ? "teamrooster-rij-doordeweeks" : "";
        if (dag.Voorstelbaar) klasse += " teamrooster-rij-voorstelbaar";
        return klasse.Trim();
    }

    private static string StatusKlasse(TeamRoosterDagDto dag) => dag.Status switch
    {
        "vrij" => "badge teamrooster-badge-vrij",
        "programma-onbekend" => "badge teamrooster-badge-onbekend",
        _ => "badge teamrooster-badge-bezet",
    };

    private static string KnvbKlasse(TeamRoosterKnvbDto knvb) => knvb.Oordeel switch
    {
        "past" => "badge teamrooster-badge-vrij",
        "past-niet" => "badge teamrooster-badge-bezet",
        _ => "badge teamrooster-badge-onbekend",
    };
}
