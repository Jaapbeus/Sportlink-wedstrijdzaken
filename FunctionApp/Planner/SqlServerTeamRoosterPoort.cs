using System.Globalization;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Planner.Endpoints.Teamrooster;
using Planner.Shared;
using Planner.Shared.Email;
using Planner.Shared.Knvb;
using Planner.Shared.Teamrooster;

namespace SportlinkFunction.Planner;

/// <summary>
/// SQL Server-implementatie van de gegevenspoort van het teamrooster (#2032), gebonden aan één clubcode. De
/// beslislogica staat in <c>Planner.Endpoints</c> en <c>Planner.Shared</c>; deze klasse levert alleen de
/// query's en de vertaling van rijen naar de roostertypen. Tegenhanger op de Postgres-tier:
/// <c>PostgresTeamRoosterPoort</c>.
/// <para>
/// <see cref="ControleerVeldAsync"/> gebruikt de bestaande beschikbaarheidscheck van deze tier, die de
/// verbindingsgegevens zelf uit <see cref="SystemUtilities.DatabaseConfig"/> haalt; alle andere methoden lezen via
/// de meegegeven connectiestring.
/// </para>
/// </summary>
public sealed partial class SqlServerTeamRoosterPoort : ITeamRoosterPoort
{
    private readonly string _connectionString;
    private readonly string _clubCode;
    private readonly ILogger _log;
    private readonly DateOnly? _vandaag;

    /// <param name="vandaag">De datum waarmee de veldcheck rekent (#2079); <c>null</c> = de systeemdatum.</param>
    public SqlServerTeamRoosterPoort(string connectionString, string clubCode, ILogger log, DateOnly? vandaag = null)
    {
        _connectionString = connectionString;
        _clubCode = clubCode;
        _log = log;
        _vandaag = vandaag;
    }

    private async Task<SqlConnection> OpenAsync()
    {
        var conn = new SqlConnection(_connectionString);
        await conn.OpenAsync();
        return conn;
    }

    private SqlCommand Command(SqlConnection conn, string sql)
    {
        var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@clubCode", _clubCode);
        return cmd;
    }

    public async Task<RoosterTeam?> ZoekTeamAsync(int? teamId, string? teamNaam)
    {
        await using var conn = await OpenAsync();
        if (teamId is { } id && await LeesTeamAsync(conn, id) is { } opId)
            return opId;
        if (string.IsNullOrWhiteSpace(teamNaam))
            return null;

        var gevonden = await PlannerMatchRepository.ZoekTeamIdAsync(conn, _clubCode, teamNaam);
        return gevonden is { } naamId ? await LeesTeamAsync(conn, naamId) : null;
    }

    private async Task<RoosterTeam?> LeesTeamAsync(SqlConnection conn, int teamId)
    {
        await using var cmd = Command(conn, @"
            SELECT [TeamId], [Teamnaam], [LeeftijdsCategorie], [Categorie]
            FROM [dbo].[Teams]
            WHERE [ClubCode] = @clubCode AND [TeamId] = @teamId AND [IsActief] = 1");
        cmd.Parameters.AddWithValue("@teamId", teamId);
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return null;
        return new RoosterTeam(
            reader.GetInt32(0), reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3));
    }

    public async Task<IReadOnlyList<SeizoenPeriode>> HaalSeizoenenOpAsync()
    {
        await using var conn = await OpenAsync();
        await using var cmd = Command(conn, @"
            SELECT [DateFrom], [DateUntil] FROM [dbo].[ClubSeason]
            WHERE [ClubCode] = @clubCode ORDER BY [DateFrom]");
        var resultaat = new List<SeizoenPeriode>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var van = DateOnly.FromDateTime(reader.GetDateTime(0));
            var tot = DateOnly.FromDateTime(reader.GetDateTime(1));
            resultaat.Add(new SeizoenPeriode(
                string.Create(CultureInfo.InvariantCulture, $"{van.Year}/{tot.Year}"), van, tot));
        }

        return resultaat;
    }

