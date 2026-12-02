using System.Text.Json;
using static Planner.Shared.Integrations.SportlinkClub.SportlinkClubHttp;

namespace Planner.Shared.Integrations.SportlinkClub;

public partial class SportlinkClubClient
{
    private const string CompetitieEntiteit = "competition/match/MatchCompetitionData";
    private const string CompetitieEndpoint = "https://club.sportlink.com/navajo/entity/common/clubweb/" + CompetitieEntiteit;

    Task<SportlinkClubResponse<IReadOnlyList<SportlinkMatchProgramEntry>>> ISportlinkDistrictBron.LeesDagAsync(
        DateOnly datum, SportlinkVerzoekbudget budget, CancellationToken ct) =>
        _lezer.GetMatchProgramOverviewAsync(SportlinkEndpointCore.RolWedstrijdzaken, datum, ct, budget);

    Task<SportlinkClubResponse<string>> ISportlinkDistrictBron.LeesDistrictAsync(
        string publicMatchId, SportlinkVerzoekbudget budget, CancellationToken ct) =>
        _transport.ExecuteWithTokenRetryAsync(SportlinkEndpointCore.RolWedstrijdzaken, RetryBeleid.Lezen,
            (token, poging) => LeesWedstrijddistrictAsync(publicMatchId, token, poging), ct, budget);

    private async Task<SportlinkClubResponse<string>> LeesWedstrijddistrictAsync(
        string id, string token, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{CompetitieEndpoint}?PublicMatchId={Uri.EscapeDataString(id)}");
            ZetSportlinkHeaders(request, CompetitieEntiteit, token);
            using var response = await VerstuurMetTimeoutAsync(poging => _transport.Http.SendAsync(request, poging), ct);
            if (!response.IsSuccessStatusCode)
                return new(SportlinkClubCallStatus.SportlinkFout, null, null, (int)response.StatusCode)
                    { OpnieuwVanafUtc = LeesRetryAfterUtc(response) };

            using var data = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var district = LeesDistrictnaam(data.RootElement);
            return new(SportlinkClubCallStatus.Ok, district, null, (int)response.StatusCode);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(SportlinkClubCallStatus.NetwerkFout, null, null, null);
        }
        catch (HttpRequestException)
        {
            return new(SportlinkClubCallStatus.NetwerkFout, null, null, null);
        }
        catch (JsonException)
        {
            return new(SportlinkClubCallStatus.SportlinkFout, null, null, null);
        }
    }

    private static string? LeesDistrictnaam(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("CompetitionData", out var competitie) ||
            competitie.ValueKind != JsonValueKind.Object || !competitie.TryGetProperty("OrganizingDistrictName", out var veld) ||
            veld.ValueKind != JsonValueKind.String) return null;
        return veld.GetString()?.Trim() is { Length: > 0 and <= 100 } naam ? naam : null;
    }
}
