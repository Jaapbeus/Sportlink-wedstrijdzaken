using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Data.SqlClient;
using Planner.Endpoints.Http;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Teamrooster;
using SportlinkFunction.Planner;
using SportlinkFunction.Sportlink;

namespace SportlinkFunction.Admin;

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
                    new SqlServerTeamRoosterPoort(SystemUtilities.DatabaseConfig.ConnectionString, club, log).HaalSeizoenenOpAsync,
                    a => NeemOverAsync(SystemUtilities.DatabaseConfig.ConnectionString, club, a))));
    }

    internal static async Task<int?> NeemOverAsync(string cs, string club, TeamFaseOvernameAanvraag aanvraag)
    {
        using var conn = await AdminRepositoryHelpers.OpenConnectionAsync(cs);
        using var tx = (SqlTransaction)await conn.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var teams = await AdminTeamKenmerkenRepository.GetKenmerkenAsync(conn, tx, club, aanvraag.Seizoen);
            var wijzigingen = TeamFaseOvername.Controleer(aanvraag, teams);
            if (wijzigingen is null || wijzigingen.Count == 0) return wijzigingen?.Count;
            const string sql = """
                MERGE dbo.TeamFaseKeuze WITH (HOLDLOCK) AS k
                USING (SELECT TeamId, Categorie, KalenderRegio FROM OPENJSON(@rijen)
                    WITH (TeamId int, Categorie varchar(1), KalenderRegio varchar(20))) AS w
                ON k.ClubCode=@club AND k.TeamId=w.TeamId AND k.Seizoen=@seizoen
                WHEN MATCHED THEN UPDATE SET
                    CategorieKeuze=CASE WHEN w.Categorie IS NOT NULL THEN 'sportlink' ELSE k.CategorieKeuze END,
                    RegioKeuze=CASE WHEN w.KalenderRegio IS NOT NULL THEN 'sportlink' ELSE k.RegioKeuze END
                WHEN NOT MATCHED THEN INSERT (ClubCode,TeamId,Seizoen,CategorieKeuze,RegioKeuze)
                    VALUES (@club,w.TeamId,@seizoen,CASE WHEN w.Categorie IS NOT NULL THEN 'sportlink' END,
                        CASE WHEN w.KalenderRegio IS NOT NULL THEN 'sportlink' END);
                """;
            using var cmd = new SqlCommand(sql, conn, tx);
            cmd.Parameters.Add("@club", SqlDbType.NVarChar, 20).Value = club;
            cmd.Parameters.Add("@seizoen", SqlDbType.NVarChar, 9).Value = aanvraag.Seizoen;
            cmd.Parameters.Add("@rijen", SqlDbType.NVarChar, -1).Value = JsonSerializer.Serialize(wijzigingen);
            await cmd.ExecuteNonQueryAsync();
            await tx.CommitAsync();
            return wijzigingen.Count;
        }
        catch (SqlException ex) when (ex.Number is 1205 or 3960)
        {
            return null;
        }
    }
}
