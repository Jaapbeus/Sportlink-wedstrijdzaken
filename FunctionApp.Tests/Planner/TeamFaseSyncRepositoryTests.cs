using FunctionApp.Tests.Feedback;
using Microsoft.Data.SqlClient;
using Planner.Shared.Sync;
using SportlinkFunction;
using Xunit;

namespace FunctionApp.Tests.Planner;

public class TeamFaseSyncRepositoryTests
{
    [SqlServerFact]
    public async Task HerhaaldeGedateerdeIndeling_SchrijftEenmaal_EnBewaartCorrecties()
    {
        await using var omgeving = await TeamRoosterSqlOmgeving.OpenAsync(false);
        var club = TeamRoosterSqlOmgeving.Club;
        await using var conn = new SqlConnection(TeamRoosterSqlOmgeving.ConnectionString);
        await conn.OpenAsync();
        var vandaag = new DateOnly(2026, 12, 1);
        var leeg = await TeamFaseSyncRepository.LeesAsync(conn, club, vandaag);
        Assert.Empty(leeg.Bronnen);
        Assert.Empty(leeg.Vorige);
        Assert.Empty(leeg.Cache);
        await omgeving.ExecAsync("""
            UPDATE his.teams SET teamsoort='bond',competitiesoort='regulier',kalespelsoort='VE',
                teamcode=512063,poulecode=512064,competitienaam='0210 Onder 13 (2e fase)',klasse='1e klasse',poule='5'
            WHERE clubcode=@club AND teamnaam=@naam;
            INSERT INTO his.matchdetails(bk_interncode,clubcode,interncode,wedstrijdcode,matchdate,poulecode,thuisteamid,categorie,wedstrijdtype)
            VALUES (62063,@club,62063,31001,'20261101',512064,512063,'B','Nederlandse reguliere competitie'),
                   (62064,@club,62064,31002,'20261101',512065,512063,'A','Nederlandse reguliere competitie');
            """, ("@naam", TeamRoosterSqlOmgeving.Team1));
        var nu = DateTimeOffset.UtcNow;
        try
        {
            var (bronnen, vorige, cache) = await TeamFaseSyncRepository.LeesAsync(conn, club, vandaag);
            var bron = Assert.Single(bronnen).Bron;
            Assert.Equal(("B", "B", 62063L, 31001L), (bron.CategorieMin, bron.CategorieMax, bron.Wedstrijdcode, bron.Wedstrijdnummer));
            var eerste = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, vorige, cache, null, nu);
            await TeamFaseSyncRepository.BewaarAsync(conn, club, eerste, nu);
            await Assert.ThrowsAsync<InvalidOperationException>(() => TeamFaseSyncRepository.BewaarAsync(conn, club, eerste, nu));
            (bronnen, vorige, cache) = await TeamFaseSyncRepository.LeesAsync(conn, club, vandaag);
            Assert.Empty((await TeamFaseSynchronisatie.VerwerkAsync(bronnen, vorige, cache, null, nu.AddDays(1))).Indelingen);
            var wijziging = bronnen.Select(r => r with { Bron = r.Bron with { Klasse = "Hoofdklasse", CategorieMax = "A", CategorieMin = "A" } }).ToList();
            var correctie = await TeamFaseSynchronisatie.VerwerkAsync(wijziging, vorige, cache, null, nu.AddDays(2));
            await TeamFaseSyncRepository.BewaarAsync(conn, club, correctie, nu.AddDays(2));
            Assert.Equal(2, Convert.ToInt32(await omgeving.ScalarAsync("SELECT count(*) FROM dbo.TeamFaseIndeling WHERE clubcode=@club")));
            Assert.Equal("A", await omgeving.ScalarAsync("SELECT categorie FROM dbo.TeamFaseIndeling WHERE clubcode=@club AND geldigtotutc IS NULL"));
        }
        finally { await omgeving.ExecAsync("DELETE FROM his.matchdetails WHERE clubcode=@club AND interncode IN (62063,62064)"); }
    }

    [SqlServerFact]
    public async Task Teamoverdracht_WeigertConflicterendeKeuze_EnBehoudtSeizoen()
    {
        await using var omgeving = await TeamRoosterSqlOmgeving.OpenAsync(false);
        var club = TeamRoosterSqlOmgeving.Club;
        var van = omgeving.TeamId1;
        var naar = omgeving.TeamId2;
        await omgeving.ExecAsync("""
            INSERT INTO dbo.TeamFaseIndeling (ClubCode,TeamId,Seizoen,DeelnameSleutel,Versie,TeamCode,CategorieBron,RegioBron,Definitief,GeldigVanafUtc,Signatuur)
                VALUES (@club,@van,'2026/2027','deelname',1,5,'onbekend','onbekend',1,SYSUTCDATETIME(),'eerste');
            INSERT INTO dbo.TeamFaseKeuze (ClubCode,TeamId,Seizoen,RegioKeuze)
                VALUES (@club,@van,'2026/2027','clubstandaard'),(@club,@naar,'2026/2027','sportlink')
            """, ("@van", van), ("@naar", naar));
        await using var conn = new SqlConnection(TeamRoosterSqlOmgeving.ConnectionString);
        await conn.OpenAsync();
        await using (var tx = (SqlTransaction)await conn.BeginTransactionAsync())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => TeamFaseSyncRepository.VerplaatsTeamAsync(conn, tx, club, van, naar));
            await tx.RollbackAsync();
        }
        Assert.Equal(2, Convert.ToInt32(await omgeving.ScalarAsync("SELECT count(*) FROM dbo.TeamFaseKeuze WHERE ClubCode=@club")));
        await omgeving.ExecAsync("DELETE FROM dbo.TeamFaseKeuze WHERE ClubCode=@club AND TeamId=@naar", ("@naar", naar));
        await omgeving.ExecAsync("""
            INSERT INTO dbo.TeamKalenderRegio (ClubCode,TeamId,Seizoen,Regio) VALUES (@club,@naar,'2026/2027','Oost')
            """, ("@naar", naar));
        await using (var tx = (SqlTransaction)await conn.BeginTransactionAsync())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => TeamFaseSyncRepository.VerplaatsTeamAsync(conn, tx, club, van, naar));
            await tx.RollbackAsync();
        }
        await omgeving.ExecAsync("DELETE FROM dbo.TeamKalenderRegio WHERE ClubCode=@club AND TeamId=@naar", ("@naar", naar));
        await using (var tx = (SqlTransaction)await conn.BeginTransactionAsync())
        {
            await TeamFaseSyncRepository.VerplaatsTeamAsync(conn, tx, club, van, naar);
            await tx.CommitAsync();
        }
        Assert.Equal(naar, Convert.ToInt32(await omgeving.ScalarAsync("SELECT TeamId FROM dbo.TeamFaseIndeling WHERE ClubCode=@club")));
        Assert.Equal(naar, Convert.ToInt32(await omgeving.ScalarAsync("SELECT TeamId FROM dbo.TeamFaseKeuze WHERE ClubCode=@club")));
    }
}
