using Database.Postgres.Tests;
using FunctionApp.Postgres.Sync;
using Npgsql;
using Planner.Shared.Sync;
using Xunit;

namespace FunctionApp.Postgres.Tests;

public class TeamFaseSyncRepositoryTests
{
    private const string Club = "ZFASE2063";

    [PostgresFact]
    public async Task BronVerwerking_IsClubEnPouleGebonden_RetryEnCorrectieZijnAtomair()
    {
        try
        {
            await using var conn = await TeamRoosterTestData.OpenSchoonAsync(Club);
            var leeg = await TeamFaseSyncRepository.LeesAsync(conn, Club, TeamRoosterTestData.Za1);
            Assert.Empty(leeg.Bronnen);
            Assert.Empty(leeg.Vorige);
            Assert.Empty(leeg.Cache);
            var teamId = await TeamRoosterTestData.TeamAsync(conn, Club, Club + " JO13-1");
            await VulBronAsync(conn);
            var nu = DateTimeOffset.UtcNow;
            var (bronnen, vorige, cache) = await TeamFaseSyncRepository.LeesAsync(conn, Club, TeamRoosterTestData.Za1);
            var bron = Assert.Single(bronnen).Bron;
            Assert.Equal(teamId, bron.TeamId);
            Assert.Equal(("B", "B", 62063L, 31001L), (bron.CategorieMin, bron.CategorieMax, bron.Wedstrijdcode, bron.Wedstrijdnummer));
            var eerste = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, vorige, cache, null, nu);
            await TeamFaseSyncRepository.BewaarAsync(conn, Club, eerste, nu);
            await Assert.ThrowsAsync<InvalidOperationException>(() => TeamFaseSyncRepository.BewaarAsync(conn, Club, eerste, nu));

            (bronnen, vorige, cache) = await TeamFaseSyncRepository.LeesAsync(conn, Club, TeamRoosterTestData.Za1);
            var herhaling = await TeamFaseSynchronisatie.VerwerkAsync(bronnen, vorige, cache, null, nu.AddDays(1));
            Assert.Empty(herhaling.Indelingen);
            var wijziging = bronnen.Select(r => r with { Bron = r.Bron with { Klasse = "Hoofdklasse", CategorieMin = "A", CategorieMax = "A" } }).ToList();
            var correctie = await TeamFaseSynchronisatie.VerwerkAsync(wijziging, vorige, cache, null, nu.AddDays(2));
            await TeamFaseSyncRepository.BewaarAsync(conn, Club, correctie, nu.AddDays(2));
            var uitkomst = await TeamRoosterTestData.ScalarAsync<string>(conn, """
                SELECT string_agg(concat(categorie,':',versie,':',CASE WHEN geldigtotutc IS NULL THEN 'open' ELSE 'dicht' END),',' ORDER BY versie)
                FROM public.teamfaseindeling WHERE clubcode=@club
                """, ("club", Club));
            Assert.Equal("B:1:dicht,A:2:open", uitkomst);
        }
        finally { TeamRoosterTestData.RuimOp(Club); }
    }

    [PostgresFact]
    public async Task Teamoverdracht_BewaartKeuzesEnWeigertEenBotsendeRegio()
    {
        try
        {
            await using var conn = await TeamRoosterTestData.OpenSchoonAsync(Club);
            var van = await TeamRoosterTestData.TeamAsync(conn, Club, Club + " JO13-1", categorie: "B");
            var naar = await TeamRoosterTestData.TeamAsync(conn, Club, Club + " JO13-2");
            await TeamRoosterTestData.ExecAsync(conn, """
                INSERT INTO public.teamfaseindeling (clubcode,teamid,seizoen,deelnamesleutel,versie,teamcode,categoriebron,regiobron,definitief,geldigvanafutc,signatuur)
                    VALUES (@club,@van,'2098/2099','deelname',1,5,'onbekend','onbekend',true,now(),'eerste');
                INSERT INTO public.teamfasekeuze (clubcode,teamid,seizoen,categoriekeuze,handmatigecategorie)
                    VALUES (@club,@van,'2098/2099','handmatig','B');
                INSERT INTO public.teamkalenderregio (clubcode,teamid,seizoen,regio)
                    VALUES (@club,@van,'2098/2099','Oost'),(@club,@naar,'2098/2099','West');
                """, ("club", Club), ("van", van), ("naar", naar));
            await using (var tx = await conn.BeginTransactionAsync())
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => TeamFaseSyncRepository.VerplaatsTeamAsync(conn, tx, Club, van, naar));
                await tx.RollbackAsync();
            }
            Assert.Equal(van, await TeamRoosterTestData.ScalarAsync<int>(conn, "SELECT teamid FROM public.teamfasekeuze WHERE clubcode=@club", ("club", Club)));
            await TeamRoosterTestData.ExecAsync(conn, "DELETE FROM public.teamkalenderregio WHERE teamid=@naar", ("naar", naar));
            await TeamRoosterTestData.ExecAsync(conn, """
                INSERT INTO public.teamfasekeuze (clubcode,teamid,seizoen,regiokeuze)
                    VALUES (@club,@naar,'2098/2099','sportlink')
                """, ("club", Club), ("naar", naar));
            await using (var tx = await conn.BeginTransactionAsync())
            {
                await Assert.ThrowsAsync<InvalidOperationException>(() => TeamFaseSyncRepository.VerplaatsTeamAsync(conn, tx, Club, van, naar));
                await tx.RollbackAsync();
            }
            await TeamRoosterTestData.ExecAsync(conn, "DELETE FROM public.teamfasekeuze WHERE teamid=@naar", ("naar", naar));
            await using (var tx = await conn.BeginTransactionAsync())
            {
                await TeamFaseSyncRepository.VerplaatsTeamAsync(conn, tx, Club, van, naar);
                await tx.CommitAsync();
            }
            Assert.Equal(naar, await TeamRoosterTestData.ScalarAsync<int>(conn, "SELECT teamid FROM public.teamfaseindeling WHERE clubcode=@club", ("club", Club)));
            Assert.Equal(naar, await TeamRoosterTestData.ScalarAsync<int>(conn, "SELECT teamid FROM public.teamfasekeuze WHERE clubcode=@club", ("club", Club)));
            Assert.Equal(naar, await TeamRoosterTestData.ScalarAsync<int>(conn, "SELECT teamid FROM public.teamkalenderregio WHERE clubcode=@club", ("club", Club)));
        }
        finally { TeamRoosterTestData.RuimOp(Club); }
    }

    private static Task VulBronAsync(NpgsqlConnection conn) => TeamRoosterTestData.ExecAsync(conn, """
        UPDATE his.teams SET teamsoort='bond',competitiesoort='regulier',kalespelsoort='VE',
            teamcode=512063,poulecode=512064,competitienaam='0210 Onder 13 (2e fase)',klasse='1e klasse',poule='5'
        WHERE clubcode=@club;
        INSERT INTO his.matchdetails(clubcode,interncode,wedstrijdcode,matchdate,poulecode,thuisteamid,uitteamid,categorie,
                wedstrijdtype,mta_inserted,mta_modified)
        VALUES (@club,62063,31001,'2099-01-10',512064,512063,3,'B','Nederlandse reguliere competitie',now(),now()),
               (@club,62064,31002,'2099-01-10',512065,512063,3,'A','Nederlandse reguliere competitie',now(),now()),
               (@club,62065,31003,'2099-01-10',512064,8,9,'A','Nederlandse reguliere competitie',now(),now()),
               (@club,62066,31004,'2099-01-10',512064,512063,3,'A','Beker',now(),now());
        """, ("club", Club));
}
