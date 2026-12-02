using BlazorAdmin.Services;
using Planner.Shared.Teamrooster;
using Microsoft.AspNetCore.Components;

namespace BlazorAdmin.Pages;

/// <summary>Code-behind van <c>Teamkenmerken.razor</c> (#2032): categorie A/B en snipperdag per team, opslaan per rij.</summary>
public partial class Teamkenmerken : ClubSelectorPageBase
{
    [Inject] private TeamsApiClient Api { get; set; } = default!;

    private List<TeamkenmerkRij> _rijen = new();
    private bool _laden = true;
    private string? _fout;
    private string? _seizoen;
    private List<string> _seizoenen = [];
    private string? _clubRegio;
    private TeamKenmerkenOverzicht? _overzicht;
    private bool _bulkBezig;
    private bool _alleenAfwijkingen;
    private bool _alleenControleren;
    private string _zoek = "";
    private readonly LookupGeneratieGuard _loadGuard = new();

    private string Zoek
    {
        get => _zoek;
        set => _zoek = value ?? "";
    }

    private bool HeeftWijzigingen => _rijen.Any(r => r.IsGewijzigd);
    private bool BezigMetOpslaan => _rijen.Any(r => r.Bezig);

    private void VerwerpWijzigingen()
    {
        foreach (var rij in _rijen.Where(r => r.IsGewijzigd))
            rij.Herstel();
    }

    private IEnumerable<TeamkenmerkRij> ZichtbareRijen => _rijen.Where(r =>
        (!_alleenAfwijkingen || r.Opgeslagen.EffectieveRegio is { } regio && regio != _clubRegio)
        && (!_alleenControleren || r.Opgeslagen.TeControleren)
        && r.Opgeslagen.Teamnaam.Contains(_zoek.Trim(), StringComparison.OrdinalIgnoreCase));

    protected override Task OnInitializedAsync() => LaadAsync();

    protected override Task OnClubChangedAsync() => LaadAsync();

    private async Task LaadAsync(string? seizoen = null)
    {
        var clubCode = ClubSelector.SelectedClubCode;
        var generatie = _loadGuard.Start(clubCode);
        _bulkBezig = false;
        _laden = true;
        _fout = null;
        var result = await Api.GetKalenderInstellingenAsync(seizoen);
        if (!IsActueleClubLoad(_loadGuard, generatie, clubCode)) return;

        if (result.Success && result.Data is { } overzicht)
        {
            _overzicht = overzicht;
            _seizoen = overzicht.Seizoen;
            _seizoenen = overzicht.Seizoenen;
            _clubRegio = overzicht.ClubRegio;
            _rijen = overzicht.Teams.OrderBy(t => t.Teamnaam, StringComparer.OrdinalIgnoreCase)
                .Select(t => new TeamkenmerkRij(t)).ToList();
        }
        else
            _fout = result.StatusCode == 403
                ? "Alleen een beheerder of wedstrijdzaken kan de teamkenmerken bekijken."
                : result.ErrorMessage ?? "Ophalen van de teamkenmerken mislukt.";
        _laden = false;
    }

    /// <summary>
    /// Slaat per rij alleen op wat gewijzigd is. Bij een geweigerde of mislukte opslag keert de rij terug naar
    /// de opgeslagen waarden, zodat het scherm nooit iets toont dat de server niet heeft vastgelegd.
    /// </summary>
    private async Task OpslaanAsync(TeamkenmerkRij rij)
    {
        if (!rij.IsGewijzigd || rij.Bezig || _bulkBezig) return;
        var clubCode = ClubSelector.SelectedClubCode;
        rij.Bezig = true;
        rij.Fout = null;
        rij.Melding = null;
        var teamId = rij.Opgeslagen.TeamId;
        var seizoen = _seizoen;
        if (seizoen is null)
        {
            FoutBijRij(rij, 400, "Kies eerst een seizoen.");
            return;
        }

        bool Verouderd() => IsClubGewisseld(clubCode) || _seizoen != seizoen || !_rijen.Contains(rij);
        var faseGewijzigd = rij.CategorieGewijzigd || rij.RegioGewijzigd;
        if (faseGewijzigd)
        {
            var keuze = rij.MaakFaseKeuze(seizoen);
            var result = await Api.ZetTeamFaseKeuzeAsync(teamId, keuze);
            if (Verouderd()) return;
            if (!result.Success)
            {
                FoutBijRij(rij, result.StatusCode, result.ErrorMessage);
                return;
            }
            rij.NeemOpgeslagenKeuzeOver(keuze);
        }
        string? snipperFout = null;
        if (rij.SnipperdagGewijzigd)
        {
            var result = await Api.ZetTeamSnipperdagAsync(teamId, rij.SnipperdagGebruikt, seizoen);
            if (Verouderd()) return;
            if (result.Success) rij.MarkeerOpgeslagen(false, true);
            else snipperFout = TeamkenmerkRij.FoutTekst(result.StatusCode, result.ErrorMessage);
        }
        if (faseGewijzigd)
        {
            var ververs = await Api.GetKalenderInstellingenAsync(seizoen);
            if (Verouderd()) return;
            var actueel = ververs.Data?.Teams.SingleOrDefault(t => t.TeamId == teamId);
            if (actueel is null)
            {
                _fout = "De fasekeuze is opgeslagen. Ververs de pagina om de actuele indeling op te halen."
                    + (snipperFout is null ? "" : " " + snipperFout);
                return;
            }
            var index = _rijen.IndexOf(rij);
            rij = new TeamkenmerkRij(actueel);
            _rijen[index] = rij;
            if (_overzicht?.Teams.FindIndex(t => t.TeamId == teamId) is >= 0 and var teamIndex)
                _overzicht.Teams[teamIndex] = actueel;
        }
        if (snipperFout is not null)
        {
            FoutBijRij(rij, 0, snipperFout);
            return;
        }
        rij.Bezig = false;
        rij.Melding = "Opgeslagen";
    }

    private static void FoutBijRij(TeamkenmerkRij rij, int statusCode, string? serverFout)
    {
        rij.Fout = TeamkenmerkRij.FoutTekst(statusCode, serverFout);
        rij.Herstel();
        rij.Bezig = false;
    }
}
