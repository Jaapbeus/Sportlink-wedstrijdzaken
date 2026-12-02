using Npgsql;
using FunctionApp.Postgres.Planner;
using Microsoft.Extensions.Logging;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Sync;

namespace FunctionApp.Postgres.Sync;

internal static partial class TeamFaseSyncRepository
{
    internal static Task<bool> VerwerkAsync(string connectionString, string clubCode, ISportlinkClubClient? client, ILogger log)
        => TeamFaseSynchronisatie.SynchroniseerAsync(clubCode.Equals("ALLSTARS", StringComparison.OrdinalIgnoreCase) ? null : client, log, async vandaag =>
        {
            await using var verbinding = new NpgsqlConnection(connectionString);
            await verbinding.OpenAsync();
            return await LeesAsync(verbinding, clubCode, vandaag);
        }, async (mutaties, nu) =>
        {
            await using var verbinding = new NpgsqlConnection(connectionString);
            await verbinding.OpenAsync();
            await BewaarAsync(verbinding, clubCode, mutaties, nu);
        });

    internal static async Task<TeamFaseMomentopname> LeesAsync(NpgsqlConnection verbinding, string clubCode, DateOnly vandaag)
    {
        await using var cmd = new NpgsqlCommand(BronSql, verbinding);
        PostgresClubScope.AddClubParam(cmd, clubCode);
        cmd.Parameters.AddWithValue("vandaag", vandaag);
        return TeamFaseSynchronisatie.LeesMomentopname((string)(await cmd.ExecuteScalarAsync())!);
    }

    internal static async Task BewaarAsync(NpgsqlConnection verbinding, string clubCode, TeamFaseMutaties mutaties, DateTimeOffset nu)
    {
        if (mutaties.Indelingen.Count == 0 && mutaties.Districtscontroles.Count == 0) return;
        await using var tx = await verbinding.BeginTransactionAsync();
        await using var cmd = new NpgsqlCommand(InvoerSql, verbinding, tx);
        cmd.Parameters.AddWithValue("clubcode", clubCode);
        cmd.Parameters.AddWithValue("indelingen", TeamFaseSynchronisatie.Json(mutaties.Indelingen));
        cmd.Parameters.AddWithValue("controles", TeamFaseSynchronisatie.Json(mutaties.Districtscontroles));
        cmd.Parameters.AddWithValue("nu", nu.UtcDateTime);
        var verouderd = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        if (verouderd > 0) throw new InvalidOperationException("Indeling gewijzigd sinds het lezen van de fasehistorie.");
        cmd.CommandText = OpslagSql;
        await cmd.ExecuteNonQueryAsync();
        await tx.CommitAsync();
    }
}