    public async Task<IReadOnlyList<DekkingJob>> HaalDekkingJobsOpAsync(DateTimeOffset afgerondVanafUtc)
    {
        await using var conn = await OpenAsync();
        await using var cmd = Command(conn, @"
            SELECT [StartedAt], [CompletedAt], [WeekOffsetFrom], [WeekOffsetTo], [Status]
            FROM [dbo].[SyncJobs]
            WHERE [ClubCode] = @clubCode AND [StartedAt] IS NOT NULL AND [CompletedAt] IS NOT NULL
              AND [CompletedAt] >= @vanaf");
        cmd.Parameters.Add("@vanaf", System.Data.SqlDbType.DateTime2).Value = afgerondVanafUtc.UtcDateTime;
        var resultaat = new List<DekkingJob>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            resultaat.Add(DekkingJobVertaling.Van(
                Utc(reader.GetDateTime(0)), Utc(reader.GetDateTime(1)),
                reader.GetInt32(2), reader.GetInt32(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
        }

        return resultaat;
    }

    private static DateTimeOffset Utc(DateTime dbWaarde) => new(DateTime.SpecifyKind(dbWaarde, DateTimeKind.Utc));

    public async Task<TeamKenmerkDto?> HaalTeamKenmerkOpAsync(int teamId, string seizoen)
        => (await SportlinkFunction.Admin.AdminTeamKenmerkenRepository.GetKenmerkenAsync(_clubCode, _connectionString, seizoen, teamId)).SingleOrDefault();

    public async Task<string?> HaalTeamRegioOpAsync(int teamId, string seizoen)
    {
        await using var conn = await OpenAsync();
        await using var cmd = Command(conn, @"SELECT Regio FROM dbo.TeamKalenderRegio
            WHERE ClubCode = @clubCode AND TeamId = @teamId AND Seizoen = @seizoen");
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = seizoen;
        return await cmd.ExecuteScalarAsync() as string;
    }

    public async Task<RoosterClubInstellingen> HaalClubInstellingenOpAsync()
    {
        await using var conn = await OpenAsync();
        await using var cmd = Command(conn, @"
            SELECT [Speeldag], [DoordeweeksToegestaan], [KnvbStandaardRegio]
            FROM [dbo].[AppSettings] WHERE [ClubCode] = @clubCode");
        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return new RoosterClubInstellingen(DayOfWeek.Saturday, false, null);

        var speeldag = SpeeldagInstelling.NaarDag(reader.IsDBNull(0) ? null : reader.GetString(0)) ?? DayOfWeek.Saturday;
        return new RoosterClubInstellingen(
            speeldag, !reader.IsDBNull(1) && reader.GetBoolean(1), reader.IsDBNull(2) ? null : reader.GetString(2));
    }

    public Task<int?> HaalSpeelschemaOpAsync(RoosterTeam team, long? pouleCode = null)
        => PouleSpeelschemaRepository.HaalSpeelschemaOpAsync(_connectionString, _clubCode, team, pouleCode);

    public Task<IReadOnlyList<string>> HaalTeamSpeeldagenOpAsync(RoosterTeam team)
        => TeamSpeeldagRepository.HaalSpeeldagenOpAsync(_connectionString, _clubCode, team);

    public async Task<bool> IsSnipperdagGebruiktAsync(int teamId, string seizoen)
    {
        await using var conn = await OpenAsync();
        await using var cmd = Command(conn, @"
            SELECT [Gebruikt] FROM [dbo].[TeamSnipperdag]
            WHERE [ClubCode] = @clubCode AND [TeamId] = @teamId AND [Seizoen] = @seizoen");
        cmd.Parameters.AddWithValue("@teamId", teamId);
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = seizoen;
        return await cmd.ExecuteScalarAsync() is true;
    }

    public async Task<SpoorKalender?> HaalKalenderOpAsync(string seizoen, string regio, string spoor)
    {
        await using var conn = await OpenAsync();
        await using var versie = Command(conn, @"
            SELECT [Status], [Startdatum], [Bronversie] FROM [dbo].[KnvbKalenderVersie]
            WHERE [Seizoen] = @seizoen AND [Regio] = @regio AND [Spoor] = @spoor");
        VoegKalenderSleutelToe(versie, seizoen, regio, spoor);
        KalenderStatus status;
        DateOnly? startdatum;
        string? bronversie;
        await using (var reader = await versie.ExecuteReaderAsync())
        {
            if (!await reader.ReadAsync())
                return null;
            var gevonden = StatusUitTekst(reader.GetString(0));
            if (gevonden is null)
                return null;
            status = gevonden.Value;
            startdatum = reader.IsDBNull(1) ? null : DateOnly.FromDateTime(reader.GetDateTime(1));
            bronversie = reader.IsDBNull(2) ? null : reader.GetString(2);
        }

        return new SpoorKalender(seizoen, regio, spoor, status, startdatum, bronversie,
            await LeesKalenderDagenAsync(conn, seizoen, regio, spoor));
    }

    private async Task<List<SpoorDag>> LeesKalenderDagenAsync(SqlConnection conn, string seizoen, string regio, string spoor)
    {
        await using var cmd = Command(conn, @"
            SELECT [Datum], [DagType], [Fase] FROM [dbo].[KnvbKalenderSpoorDag]
            WHERE [Seizoen] = @seizoen AND [Regio] = @regio AND [Spoor] = @spoor
            ORDER BY [Datum]");
        VoegKalenderSleutelToe(cmd, seizoen, regio, spoor);
        var dagen = new List<SpoorDag>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (DagtypeUitTekst(reader.GetString(1)) is { } dagtype)
                dagen.Add(new SpoorDag(DateOnly.FromDateTime(reader.GetDateTime(0)), dagtype,
                    reader.IsDBNull(2) ? null : reader.GetInt16(2)));
        }

        return dagen;
    }

    private static void VoegKalenderSleutelToe(SqlCommand cmd, string seizoen, string regio, string spoor)
    {
        cmd.Parameters.Add("@seizoen", System.Data.SqlDbType.VarChar, 9).Value = seizoen;
        cmd.Parameters.Add("@regio", System.Data.SqlDbType.VarChar, 20).Value = regio;
        cmd.Parameters.Add("@spoor", System.Data.SqlDbType.VarChar, 30).Value = spoor;
    }

    private static KalenderStatus? StatusUitTekst(string tekst) => tekst switch
    {
        "gecontroleerd" => KalenderStatus.Gecontroleerd,
        "concept" => KalenderStatus.Concept,
        "alleen-startdatum" => KalenderStatus.AlleenStartdatum,
        _ => null,
    };

    private static KalenderDagtype? DagtypeUitTekst(string tekst) => tekst switch
    {
        "Competitie" => KalenderDagtype.Competitie,
        "Beker" => KalenderDagtype.Beker,
        "Inhaal" => KalenderDagtype.Inhaal,
        "InhaalOfBeker" => KalenderDagtype.InhaalOfBeker,
        "Vrij" => KalenderDagtype.Vrij,
        "NC" => KalenderDagtype.Nacompetitie,
        _ => null,
    };
}
