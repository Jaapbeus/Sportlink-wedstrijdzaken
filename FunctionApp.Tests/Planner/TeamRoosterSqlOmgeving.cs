using FunctionApp.Tests.Feedback;
using Microsoft.Data.SqlClient;
using SportlinkFunction;

namespace FunctionApp.Tests.Planner;

/// <summary>
/// Wegwerpclub op een echte SQL Server voor de teamrooster-tests (#2032): clubinstellingen, seizoenen, twee teams, twee
/// velden, speeltijden, Sportlink-wedstrijden (thuis, uit, afgelast, beker, oefenwedstrijd, verwijderd) en een zelf
/// geplande oefenwedstrijd. De data wordt gecommit (de poort opent eigen verbindingen) en bij het opruimen
/// verwijderd; de assembly draait zonder testparallellisme. Zet daarvoor <c>SQLSERVER_TEST_CONNECTION_STRING</c> én
/// <c>SqlConnectionString</c> op dezelfde wegwerpdatabase, opgebouwd met <c>Database/Script.PostDeployment1.sql</c>.
/// </summary>
internal sealed class TeamRoosterSqlOmgeving : IAsyncDisposable
{
    internal const string Club = "ZROOSTER2032";
    internal const string Accommodatie = "Testaccommodatie";
    internal const string Team1 = Club + " JO11-1";
    internal const string Team2 = Club + " JO12-1";
    internal const int Veld1 = -2032;
    internal const int Veld2 = -2033;

    private readonly SqlConnection _conn;
    private readonly List<string> _syncClubs = [];

    internal int TeamId1 { get; private set; }
    internal int TeamId2 { get; private set; }

