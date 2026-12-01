using System.Data;
using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using FunctionApp.Postgres.Sportlink;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Npgsql;
using Planner.Endpoints.Http;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;

namespace FunctionApp.Postgres.Admin;

public static class AdminTeamFaseOvernameFunction
{
    [Function("AdminTeamFaseOvername")]
    public static Task<IActionResult> Overname(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "beheer/teams/faseovername")] HttpRequest req, FunctionContext context)
    {
        var log = context.GetLogger("AdminTeamFaseOvername");
        return SportlinkEndpointSupport.ExecuteWedstrijdzakenAsync(req, log, "bevestigde teamindelingen volgen", club =>
            BoundedRequestBodyReader.ExecuteJsonAsync<TeamFaseOvernameAanvraag>(req, aanvraag =>
                TeamFaseOvernameEndpointCore.VerwerkAsync(aanvraag,
                    () => TeamRoosterRepository.HaalSeizoenenOpAsync(PostgresDatabaseConfig.ConnectionString, club),
                    a => NeemOverAsync(PostgresDatabaseConfig.ConnectionString, club, a))));
    }

    internal static async Task<int?> NeemOverAsync(string cs, string club, TeamFaseOvernameAanvraag aanvraag)
    {
        await using var conn = new NpgsqlConnection(cs);
        await conn.OpenAsync();
        await using var tx = await conn.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var teams = await TeamKenmerkRepository.HaalKenmerkenOpAsync(conn, tx, club, aanvraag.Seizoen);
            var wijzigingen = TeamFaseOvername.Controleer(aanvraag, teams);
            if (wijzigingen is null || wijzigingen.Count == 0) return wijzigingen?.Count;
            const string sql = """
                INSERT INTO public.teamfasekeuze (clubcode,teamid,seizoen,categoriekeuze,regiokeuze)
                SELECT @club, t.id, @seizoen, CASE WHEN t.cat THEN 'sportlink' END, CASE WHEN t.reg THEN 'sportlink' END
                FROM unnest(@ids, @cats, @regs) AS t(id,cat,reg)
                ON CONFLICT (clubcode,teamid,seizoen) DO UPDATE SET
                    categoriekeuze = COALESCE(EXCLUDED.categoriekeuze,teamfasekeuze.categoriekeuze),
                    regiokeuze = COALESCE(EXCLUDED.regiokeuze,teamfasekeuze.regiokeuze)
                """;
            await using var cmd = new NpgsqlCommand(sql, conn, tx);
            cmd.Parameters.AddWithValue("club", club);
            cmd.Parameters.AddWithValue("seizoen", aanvraag.Seizoen);
            cmd.Parameters.AddWithValue("ids", wijzigingen.Select(w => w.TeamId).ToArray());
            cmd.Parameters.AddWithValue("cats", wijzigingen.Select(w => w.Categorie != null).ToArray());
            cmd.Parameters.AddWithValue("regs", wijzigingen.Select(w => w.KalenderRegio != null).ToArray());
            var aantal = await cmd.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return aantal;
        }
        catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected)
        {
            return null;
        }
    }
}
