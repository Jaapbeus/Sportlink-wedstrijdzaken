using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace Planner.Endpoints.Teamrooster;

/// <summary>Een team zoals het rooster het nodig heeft. <paramref name="HandmatigeCategorie"/> is "A", "B" of null.</summary>
public sealed record RoosterTeam(int TeamId, string Naam, string? LeeftijdsCategorie, string? HandmatigeCategorie);

/// <summary>Clubinstellingen voor het rooster; <paramref name="KnvbRegio"/> null of leeg = geen kalender te zoeken.</summary>
public sealed record RoosterClubInstellingen(DayOfWeek Speeldag, bool DoordeweeksToegestaan, string? KnvbRegio)
{
    public string? IngesteldeKalenderRegio => string.IsNullOrWhiteSpace(KnvbRegio) ? null : KnvbRegio.Trim();
}

/// <summary>
/// Eén veldcontrole voor één datum. <paramref name="GewensteAanvang"/> en <paramref name="Dagdeel"/> mogen null zijn;
/// <paramref name="UitTeSluitenOefenwedstrijd"/> is de eigen oefenwedstrijd die op die dag niet meetelt (null = geen).
/// </summary>
public sealed record VeldControleVraag(
    DateOnly Datum, string TeamNaam, string? LeeftijdsCategorie, TimeOnly? GewensteAanvang, string? Dagdeel,
    RoosterWedstrijd? UitTeSluitenOefenwedstrijd);

/// <summary>
/// De gegevenspoort van het teamrooster (#2032): het enige dat een databasetier hoeft te leveren. Alle beslislogica
/// zit in <see cref="TeamRoosterOrkestratie"/> en <c>Planner.Shared</c>. De instantie is gebonden aan één clubcode.
/// </summary>
public interface ITeamRoosterPoort
{
    /// <summary>Zoekt het team op id (voorkeur) of naam; null als onbekend.</summary>
    Task<RoosterTeam?> ZoekTeamAsync(int? teamId, string? teamNaam);

    /// <summary>Alle seizoenen van de club.</summary>
    Task<IReadOnlyList<SeizoenPeriode>> HaalSeizoenenOpAsync();

    /// <summary>
    /// Alle wedstrijden van het team tussen twee datums (beide inclusief): elke status, thuis en uit, inclusief zelf
    /// geplande oefenwedstrijden. Vertaal Sportlink-teksten met <see cref="SportlinkWedstrijdVertaling"/>.
    /// </summary>
    Task<IReadOnlyList<RoosterWedstrijd>> HaalWedstrijdenOpAsync(RoosterTeam team, DateOnly van, DateOnly totEnMet);

    /// <summary>Synchronisatiejobs afgerond op of na het gegeven moment; vertaal met <see cref="DekkingJobVertaling"/>.</summary>
    Task<IReadOnlyList<DekkingJob>> HaalDekkingJobsOpAsync(DateTimeOffset afgerondVanafUtc);

    /// <summary>De kalender van seizoen + regio + spoor, of null als er geen versie bestaat.</summary>
    Task<SpoorKalender?> HaalKalenderOpAsync(string seizoen, string regio, string spoor);

    Task<TeamKenmerkDto?> HaalTeamKenmerkOpAsync(int teamId, string seizoen);

    Task<string?> HaalTeamRegioOpAsync(int teamId, string seizoen);

    Task<RoosterClubInstellingen> HaalClubInstellingenOpAsync();

    /// <summary>
    /// Het speelschema (12 of 14, uit <c>/poule-indeling</c>, #2045) van de poule van de reguliere competitie van het
    /// team; null als de poule niet eenduidig is, nog niet is opgehaald of geen bekend schema heeft. Alleen nodig voor senioren.
    /// </summary>
    Task<int?> HaalSpeelschemaOpAsync(RoosterTeam team, long? pouleCode = null);

    /// <summary>
    /// De speeldagteksten van Sportlink (<c>/teams</c>, reguliere competitie) van het team; leeg = onbekend (#2045). Zie
    /// <see cref="TeamSpeeldag.IsAndereDag"/>: een team met een andere dag dan de club krijgt geen voorstellen.
    /// </summary>
    Task<IReadOnlyList<string>> HaalTeamSpeeldagenOpAsync(RoosterTeam team);

    /// <summary>Is de snipperdag van het team in dit seizoen gebruikt?</summary>
    Task<bool> IsSnipperdagGebruiktAsync(int teamId, string seizoen);

    /// <summary>
    /// De laatste datum waarop de club een thuiswedstrijd heeft (competitie of beker, niet afgelast) in de
    /// Sportlink-kopie; null als er geen is. Tot die datum reikt het programma van de club: daarna kan de
    /// veldbezetting nog veranderen en is een veldoordeel hooguit voorlopig.
    /// </summary>
    Task<DateOnly?> HaalClubProgrammaHorizonAsync();

    /// <summary>De bestaande beschikbaarheidscheck voor één datum, met optioneel een uit te sluiten oefenwedstrijd.</summary>
    Task<IAntwoordBeschikbaarheid> ControleerVeldAsync(VeldControleVraag vraag);
}
