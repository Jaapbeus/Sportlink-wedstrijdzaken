using BlazorAdmin.Models;
using Planner.Shared.Teamrooster;

namespace BlazorAdmin.Services;

public sealed partial class TeamsApiClient
{
    public Task<ApiResult<TeamFaseOvernameResultaat>> VolgBevestigdeIndelingenAsync(TeamFaseOvernameAanvraag aanvraag)
        => _t.PutAsync<TeamFaseOvernameResultaat>("api/beheer/teams/faseovername", aanvraag);
}
