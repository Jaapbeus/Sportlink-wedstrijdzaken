using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Teamrooster;

namespace Planner.Shared.Sync;

public sealed record TeamFaseWedstrijd(TeamFaseBron Bron, DateOnly? BewijsDatum, string? GeverifieerdPublicMatchId, string? HuidigSeizoen = null);
public sealed record TeamFaseDistrict(string Seizoen, long PouleCode, string BronSleutel, string? District,
    string Status, DateTimeOffset GecontroleerdOpUtc, DateTimeOffset? OpnieuwVanafUtc,
    long? BewijsWedstrijdcode = null, long? BewijsWedstrijdnummer = null, DateOnly? BewijsDatum = null);
public sealed record TeamFaseVersie(int TeamId, string Seizoen, string DeelnameSleutel, int Versie,
    long? PouleCode, string? Competitie, string? Klasse, bool Definitief, string? Categorie, string CategorieBron,
    string Signatuur, DateOnly? EersteDuel, DateOnly? LaatsteDuel, long? Wedstrijdcode, long? Wedstrijdnummer);
public sealed record TeamFaseSchrijfrij(int TeamId, string Seizoen, string DeelnameSleutel, long TeamCode, long? PouleCode,
    string? Competitie, string? Klasse, string? Poule, int? Fase, string? Reeks, string? Categorie, string CategorieBron,
    string? OrganiserendDistrict, string? KalenderRegio, string RegioBron, bool Definitief, DateOnly? EersteDuel,
    DateOnly? LaatsteDuel, long? Wedstrijdcode, long? Wedstrijdnummer, string Signatuur, int VerwachteVersie);
public sealed record TeamFaseMomentopname(List<TeamFaseWedstrijd> Bronnen, List<TeamFaseVersie> Vorige, List<TeamFaseDistrict> Cache);
public sealed record TeamFaseMutaties(IReadOnlyList<TeamFaseSchrijfrij> Indelingen, IReadOnlyList<TeamFaseDistrict> Districtscontroles,
    int ZonderSeizoensanker = 0, int ClubGetAanvragen = 0, int PoulesUitCache = 0, int PoulesNaBudget = 0);

/// <summary>Verrijkt de gedeelde poule eenmaal per seizoen en broninhoud. Alleen inhoudelijke wijzigingen maken een nieuwe versie.</summary>
public static class TeamFaseSynchronisatie
{
    private static readonly JsonSerializerOptions Opties = new() { PropertyNamingPolicy = new KleineLetters(), PropertyNameCaseInsensitive = true };
    private sealed class KleineLetters : JsonNamingPolicy { public override string ConvertName(string name) => name.ToLowerInvariant(); }
    public static TeamFaseMomentopname LeesMomentopname(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var bronnen = root.GetProperty("bronnen").EnumerateArray().Select(r => new TeamFaseWedstrijd(
            r.Deserialize<TeamFaseBron>(Opties)!,
            r.TryGetProperty("bewijsdatum", out var datum) ? datum.Deserialize<DateOnly?>() : null,
            r.TryGetProperty("geverifieerdpublicmatchid", out var id) ? id.GetString() : null,
            r.TryGetProperty("huidigseizoen", out var seizoen) ? seizoen.GetString() : null)).ToList();
        return new(bronnen, root.GetProperty("vorige").Deserialize<List<TeamFaseVersie>>(Opties)!,
            root.GetProperty("cache").Deserialize<List<TeamFaseDistrict>>(Opties)!);
    }

