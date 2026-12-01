namespace Planner.Shared.Integrations.SportlinkClub;

public sealed record SportlinkDistrictResultaat(
    string? District, string? PublicMatchId, string Status, DateTimeOffset? OpnieuwVanafUtc)
{
    internal DateTimeOffset? BegrensdOpUtc { get; init; }
}

/// <summary>Eén sequentiële verrijkingsronde. De aanroeper selecteert eigen reguliere
/// wedstrijden op club, seizoen, geverifieerde teamkant en poule. Hij bewaart de uitkomst per
/// deelname en deelt een eventuele bronbegrenzing tussen runs.</summary>
public sealed class SportlinkDistrictRun(ISportlinkClubClient? client)
{
    public static readonly TimeSpan Geldigheid = TimeSpan.FromDays(30);
    private readonly ISportlinkDistrictBron? _bron = client as ISportlinkDistrictBron;
    private readonly SportlinkVerzoekbudget _budget = new();
    private readonly Dictionary<DateOnly, IReadOnlyList<SportlinkMatchProgramEntry>> _perDag = [];
    private SportlinkDistrictResultaat? _stop;

    public int Aanvragen => _budget.Aanvragen;

    public async Task<SportlinkDistrictResultaat> ControleerAsync(
        long wedstrijdnummer, DateOnly datum, string? geverifieerdPublicMatchId,
        CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (_bron is null) return new(null, null, "uitgeschakeld", null);
        if (_stop is not null) return _stop;
        if (_budget.Op) return new(null, null, "budget", null);
        if (wedstrijdnummer <= 0 || datum == default) return Onbekend();

        var id = geverifieerdPublicMatchId;
        if (string.IsNullOrWhiteSpace(id))
        {
            if (!_perDag.TryGetValue(datum, out var programma))
            {
                var response = await _bron.LeesDagAsync(datum, _budget, ct);
                ct.ThrowIfCancellationRequested();
                if (!response.IsSuccess) return Fout(response);
                _perDag.Add(datum, programma = response.Data!);
            }
            id = SportlinkPublicMatchIdKoppeling.VindEenduidigeMatch(programma, wedstrijdnummer)?.PublicMatchId;
        }
        if (string.IsNullOrWhiteSpace(id)) return Onbekend();
        if (_budget.Op) return new(null, id, "budget", null);

        var district = await _bron.LeesDistrictAsync(id, _budget, ct);
        ct.ThrowIfCancellationRequested();
        if (district.Status != SportlinkClubCallStatus.Ok) return Fout(district);
        if (string.IsNullOrWhiteSpace(district.Data)) return Onbekend(id);
        return new(district.Data, id, "bevestigd", null);
    }

    private static SportlinkDistrictResultaat Onbekend(string? id = null) =>
        new(null, id, "onbekend", DateTimeOffset.UtcNow.AddDays(1));

    private SportlinkDistrictResultaat Fout<T>(SportlinkClubResponse<T> response) where T : class
    {
        if (response.Status == SportlinkClubCallStatus.AanvraagbudgetOp)
            return new(null, null, "budget", null);

        var ontvangen = DateTimeOffset.UtcNow;
        var morgen = ontvangen.AddDays(1);
        if (response.HttpStatusCode == 429)
            return _stop = new(null, null, "begrensd", response.OpnieuwVanafUtc ?? morgen) { BegrensdOpUtc = ontvangen };

        // Een ontbrekende/afgeschermde wedstrijd raakt alleen het betreffende bewijs.
        if (response.HttpStatusCode is 403 or 404) return Onbekend();
        return _stop = new(null, null, "bronfout", morgen);
    }
}

/// <summary>Elke poging naar een Club-entiteit kost één verzoek, ook een 401- of transiënte retry.
/// Het tokenbeheer is dat van de bestaande Club-client.</summary>
internal sealed class SportlinkVerzoekbudget
{
    internal int Aanvragen { get; private set; }
    internal bool Op => Aanvragen >= 10;
    internal bool Reserveer()
    {
        if (Op) return false;
        Aanvragen++;
        return true;
    }
}

internal interface ISportlinkDistrictBron
{
    Task<SportlinkClubResponse<IReadOnlyList<SportlinkMatchProgramEntry>>> LeesDagAsync(
        DateOnly datum, SportlinkVerzoekbudget budget, CancellationToken ct);

    Task<SportlinkClubResponse<string>> LeesDistrictAsync(
        string publicMatchId, SportlinkVerzoekbudget budget, CancellationToken ct);
}
