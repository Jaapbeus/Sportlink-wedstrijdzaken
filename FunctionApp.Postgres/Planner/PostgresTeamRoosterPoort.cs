using FunctionApp.Postgres.Planner.Repositories;
using Microsoft.Extensions.Logging;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Planner;

/// <summary>
/// De Postgres-tier van de gegevenspoort van het teamrooster (#2032): één instantie per clubcode. Alle query's staan
/// in <see cref="TeamRoosterRepository"/> en <see cref="TeamKenmerkRepository"/>; de beslislogica in
/// <see cref="TeamRoosterOrkestratie"/> en <c>Planner.Shared</c>. SQL Server-tegenhanger: <c>SqlServerTeamRoosterPoort</c>.
/// <para>
/// <see cref="ControleerVeldAsync"/> roept de bestaande <see cref="AvailabilityService"/> aan; de eigen
/// oefenwedstrijd van het team op die dag telt daarbij niet mee (zie <see cref="OefenwedstrijdUitsluiting"/>).
/// </para>
/// </summary>
public sealed class PostgresTeamRoosterPoort : ITeamRoosterPoort
{
    private readonly string _connectionString;
    private readonly string _clubCode;
    private readonly ILogger _log;
    private readonly DateOnly? _vandaag;

    /// <param name="vandaag">De datum waarmee de veldcheck rekent (#2079); <c>null</c> = de systeemdatum.</param>
    public PostgresTeamRoosterPoort(string connectionString, string clubCode, ILogger log, DateOnly? vandaag = null)
    {
        _connectionString = connectionString;
        _clubCode = PostgresClubScope.Resolve(clubCode);
        _log = log;
        _vandaag = vandaag;
    }

    public Task<RoosterTeam?> ZoekTeamAsync(int? teamId, string? teamNaam)
        => TeamRoosterRepository.ZoekTeamAsync(_connectionString, _clubCode, teamId, teamNaam);

    public Task<IReadOnlyList<SeizoenPeriode>> HaalSeizoenenOpAsync()
        => TeamRoosterRepository.HaalSeizoenenOpAsync(_connectionString, _clubCode);

    public Task<IReadOnlyList<RoosterWedstrijd>> HaalWedstrijdenOpAsync(RoosterTeam team, DateOnly van, DateOnly totEnMet)
        => TeamRoosterRepository.HaalWedstrijdenOpAsync(_connectionString, _clubCode, team, van, totEnMet);

    public Task<IReadOnlyList<DekkingJob>> HaalDekkingJobsOpAsync(DateTimeOffset afgerondVanafUtc)
        => TeamRoosterRepository.HaalDekkingJobsOpAsync(_connectionString, _clubCode, afgerondVanafUtc);

    public Task<SpoorKalender?> HaalKalenderOpAsync(string seizoen, string regio, string spoor)
        => TeamRoosterRepository.HaalKalenderOpAsync(_connectionString, seizoen, regio, spoor);

    public async Task<TeamKenmerkDto?> HaalTeamKenmerkOpAsync(int teamId, string seizoen)
        => (await TeamKenmerkRepository.HaalKenmerkenOpAsync(_connectionString, _clubCode, seizoen, teamId)).SingleOrDefault();

    public Task<string?> HaalTeamRegioOpAsync(int teamId, string seizoen)
        => TeamKenmerkRepository.HaalTeamRegioOpAsync(_connectionString, _clubCode, teamId, seizoen);

    public Task<RoosterClubInstellingen> HaalClubInstellingenOpAsync()
        => TeamKenmerkRepository.HaalClubInstellingenOpAsync(_connectionString, _clubCode);

    public Task<int?> HaalSpeelschemaOpAsync(RoosterTeam team, long? pouleCode = null)
        => PouleSpeelschemaRepository.HaalSpeelschemaOpAsync(_connectionString, _clubCode, team, pouleCode);

    public Task<IReadOnlyList<string>> HaalTeamSpeeldagenOpAsync(RoosterTeam team)
        => TeamSpeeldagRepository.HaalSpeeldagenOpAsync(_connectionString, _clubCode, team);

    public Task<bool> IsSnipperdagGebruiktAsync(int teamId, string seizoen)
        => TeamKenmerkRepository.IsSnipperdagGebruiktAsync(_connectionString, _clubCode, teamId, seizoen);

    public Task<DateOnly?> HaalClubProgrammaHorizonAsync()
        => TeamRoosterRepository.HaalClubProgrammaHorizonAsync(_connectionString, _clubCode);

    public async Task<IAntwoordBeschikbaarheid> ControleerVeldAsync(VeldControleVraag vraag)
    {
        var verzoek = new CheckAvailabilityRequest
        {
            Datum = vraag.Datum.ToString("yyyy-MM-dd"),
            TeamNaam = vraag.TeamNaam,
            LeeftijdsCategorie = vraag.LeeftijdsCategorie,
            AanvangsTijd = vraag.GewensteAanvang?.ToString("HH:mm"),
            Dagdeel = vraag.Dagdeel,
        };
        return await AvailabilityService.CheckAvailabilityAsync(
            _connectionString, verzoek, _log, _clubCode, vraag.UitTeSluitenOefenwedstrijd, _vandaag);
    }
}