    internal static string ConnectionString => Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvVar)
        ?? throw new InvalidOperationException($"{SqlServerFactAttribute.EnvVar} niet gezet.");

    private TeamRoosterSqlOmgeving(SqlConnection conn) => _conn = conn;

    internal static async Task<TeamRoosterSqlOmgeving> OpenAsync(bool metWedstrijden = true)
    {
        var conn = new SqlConnection(ConnectionString);
        await conn.OpenAsync();
        var omgeving = new TeamRoosterSqlOmgeving(conn);
        try
        {
            await omgeving.BronschemaEnViewAsync();
            await omgeving.OpruimenAsync();
            await omgeving.ClubEnTeamsAsync();
            if (metWedstrijden)
                await omgeving.WedstrijdenAsync();
            SystemUtilities.AppSettings.SetForTests("clubCode", Club);
            SystemUtilities.AppSettings.SetForTests("useRealtimeApi", "false");
            return omgeving;
        }
        catch
        {
            await omgeving.DisposeAsync();
            throw;
        }
    }

    internal async Task<int> ExecAsync(string sql, params (string Naam, object? Waarde)[] parameters)
    {
        await using var cmd = new SqlCommand(sql, _conn);
        if (sql.Contains("@club", StringComparison.Ordinal))
            cmd.Parameters.AddWithValue("@club", Club);
        foreach (var (naam, waarde) in parameters)
            cmd.Parameters.AddWithValue(naam, waarde ?? DBNull.Value);
        return await cmd.ExecuteNonQueryAsync();
    }

    internal async Task<object?> ScalarAsync(string sql, params (string Naam, object? Waarde)[] parameters)
    {
        await using var cmd = new SqlCommand(sql, _conn);
        if (sql.Contains("@club", StringComparison.Ordinal))
            cmd.Parameters.AddWithValue("@club", Club);
        foreach (var (naam, waarde) in parameters)
            cmd.Parameters.AddWithValue(naam, waarde ?? DBNull.Value);
        return await cmd.ExecuteScalarAsync();
    }

    internal Task WedstrijdAsync(
        long code, string datum, string tijd, string thuis, string uit, string team, string soort, string status,
        string? veld, string accommodatie = Accommodatie, string competitie = "Onder 11 (2e fase)", bool verwijderd = false) =>
        ExecAsync(@"
            INSERT INTO his.matches (bk_matches, wedstrijdcode, kaledatum, aanvangstijd, accommodatie, status, teamnaam, wedstrijd,
                                     thuisteam, uitteam, competitiesoort, competitie, klasse, poule, veld, ClubCode, mta_deleted)
            VALUES (@bk, @code, @datum, @tijd, @accommodatie, @status, @team, @wedstrijd,
                    @thuis, @uit, @soort, @competitie, N'1e klasse', N'01', @veld, @club, @verwijderd)",
            ("@bk", $"ztr2032-{code}"), ("@code", code), ("@datum", datum), ("@tijd", tijd), ("@accommodatie", accommodatie),
            ("@status", status), ("@team", team), ("@wedstrijd", $"{thuis} - {uit}"), ("@thuis", thuis), ("@uit", uit),
            ("@soort", soort), ("@competitie", competitie), ("@veld", veld),
            ("@verwijderd", verwijderd ? DateTime.UtcNow : null));

    private async Task BronschemaEnViewAsync()
    {
        // De bronschema's van de sync bestaan pas na de eerste sync; maak ze met de echte definities, net als de view-tests.
        foreach (var tabel in new[] { "Teams", "Matches", "MatchDetails" })
            if (await ScalarAsync($"SELECT OBJECT_ID(N'his.{tabel}')") is DBNull)
                await ExecAsync(await File.ReadAllTextAsync(Bron($"Database/his/Tables/{tabel}.sql")));
        await ExecAsync("DROP VIEW IF EXISTS planner.AlleWedstrijdenOpVeld");
        await ExecAsync(await File.ReadAllTextAsync(Bron("Database/planner/Views/AlleWedstrijdenOpVeld.sql")));
    }

    private async Task ClubEnTeamsAsync()
    {
        await using (var enabled = new SqlCommand("SELECT ClubCode FROM dbo.AppSettings WHERE SyncEnabled = 1", _conn))
        await using (var reader = await enabled.ExecuteReaderAsync())
            while (await reader.ReadAsync()) _syncClubs.Add(reader.GetString(0));

        await ExecAsync(@"
            UPDATE dbo.AppSettings SET SyncEnabled = 0;
            INSERT INTO dbo.AppSettings (ClubName, ClubCode, SportlinkApiUrl, SportlinkClientId, SeasonStartMonth, Accommodatie, SyncEnabled, KnvbStandaardRegio)
            VALUES (N'Roostertest', @club, N'https://allstars-fc.test', N'test-client', 7, @accommodatie, 1, N'West');
            INSERT INTO dbo.ClubSeason (ClubCode, Name, DateFrom, DateUntil) VALUES
                (@club, N'2026-2027', '2026-07-01', '2027-06-30'), (@club, N'2027-2028', '2027-07-01', '2028-06-30');
            INSERT INTO dbo.Velden (VeldNummer, VeldNaam, HeeftKunstlicht, ClubCode) VALUES (@v1, N'Veld 1', 1, @club), (@v2, N'Veld 2', 1, @club);
            INSERT INTO dbo.Speeltijden (Leeftijd, Veldafmeting, WedstrijdTotaal, WedstrijdHelft, WedstrijdRust, ClubCode) VALUES
                (N'JO11', 1, 60, 25, 10, @club), (N'JO12', 1, 60, 25, 10, @club);
            INSERT INTO his.teams (bk_teams, teamnaam, leeftijdscategorie, ClubCode) VALUES
                (N'ztr2032-1', @team1, N'Onder 11', @club), (N'ztr2032-2', @team2, N'Onder 12', @club);",
            ("@accommodatie", Accommodatie), ("@v1", Veld1), ("@v2", Veld2), ("@team1", Team1), ("@team2", Team2));

        TeamId1 = Convert.ToInt32(await ScalarAsync(@"
            INSERT INTO dbo.Teams (ClubCode, Teamnaam, TeamnaamGenormaliseerd, LeeftijdsCategorie) OUTPUT INSERTED.TeamId
            VALUES (@club, @naam, N'JO11-1', N'JO11')", ("@naam", Team1)));
        TeamId2 = Convert.ToInt32(await ScalarAsync(@"
            INSERT INTO dbo.Teams (ClubCode, Teamnaam, TeamnaamGenormaliseerd, LeeftijdsCategorie, Categorie) OUTPUT INSERTED.TeamId
            VALUES (@club, @naam, N'JO12-1', N'JO12', N'A')", ("@naam", Team2)));
    }

    private async Task WedstrijdenAsync()
    {
        await WedstrijdAsync(20321, "2026-10-03", "10:00", Team1, "Tegenstander A", Team1, "regulier", "Te spelen", "Veld 1 A");
        await WedstrijdAsync(20322, "2026-10-10", "13:00", "Tegenstander B", Team1, Team1, "regulier", "Afgelast", null, "Elders");
        await WedstrijdAsync(20323, "2026-10-17", "10:00", Team1, "Tegenstander C", Team1, "beker", "Uitgespeeld", "Veld 1 A");
        await WedstrijdAsync(20324, "2026-10-24", "11:00", Team1, "Tegenstander D", Team1, "Oefenwedstrijd", "Te spelen", "Veld 2 A");
        await WedstrijdAsync(20325, "2027-08-15", "10:00", Team1, "Tegenstander E", Team1, "regulier", "Te spelen", "Veld 1 A");
        await WedstrijdAsync(20326, "2026-12-12", "12:00", Team2, "Tegenstander F", Team2, "regulier", "Te spelen", "Veld 2 A", competitie: "Onder 12 (2e fase)");
        await WedstrijdAsync(20327, "2026-11-07", "10:00", Team1, "Tegenstander G", Team1, "regulier", "Te spelen", "Veld 1 A", verwijderd: true);
        await WedstrijdAsync(20328, "2027-09-04", "10:00", Team2, "Tegenstander H", Team2, "Oefenwedstrijd", "Te spelen", "Veld 2 A");
        await WedstrijdAsync(20329, "2027-09-11", "10:00", Team2, "Tegenstander I", Team2, "regulier", "Afgelast", "Veld 2 A");
        await WedstrijdAsync(20330, "2027-10-02", "10:00", "Tegenstander J", Team2, Team2, "regulier", "Te spelen", null, "Elders");
        await ExecAsync(@"
            INSERT INTO planner.GeplandeWedstrijden (Datum, AanvangsTijd, EindTijd, VeldNummer, LeeftijdsCategorie, TeamNaam, Tegenstander, WedstrijdDuurMinuten, Status, IsVervallen, ClubCode)
            VALUES ('2026-10-31', '15:00', '16:00', @v2, N'JO11', @team1, N'Vriendenteam', 60, N'Bevestigd', 0, @club),
                   ('2026-11-14', '15:00', '16:00', @v2, N'JO11', @team1, N'Geannuleerd team', 60, N'Geannuleerd', 0, @club),
                   ('2026-11-21', '15:00', '16:00', @v2, N'JO11', @team1, N'Vervallen team', 60, N'Bevestigd', 1, @club)",
            ("@v2", Veld2), ("@team1", Team1));
    }

    private async Task OpruimenAsync()
    {
        await ExecAsync(@"
            DELETE FROM planner.GeplandeWedstrijden WHERE ClubCode = @club;
            DELETE FROM his.matchdetails WHERE ClubCode = @club;
            DELETE FROM his.matches WHERE ClubCode = @club;
            DELETE FROM his.teams WHERE ClubCode = @club;
            DELETE FROM dbo.TeamSnipperdag WHERE ClubCode = @club;
            DELETE FROM dbo.PouleSpeelschema WHERE ClubCode = @club;
            DELETE FROM dbo.TeamAliassen WHERE ClubCode = @club;
            DELETE FROM dbo.Teams WHERE ClubCode = @club;
            DELETE FROM dbo.VeldBeschikbaarheid WHERE ClubCode = @club;
            DELETE FROM dbo.Velden WHERE ClubCode = @club;
            DELETE FROM dbo.Speeltijden WHERE ClubCode = @club;
            DELETE FROM dbo.ClubSeason WHERE ClubCode = @club;
            DELETE FROM dbo.SyncJobs WHERE ClubCode = @club;
            DELETE FROM dbo.KnvbKalenderSpoorDag WHERE Spoor LIKE N'ztest-%';
            DELETE FROM dbo.KnvbKalenderVersie WHERE Spoor LIKE N'ztest-%';
            DELETE FROM dbo.AppSettingsAudit WHERE ClubCode = @club;
            DELETE FROM dbo.AppSettings WHERE ClubCode = @club");
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await OpruimenAsync();
            foreach (var club in _syncClubs)
                await ExecAsync("UPDATE dbo.AppSettings SET SyncEnabled = 1 WHERE ClubCode = @c", ("@c", club));
        }
        finally
        {
            SystemUtilities.AppSettings.ResetForTests();
            await _conn.DisposeAsync();
        }
    }

    private static string Bron(string relatief)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Sportlink-wedstrijdzaken.slnf")) ||
                Directory.Exists(Path.Combine(dir.FullName, ".githooks")))
                return Path.Combine(dir.FullName, relatief);
        throw new DirectoryNotFoundException("Repository root niet gevonden.");
    }
}
