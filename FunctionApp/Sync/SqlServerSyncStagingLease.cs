using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using static SportlinkFunction.SystemUtilities;

namespace SportlinkFunction;

/// <summary>Holds one database-wide SQL Server session lock for the full shared-staging cycle.</summary>
internal sealed class SqlServerSyncStagingLease : IAsyncDisposable
{
    private const string Resource = "sportlink-sync-staging-v1";
    private readonly SqlConnection _connection;

    private readonly ILogger? _log;

    // Alleen voor diagnostiek en tests: het server-sessie-id (spid) dat de applock houdt.
    internal int SessieId => _connection.ServerProcessId;

    private SqlServerSyncStagingLease(SqlConnection connection, ILogger? log)
    {
        _connection = connection;
        _log = log;
    }

    internal static async Task<SqlServerSyncStagingLease?> TryAcquireAsync(
        CancellationToken cancellationToken = default, ILogger? log = null)
    {
        var connection = new SqlConnection(DatabaseConfig.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new SqlCommand(
                "DECLARE @result int; EXEC @result = sys.sp_getapplock " +
                "@Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 0; " +
                "SELECT @result;", connection);
            command.Parameters.AddWithValue("@resource", Resource);
            var result = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            if (result >= 0)
                return new SqlServerSyncStagingLease(connection, log);

            await connection.DisposeAsync();
            return null;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (_connection.State == System.Data.ConnectionState.Open)
            {
                await using var command = new SqlCommand(
                    "EXEC sys.sp_releaseapplock @Resource = @resource, @LockOwner = 'Session';", _connection);
                command.Parameters.AddWithValue("@resource", Resource);
                await command.ExecuteNonQueryAsync();
            }
        }
        // #2005: de release is overbodig voor de correctheid. DatabaseConfig bouwt de verbindingsreeks
        // met Pooling=false (#808), dus Dispose sluit de fysieke verbinding en SQL Server geeft de
        // sessie-applock vrij wanneer de sessie wordt afgemeld (sp_getapplock-documentatie). Een
        // minutenlang idle verbinding kan door de server worden verbroken; een falende release mag de
        // uitkomst van de al afgeronde run niet vervangen. Bewust smalle set: DbException (SqlException),
        // IOException (afgebroken socket) en InvalidOperationException (verbinding niet meer bruikbaar,
        // inclusief ObjectDisposedException). Alles daarbuiten blijft doorlopen. Omdat er geen pool is,
        // is ClearPool niet nodig: een mislukte release kan geen lock op een gepoolde verbinding laten staan.
        catch (Exception ex) when (ex is DbException or IOException or InvalidOperationException)
        {
            // Vaste tekst, het type en het SQL-foutnummer: een exceptiebericht kan servernamen bevatten.
            _log?.LogWarning(
                "Vrijgeven van de staging-lease is mislukt; de lock vervalt met het sluiten van de sessie ({ExceptionType}, {SqlFoutnummer}).",
                ex.GetType().Name, ex is SqlException sql ? sql.Number.ToString() : "geen");
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }
}
