using BlazorAdmin.Services;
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
    private bool _alleenAfwijkingen;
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
        (!_alleenAfwijkingen || r.Opgeslagen.KalenderRegio is { } regio && regio != _clubRegio)
        && r.Opgeslagen.Teamnaam.Contains(_zoek.Trim(), StringComparison.OrdinalIgnoreCase));

    protected override Task OnInitializedAsync() => LaadAsync();

    protected override Task OnClubChangedAsync() => LaadAsync();

    private async Task LaadAsync(string? seizoen = null)
    {
        var clubCode = ClubSelector.SelectedClubCode;
        var generatie = _loadGuard.Start(clubCode);
        _laden = true;
        _fout = null;
        var result = await Api.GetKalenderInstellingenAsync(seizoen);
        if (!IsActueleClubLoad(_loadGuard, generatie, clubCode)) return;

        if (result.Success && result.Data is { } overzicht)
        {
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
        if (!rij.IsGewijzigd || rij.Bezig) return;
        var clubCode = ClubSelector.SelectedClubCode;
        rij.Bezig = true;
        rij.Fout = null;
        rij.Melding = null;
        var teamId = rij.Opgeslagen.TeamId;
        var seizoen = _seizoen;
        var categorieOpgeslagen = false;
        var snipperOpgeslagen = false;

        if (rij.CategorieGewijzigd)
        {
            var r = await Api.ZetTeamCategorieAsync(teamId, rij.CategorieVoorOpslaan);
            if (IsClubGewisseld(clubCode)) return;
            if (!r.Success)
            {
                FoutBijRij(rij, r.StatusCode, r.ErrorMessage);
                return;
            }
            categorieOpgeslagen = true;
        }
        if (rij.SnipperdagGewijzigd)
        {
            var r = await Api.ZetTeamSnipperdagAsync(teamId, rij.SnipperdagGebruikt, seizoen);
            if (IsClubGewisseld(clubCode)) return;
            if (!r.Success)
            {
                // Een al opgeslagen categorie blijft staan; alleen de rest wordt teruggezet.
                rij.MarkeerOpgeslagen(categorieOpgeslagen, false);
                FoutBijRij(rij, r.StatusCode, r.ErrorMessage);
                return;
            }
            snipperOpgeslagen = true;
        }

        rij.MarkeerOpgeslagen(categorieOpgeslagen, snipperOpgeslagen);
        if (rij.RegioGewijzigd && seizoen is not null)
        {
            var r = await Api.ZetTeamKalenderRegioAsync(teamId, seizoen, rij.RegioVoorOpslaan);
            if (IsClubGewisseld(clubCode)) return;
            if (!r.Success)
            {
                FoutBijRij(rij, r.StatusCode, r.ErrorMessage);
                return;
            }
            rij.Opgeslagen.KalenderRegio = rij.RegioVoorOpslaan;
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
