using System.Data.Common;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace FunctionApp.Postgres.Sync;

/// <summary>
/// Holds one non-pooled PostgreSQL session advisory lock for the shared-staging cycle.
/// Voorwaarde (#2005): de lock vervalt met het einde van de databasesessie. Bij een directe
/// verbinding geldt dat zodra de clientverbinding sluit; achter een serverzijdige connection pooler
/// moet de lease een sessiegebonden (session-mode) verbinding hebben en moet de pooler de backend
/// sluiten of de sessiestatus resetten (bijv. DISCARD ALL, dat sessie-advisory-locks vrijgeeft) bij het
/// einde van de clientsessie. Een transaction-mode pooler wordt voor deze lease niet ondersteund.
/// </summary>
internal sealed class PostgresSyncStagingLease : IAsyncDisposable
{
    private const long LockKey = 6003383512567511628;
    private readonly NpgsqlConnection _connection;

    private readonly ILogger? _log;

    // Alleen voor diagnostiek en tests: de backend-pid van de sessie die de lock houdt.
    internal int SessieId => _connection.ProcessID;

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
        // Dispose sluit de clientverbinding en bij een directe verbinding beëindigt dat de databasesessie,
        // waarmee Postgres de sessie-advisory-lock vrijgeeft. Achter een serverzijdige pooler geldt dat alleen
        // met een session-mode verbinding waarbij de pooler de backend sluit of de sessie reset (bijv.
        // DISCARD ALL); een transaction-mode pooler wordt niet ondersteund (zie de klassesamenvatting).
        // De verbinding staat minutenlang idle en kan door de server worden gereset; een falende unlock
        // mag de uitkomst van de al afgeronde run niet vervangen. Bewust smalle set: DbException
        // (NpgsqlException/PostgresException), IOException (afgebroken socket) en
        // InvalidOperationException (verbinding niet meer bruikbaar; ObjectDisposedException is daar een
        // afgeleide van). Alles daarbuiten (bijv. OutOfMemoryException) blijft doorlopen.
        catch (Exception ex) when (ex is DbException or IOException or InvalidOperationException)
        {
            // Vaste tekst, het type en de SQLSTATE-code: een exceptiebericht kan hostnamen bevatten.
            _log?.LogWarning(
                "Vrijgeven van de staging-lease is mislukt; de lock vervalt met het sluiten van de sessie ({ExceptionType}, {SqlState}).",
                ex.GetType().Name, ex is PostgresException pg ? pg.SqlState : "geen");
        }
        finally
        {
            await _connection.DisposeAsync();
        }
    }
}
