using System.Data.Common;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FunctionApp.Postgres.Sync;

/// <summary>Holds one non-pooled PostgreSQL session advisory lock for the shared-staging cycle.</summary>
internal sealed class PostgresSyncStagingLease : IAsyncDisposable
{
    internal const long LockKey = 6003383512567511628;
    private readonly NpgsqlConnection _connection;

    private readonly ILogger? _log;

    private PostgresSyncStagingLease(NpgsqlConnection connection, ILogger? log)
    {
        _connection = connection;
        _log = log;
    }

    internal static async Task<PostgresSyncStagingLease?> TryAcquireAsync(
        string connectionString, CancellationToken cancellationToken = default, ILogger? log = null)
    {
        var leaseConnectionString = new NpgsqlConnectionStringBuilder(connectionString)
        {
            Pooling = false,
        }.ConnectionString;
        var connection = new NpgsqlConnection(leaseConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@lockkey);", connection);
            command.Parameters.AddWithValue("lockkey", LockKey);
            if (await command.ExecuteScalarAsync(cancellationToken) is true)
                return new PostgresSyncStagingLease(connection, log);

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
                await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@lockkey);", _connection);
                command.Parameters.AddWithValue("lockkey", LockKey);
                await command.ExecuteNonQueryAsync();
            }
        }
        // #2005: de unlock is overbodig voor de correctheid. Deze sessie gebruikt Pooling=false, dus
        // Dispose beëindigt de sessie en Postgres geeft de sessie-advisory-lock daarmee vrij. De
        // verbinding staat minutenlang idle en kan door de server worden gereset; een falende unlock
        // mag de uitkomst van de al afgeronde run niet vervangen. Bewust smalle set: DbException
        // (NpgsqlException/PostgresException), IOException (afgebroken socket) en
        // InvalidOperationException (verbinding niet meer bruikbaar, inclusief ObjectDisposedException).
        // Alles daarbuiten (bijv. OutOfMemoryException) blijft doorlopen.
        catch (Exception ex) when (ex is DbException or IOException or InvalidOperationException)
        {
            // Vaste tekst en alleen het type: een exceptiebericht kan hostnamen bevatten.
            _log?.LogWarning(
                "Vrijgeven van de staging-lease is mislukt; de lock vervalt met het sluiten van de sessie ({ExceptionType}).",
                ex.GetType().Name);
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }
}
