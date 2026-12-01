using Microsoft.Data.SqlClient;
using SportlinkFunction.Planner;
using Microsoft.Extensions.Logging;
using Planner.Shared.Integrations.SportlinkClub;
using Planner.Shared.Sync;
using System.Data;

namespace SportlinkFunction;

internal static partial class TeamFaseSyncRepository
{
    internal static Task<bool> VerwerkAsync(string connectionString, string clubCode, ISportlinkClubClient? client, ILogger log)
        => TeamFaseSynchronisatie.SynchroniseerAsync(clubCode.Equals("ALLSTARS", StringComparison.OrdinalIgnoreCase) ? null : client, log, async vandaag =>
        {
            await using var verbinding = new SqlConnection(connectionString);
            await verbinding.OpenAsync();
            return await LeesAsync(verbinding, clubCode, vandaag);
        }, async (mutaties, nu) =>
        {
            await using var verbinding = new SqlConnection(connectionString);
            await verbinding.OpenAsync();
            await BewaarAsync(verbinding, clubCode, mutaties, nu);
        });

    internal static async Task<TeamFaseMomentopname> LeesAsync(SqlConnection verbinding, string clubCode, DateOnly vandaag)
    {
        await using var cmd = new SqlCommand(BronSql, verbinding);
        ClubScope.AddClubParam(cmd, clubCode);
        cmd.Parameters.Add("@vandaag", SqlDbType.Date).Value = vandaag.ToDateTime(TimeOnly.MinValue);
        return TeamFaseSynchronisatie.LeesMomentopname((string)(await cmd.ExecuteScalarAsync())!);
    }

    internal static async Task BewaarAsync(SqlConnection verbinding, string clubCode, TeamFaseMutaties mutaties, DateTimeOffset nu)
    {
        if (mutaties.Indelingen.Count == 0 && mutaties.Districtscontroles.Count == 0) return;
        await using var tx = (SqlTransaction)await verbinding.BeginTransactionAsync();
        await using var cmd = new SqlCommand(SchrijfSql, verbinding, tx);
        cmd.Parameters.Add("@clubcode", SqlDbType.NVarChar, 20).Value = clubCode;
        cmd.Parameters.Add("@indelingen", SqlDbType.NVarChar, -1).Value = TeamFaseSynchronisatie.Json(mutaties.Indelingen);
        cmd.Parameters.Add("@controles", SqlDbType.NVarChar, -1).Value = TeamFaseSynchronisatie.Json(mutaties.Districtscontroles);
        cmd.Parameters.Add("@nu", SqlDbType.DateTime2).Value = nu.UtcDateTime;
        try { await cmd.ExecuteNonQueryAsync(); }
        catch (SqlException ex) when (ex.Number == BronGewijzigd)
        {
            throw new InvalidOperationException("Indeling gewijzigd sinds het lezen van de fasehistorie.", ex);
        }
        await tx.CommitAsync();
    }
}
