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
