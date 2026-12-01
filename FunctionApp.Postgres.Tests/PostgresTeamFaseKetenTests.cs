using Database.Postgres.Tests;
using FunctionApp.Postgres.Admin;
using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Sync;
using FunctionApp.Tests.Sync;
using Xunit;

namespace FunctionApp.Postgres.Tests;

public class PostgresTeamFaseKetenTests
{
    [PostgresFact]
    public async Task Teamfasen_DoorlopenSyncEnBeideLeesEndpoints()
    {
        const string club = "tc-fase2063";
        await using var conn = await TeamRoosterTestData.OpenSchoonAsync(club);
        using var test = new TeamFaseKetenFixtureTests(club + " JO13-1", TeamRoosterTestData.Accommodatie);
        try
        {
            await TeamRoosterTestData.ExecAsync(conn, """
                INSERT INTO public.clubseason (clubcode,name,datefrom,dateuntil) VALUES (@club,@naam,@van,@tot)
                ON CONFLICT (clubcode,name) DO NOTHING
                """, ("club", club), ("naam", test.Seizoen.Naam), ("van", test.Seizoen.Van), ("tot", test.Seizoen.Tot));
            await test.ControleerAsync((url, client, log) => PostgresSyncPipeline.RunSyncAsync(0, 0,
                    url, "clientId=fixture-test", club, TeamRoosterTestData.ConnectionString, log, teamFaseClubClient: client),
                AdminTeamKenmerkenFunction.KalenderOverzicht, PlannerFunction.GetTeamSchedule);
        }
        finally
        {
            await TeamRoosterTestData.ExecAsync(conn, """
                DELETE FROM public.teamfaseindeling WHERE clubcode=@club;
                DELETE FROM public.teamfasedistrictcache WHERE clubcode=@club;
                """, ("club", club));
            TeamRoosterTestData.RuimOp(club);
        }
    }
}
