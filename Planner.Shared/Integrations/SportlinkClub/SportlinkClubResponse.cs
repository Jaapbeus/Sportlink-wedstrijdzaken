namespace Planner.Shared.Integrations.SportlinkClub;

/// <summary>
/// Status van een Sportlink Club API-aanroep.
/// </summary>
public enum SportlinkClubCallStatus
{
    /// <summary>
    /// Aanroep succesvol (HTTP 200-299).
    /// </summary>
    Ok,

    /// <summary>
    /// De functionele rol is niet gekoppeld aan een refresh token
    /// (geen plaintext token uit een omgevingsvariabele).
    /// </summary>
    RolNietGekoppeld,

    /// <summary>
    /// Refresh token is ongeldig (400 met invalid_grant). Gebruiker moet opnieuw koppelen.
    /// </summary>
    HerkoppelingVereist,

    /// <summary>De lokale gedeelde automatische-loginlease was bezet; er is geen Sportlink-aanroep gedaan.</summary>
    LokaleLeaseBezet,

    /// <summary>
    /// Sportlink-fout (niet-2xx HTTP status, JSON-deserialisatiefout, timeout, etc.).
    /// </summary>
    SportlinkFout,

    /// <summary>
    /// Netwerkfout (HttpRequestException, TaskCanceledException).
    /// </summary>
    NetwerkFout,

    /// <summary>De run heeft zijn maximum voor Club-verzoeken bereikt.</summary>
    AanvraagbudgetOp
}

/// <summary>
/// Standaard response-container voor Sportlink Club API-aanroepen.
/// </summary>
/// <typeparam name="T">Type van de response-data.</typeparam>
public sealed record SportlinkClubResponse<T>(
    SportlinkClubCallStatus Status,
    T? Data,
    string? FoutmeldingVoorLog,
    int? HttpStatusCode) where T : class
{
    internal DateTimeOffset? OpnieuwVanafUtc { get; init; }

    public bool IsSuccess => Status == SportlinkClubCallStatus.Ok && Data != null;
}