    /// <summary>De normale run houdt geen databaseverbinding vast tijdens het raadplegen van de Club-bron.</summary>
    public static async Task<bool> SynchroniseerAsync(ISportlinkClubClient? client, ILogger log,
        Func<DateOnly, Task<TeamFaseMomentopname>> lees, Func<TeamFaseMutaties, DateTimeOffset, Task> bewaar)
    {
        var tijd = Stopwatch.StartNew();
        Districtscontroles? districten = null;
        try
        {
            var nu = DateTimeOffset.UtcNow;
            var (bronnen, vorige, cache) = await lees(DateOnly.FromDateTime(NederlandseBedrijfsKlok.NaarNederland(nu).DateTime));
            districten = new(cache, client, nu);
            var mutaties = await VerwerkAsync(bronnen, vorige, districten, default);
            if (mutaties.Indelingen.Count > 0 || mutaties.Districtscontroles.Count > 0)
                await bewaar(mutaties, nu);
            log.LogInformation("Teamfasen in {DuurMs} ms: {Indelingen} indelingen gewijzigd, {Controles} districtscontroles, " +
                "{ZonderSeizoen} zonder seizoensanker, {ClubGetAanvragen} Club-GETs, {PoulesUitCache} poules uit cache, {PoulesNaBudget} poules uitgesteld wegens budget.",
                tijd.ElapsedMilliseconds, mutaties.Indelingen.Count, mutaties.Districtscontroles.Count, mutaties.ZonderSeizoensanker,
                mutaties.ClubGetAanvragen, mutaties.PoulesUitCache, mutaties.PoulesNaBudget);
            return true;
        }
        catch (Exception ex)
        {
            log.LogWarning("Teamfasen niet verwerkt ({Fouttype}) na {DuurMs} ms: {ClubGetAanvragen} Club-GETs, " +
                "{PoulesUitCache} poules uit cache, {PoulesNaBudget} poules uitgesteld wegens budget.",
                ex.GetType().Name, tijd.ElapsedMilliseconds, districten?.ClubGetAanvragen ?? 0,
                districten?.PoulesUitCache ?? 0, districten?.PoulesNaBudget ?? 0);
            return false;
        }
    }

