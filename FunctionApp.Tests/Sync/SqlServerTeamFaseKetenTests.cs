using FunctionApp.Tests.Feedback;
using FunctionApp.Tests.Planner;
using SportlinkFunction;
using SportlinkFunction.Admin;
using SportlinkFunction.Planner;
using Xunit;

namespace FunctionApp.Tests.Sync;

public class SqlServerTeamFaseKetenTests
{
    [SqlServerFact]
    public async Task Teamfasen_DoorlopenSyncEnBeideLeesEndpoints()
    {
        await using var db = await TeamRoosterSqlOmgeving.OpenAsync(metWedstrijden: false);
        using var test = new TeamFaseKetenFixtureTests(TeamRoosterSqlOmgeving.Club + " JO13-1",
            TeamRoosterSqlOmgeving.Accommodatie);
        try
        {
            await db.ExecAsync("""
                IF NOT EXISTS (SELECT 1 FROM dbo.ClubSeason WHERE ClubCode=@club AND Name=@naam)
                    INSERT INTO dbo.ClubSeason (ClubCode,Name,DateFrom,DateUntil) VALUES (@club,@naam,@van,@tot)
                """, ("@naam", test.Seizoen.Naam), ("@van", test.Seizoen.Van.ToDateTime(TimeOnly.MinValue)),
                ("@tot", test.Seizoen.Tot.ToDateTime(TimeOnly.MinValue)));
            await test.ControleerAsync((url, client, log) => SportlinkSyncPipeline.RunSyncAsync(0, 0,
                    url, "clientId=fixture-test", log, teamFaseClubClient: client),
                AdminTeamKenmerkenFunction.KalenderOverzicht, PlannerFunction.GetTeamSchedule);
        }
        finally
        {
            await db.ExecAsync("""
                DELETE FROM dbo.TeamFaseIndeling WHERE ClubCode=@club;
                DELETE FROM dbo.TeamFaseDistrictCache WHERE ClubCode=@club;
                """);
        }
    }
}