    public static string Json<T>(T waarde) => JsonSerializer.Serialize(waarde, Opties);
    private static string Vingerafdruk<T>(T waarde) => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(waarde)));

    public static Task<TeamFaseMutaties> VerwerkAsync(IReadOnlyList<TeamFaseWedstrijd> bronnen,
        IReadOnlyList<TeamFaseVersie> vorige, IReadOnlyList<TeamFaseDistrict> cache, ISportlinkClubClient? client,
        DateTimeOffset nu, CancellationToken ct = default)
        => VerwerkAsync(bronnen, vorige, new Districtscontroles(cache, client, nu), ct);

    private static async Task<TeamFaseMutaties> VerwerkAsync(IReadOnlyList<TeamFaseWedstrijd> bronnen,
        IReadOnlyList<TeamFaseVersie> vorige, Districtscontroles districten, CancellationToken ct)
    {
        var oud = vorige.ToDictionary(r => (r.TeamId, r.Seizoen, r.DeelnameSleutel));
        var rijen = new List<TeamFaseSchrijfrij>();
        var gedateerd = MetSeizoen(bronnen).ToList();
        var groepen = gedateerd.Distinct().GroupBy(r => (r.Bron.TeamId, r.Bron.Seizoen, TeamFaseBepaling.Bepaal(r.Bron, null).DeelnameSleutel))
            .OrderBy(g => districten.LaatstePoging(g.First().Bron))
            .ThenByDescending(g => g.Key.Seizoen, StringComparer.Ordinal)
            .ThenByDescending(g => FaseVolgorde(g.First().Bron));
        foreach (var groep in groepen)
        {
            var oorspronkelijk = oud.GetValueOrDefault(groep.Key);
            if (groep.Count() != 1)
            {
                var conflict = Conflict(groep.Select(r => r.Bron), oorspronkelijk);
                if (conflict.Signatuur != oorspronkelijk?.Signatuur) rijen.Add(conflict);
                continue;
            }
            var rij = groep.Single();
            var bron = rij.Bron;
            var district = await districten.LeesAsync(rij, ct);
            var duiding = TeamFaseBepaling.Bepaal(bron, district);
            if (oorspronkelijk?.Definitief == true && !duiding.Definitief) continue;
            if (BehoudCategorie(oorspronkelijk, duiding, bron))
                duiding = duiding with { Categorie = oorspronkelijk!.Categorie, CategorieBron = oorspronkelijk.CategorieBron };
            var signatuur = Vingerafdruk(new { bron.TeamCode, bron.PouleCode, bron.Competitie, bron.Klasse, bron.Poule, duiding, district });
            if (Onveranderd(oorspronkelijk, signatuur, bron)) continue;
            rijen.Add(new(bron.TeamId, bron.Seizoen, duiding.DeelnameSleutel, bron.TeamCode, bron.PouleCode, bron.Competitie,
                bron.Klasse, bron.Poule, duiding.Fase, duiding.Reeks, duiding.Categorie, duiding.CategorieBron, district,
                duiding.KalenderRegio, duiding.RegioBron, duiding.Definitief, bron.EersteDuel, bron.LaatsteDuel,
                bron.Wedstrijdcode, bron.Wedstrijdnummer, signatuur, oorspronkelijk?.Versie ?? 0));
        }
        return new(rijen, districten.NieuweControles, bronnen.Count - gedateerd.Count,
            districten.ClubGetAanvragen, districten.PoulesUitCache, districten.PoulesNaBudget);
    }

    private static IEnumerable<TeamFaseWedstrijd> MetSeizoen(IReadOnlyList<TeamFaseWedstrijd> bronnen)
    {
        // Alleen een gedateerde, direct voorgaande fase uit dezelfde huidige teamsnapshot kan de fase zonder duels dateren.
        var ankers = bronnen.Where(r => r.Bron.Seizoen == r.HuidigSeizoen && r.Bron.EersteDuel.HasValue)
            .Select(r => (r.Bron, Duiding: TeamFaseBepaling.Bepaal(r.Bron, null)))
            .Where(a => a.Duiding.Definitief && a.Duiding.Fase.HasValue)
            .GroupBy(a => (a.Bron.TeamId, a.Bron.Leeftijd, a.Bron.Seizoen, a.Duiding.Fase))
            .Where(g => g.Select(a => (a.Duiding.DeelnameSleutel, a.Bron.PouleCode)).Distinct().Count() == 1)
            .Select(g => g.Key).ToHashSet();
        foreach (var rij in bronnen)
        {
            if (rij.Bron.Seizoen.Length > 0) { yield return rij; continue; }
            var fase = TeamFaseBepaling.Bepaal(rij.Bron, null).Fase;
            if (rij.HuidigSeizoen is { } seizoen && fase > 1 && !string.IsNullOrWhiteSpace(rij.Bron.Leeftijd)
                && ankers.Contains((rij.Bron.TeamId, rij.Bron.Leeftijd, seizoen, fase - 1)))
                yield return rij with { Bron = rij.Bron with { Seizoen = seizoen } };
        }
    }

    private static int FaseVolgorde(TeamFaseBron bron)
    {
        var duiding = TeamFaseBepaling.Bepaal(bron, null);
        return duiding.Definitief ? duiding.Fase ?? (duiding.Reeks == "voorjaar" ? 2 : 1) : 0;
    }

    private static bool Onveranderd(TeamFaseVersie? oud, string signatuur, TeamFaseBron bron)
        => oud?.Signatuur == signatuur && oud.EersteDuel == (bron.EersteDuel ?? oud.EersteDuel) && oud.LaatsteDuel == (bron.LaatsteDuel ?? oud.LaatsteDuel)
        && oud.Wedstrijdcode == (bron.Wedstrijdcode ?? oud.Wedstrijdcode) && oud.Wedstrijdnummer == (bron.Wedstrijdnummer ?? oud.Wedstrijdnummer);

    private static TeamFaseSchrijfrij Conflict(IEnumerable<TeamFaseBron> bronnen, TeamFaseVersie? vorige)
    {
        var sortering = bronnen.OrderBy(b => b.PouleCode).ThenBy(b => b.Competitie, StringComparer.Ordinal)
            .ThenBy(b => b.Klasse, StringComparer.Ordinal).ThenBy(b => b.Poule, StringComparer.Ordinal).ToArray();
        var bron = sortering[0];
        var duiding = TeamFaseBepaling.Bepaal(bron, null);
        var signatuur = Vingerafdruk(sortering.Select(b => new { b.TeamCode, b.PouleCode, b.Competitie, b.Klasse, b.Poule }));
        return new(bron.TeamId, bron.Seizoen, duiding.DeelnameSleutel, bron.TeamCode, null, bron.Competitie,
            null, null, duiding.Fase, duiding.Reeks, null, "conflict", null, null, "onbekend", false,
            null, null, null, null, signatuur, vorige?.Versie ?? 0);
    }

    private sealed class Districtscontroles(IReadOnlyList<TeamFaseDistrict> cache, ISportlinkClubClient? client, DateTimeOffset nu)
    {
        private readonly SportlinkDistrictRun _run = new(client);
        private readonly Dictionary<(string, long, string), TeamFaseDistrict> _bewijs =
            cache.ToDictionary(r => (r.Seizoen, r.PouleCode, r.BronSleutel));
        private bool _afgeremd = cache.Any(c => c.Status == "begrensd" && c.OpnieuwVanafUtc > nu);
        private bool _budgetOp;
        private readonly HashSet<(string Seizoen, long Poule)> _cachePoules = [];
        private readonly HashSet<(string Seizoen, long Poule)> _budgetPoules = [];
        internal int ClubGetAanvragen => _run.Aanvragen;
        internal int PoulesUitCache => _cachePoules.Count;
        internal int PoulesNaBudget => _budgetPoules.Count;
        internal List<TeamFaseDistrict> NieuweControles { get; } = [];

        internal DateTimeOffset LaatstePoging(TeamFaseBron bron) => bron.PouleCode is { } poule
            && _bewijs.TryGetValue((bron.Seizoen, poule, BronSleutel(bron)), out var eerder)
                ? eerder.GecontroleerdOpUtc : DateTimeOffset.MinValue;

        private static string BronSleutel(TeamFaseBron bron) => Vingerafdruk(new { bron.Competitie, bron.Klasse, bron.Poule });

        internal async Task<string?> LeesAsync(TeamFaseWedstrijd rij, CancellationToken ct)
        {
            var bron = rij.Bron;
            if (bron.PouleCode is not > 0 || !TeamFaseBepaling.Bepaal(bron, null).Definitief) return null;
            var sleutel = BronSleutel(bron);
            var key = (bron.Seizoen, bron.PouleCode.Value, sleutel);
            var bestaand = _bewijs.GetValueOrDefault(key);
            var poule = (bron.Seizoen, bron.PouleCode.Value);
            if (!MagOphalen(bestaand, nu))
            {
                _cachePoules.Add(poule);
                return bestaand?.District;
            }
            if (_afgeremd || bron.Wedstrijdnummer is not > 0 || !rij.BewijsDatum.HasValue) return bestaand?.District;
            if (_budgetOp) { _budgetPoules.Add(poule); return bestaand?.District; }
            var controle = await _run.ControleerAsync(bron.Wedstrijdnummer.Value, rij.BewijsDatum.Value, rij.GeverifieerdPublicMatchId, ct);
            if (controle.Status == "budget")
            {
                _budgetOp = true;
                _budgetPoules.Add(poule);
                return bestaand?.District;
            }
            if (controle.Status == "uitgeschakeld") { _afgeremd = true; return bestaand?.District; }
            _afgeremd = controle.Status is "begrensd" or "bronfout";
            var resultaat = DistrictUitkomst(rij, sleutel, controle, bestaand, nu);
            NieuweControles.Add(resultaat);
            _bewijs[key] = resultaat;
            return resultaat.District;
        }
    }

    private static TeamFaseDistrict DistrictUitkomst(TeamFaseWedstrijd rij, string sleutel, SportlinkDistrictResultaat controle,
        TeamFaseDistrict? bestaand, DateTimeOffset nu)
    {
        var bron = rij.Bron;
        var nieuw = controle.District is { } d && GeldigDistrict(bron, d) ? d : null;
        var onbekend = nieuw is null && controle.Status == "bevestigd";
        return new(bron.Seizoen, bron.PouleCode!.Value, sleutel, nieuw ?? bestaand?.District,
            onbekend ? "onbekend" : controle.Status, nu, onbekend ? nu.AddDays(1) : controle.OpnieuwVanafUtc,
            nieuw is null ? bestaand?.BewijsWedstrijdcode : bron.Wedstrijdcode,
            nieuw is null ? bestaand?.BewijsWedstrijdnummer : bron.Wedstrijdnummer,
            nieuw is null ? bestaand?.BewijsDatum : rij.BewijsDatum);
    }

    private static bool BehoudCategorie(TeamFaseVersie? vorige, TeamFaseDuiding duiding, TeamFaseBron bron)
        => vorige is { CategorieBron: "sportlink" } && duiding.CategorieBron is "knvb" or "onbekend"
        && vorige.PouleCode == bron.PouleCode && vorige.Competitie == bron.Competitie && vorige.Klasse == bron.Klasse;

    private static bool MagOphalen(TeamFaseDistrict? c, DateTimeOffset nu) => c is null
        || (c.OpnieuwVanafUtc is null || c.OpnieuwVanafUtc <= nu)
        && (c.Status != "bevestigd" || c.GecontroleerdOpUtc + SportlinkDistrictRun.Geldigheid <= nu);

    private static bool GeldigDistrict(TeamFaseBron bron, string district) => district.Length is > 0 and <= 100
        && (TeamFaseBepaling.Bepaal(bron, district).KalenderRegio is not null || TeamFaseBepaling.Normaliseer(district) is "LANDELIJK" or "KNVB LANDELIJK" or "KNVB DISTRICT LANDELIJK");
}
