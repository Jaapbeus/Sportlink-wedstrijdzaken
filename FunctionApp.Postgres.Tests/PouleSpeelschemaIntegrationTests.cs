using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Planner;
using FunctionApp.Postgres.Planner.Repositories;
using FunctionApp.Postgres.Sync;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Planner.Endpoints.Teamrooster;
using Planner.Shared.Knvb;
using Planner.Shared.Sync;
using Xunit;
using static FunctionApp.Postgres.Tests.TeamRoosterTestData;

namespace FunctionApp.Postgres.Tests;

/// <summary>
/// Speelschema per poule op de Postgres-tier (#2045) tegen een echte Postgres: de opslag per club en poulecode, het
/// opzoeken voor het team via de reguliere poule en de sync-stap met een vervangen HTTP-aanroep. Alleen verzonnen
/// teams en poulecodes (9xxx); zie <see cref="TeamRoosterPoortIntegrationTests"/> voor de containeropzet.
/// </summary>
public class PouleSpeelschemaIntegrationTests : IDisposable
{
    private const string Club = "tc-poulespeelschema";
    private const string Andere = "tc-poulevreemd";
    private const string Team = "tc-poulespeelschema 1";

    private static int _teller = 9800;

    public void Dispose() => RuimOp(Club, Andere);

    private static PostgresTeamRoosterPoort Poort() => new(ConnectionString, Club, NullLogger.Instance);

    /// <summary>Een teamrij in <c>his.teams</c> zoals Sportlink hem levert; null = leeg.</summary>
    private static async Task HisTeamAsync(
        NpgsqlConnection conn, string club, string naam, long poulecode, string? soort = "regulier",
        string? leeftijd = "Senioren", string? competitie = "Mannen Zaterdag Standaard", string? klasse = "3e klasse")
    {
        var code = Interlocked.Increment(ref _teller);
        await ExecAsync(conn, "DELETE FROM his.teams WHERE teamcode = @code", ("code", code));
        await ExecAsync(conn, @"
            INSERT INTO his.teams (teamcode, lokaleteamcode, poulecode, teamnaam, competitienaam, klasse, competitiesoort,
                                   leeftijdscategorie, clubcode, mta_inserted, mta_modified)
            VALUES (@code, @code, @poule, @naam, @competitie, @klasse, @soort, @leeftijd, @club, NOW(), NOW())",
            ("code", code), ("poule", poulecode), ("naam", naam), ("competitie", (object?)competitie ?? DBNull.Value),
            ("klasse", (object?)klasse ?? DBNull.Value), ("soort", (object?)soort ?? DBNull.Value),
            ("leeftijd", (object?)leeftijd ?? DBNull.Value), ("club", club));
    }

    private static async Task<RoosterTeam> SeniorenTeamAsync(NpgsqlConnection conn)
    {
        var id = await TeamAsync(conn, Club, Team, "Senioren");
        await ExecAsync(conn, "DELETE FROM his.teams WHERE clubcode = @club AND teamnaam = @naam", ("club", Club), ("naam", Team));
        return new RoosterTeam(id, Team, "Senioren", null);
    }

    [PostgresFact]
    public async Task KalenderGrid_KoppeltGevalideerdeAliasEnSchemaUitsluitendBinnenDeGekozenClub()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await using var vreemdeConn = await OpenSchoonAsync(Andere);
        var team = await SeniorenTeamAsync(conn);
        await ExecAsync(conn, """
            INSERT INTO public.teamaliassen (clubcode, teamid, ruwetekst, ruwetekstgenormaliseerd, bron, status)
            VALUES (@club, @id, 'Kalender 6', 'KALENDER 6', 'Sync', 'validated'),
                   (@club, @id, 'Kalender 2', 'KALENDER 2', 'Sync', 'pending')
            """, ("club", Club), ("id", team.TeamId));
        await HisTeamAsync(conn, Club, "Kalender 6", 9921);
        await HisTeamAsync(conn, Club, "Kalender 2", 9922);
        await HisTeamAsync(conn, Andere, "Kalender 6", 9923);
        await HisTeamAsync(conn, Club, Team, 9924);
        await ExecAsync(conn, "UPDATE his.teams SET mta_deleted = NOW() WHERE clubcode = @club AND poulecode = 9924", ("club", Club));
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Andere, 9921, new PouleSamenvatting(14, 14));

        var eigen = await TeamRoosterRepository.LeesKalenderGridPoulesAsync(ConnectionString, Club);

        var poule = eigen.Should().ContainSingle().Which;
        poule.TeamId.Should().Be(team.TeamId);
        poule.Poulecode.Should().Be(9921L);
        poule.Speelschema.Should().BeNull("het bekende schema bij dezelfde poulecode hoort bij de andere club");
    }

    [PostgresFact]
    public async Task KalenderGrid_VerbindtDatumsMetHetBijbehorendeSeizoenDeRegioEnHetSpoor()
    {
        var seizoen = await TeamRoosterRepository.LeesKalenderGridDagenAsync(ConnectionString, "2026/2027");
        var datum = new DateOnly(2026, 12, 19);
        var dag = seizoen.Where(r => r.Spoor == "senioren-b-schema12" && r.Datum == datum);
        dag.Select(r => (r.Regio, r.Status, r.Dagtype)).Should().BeEquivalentTo(
            [("West", "gecontroleerd", "Vrij"), ("Oost", "gecontroleerd", "InhaalOfBeker")]);

        var later = await TeamRoosterRepository.LeesKalenderGridDagenAsync(ConnectionString, "2027/2028");
        var start = later.Single(r => r.Regio == "West" && r.Spoor == "pupillen");
        start.Startdatum.Should().Be(new DateOnly(2027, 9, 4));
        start.Datum.Should().BeNull("bij alleen een startdatum blijft de kolom beschikbaar zonder speeldagen");
    }

    [PostgresFact]
    public async Task Speelschema_VanDeReguliereRijVanHetTeam_WordtTerugGegeven()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var team = await SeniorenTeamAsync(conn);
        await HisTeamAsync(conn, Club, Team, 9901);
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9901, new PouleSamenvatting(11, 12));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().Be(12);
    }

    [PostgresFact]
    public async Task Speelschema_PouleNogNietOpgehaaldOfZonderBekendSchema_GeeftNull()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var team = await SeniorenTeamAsync(conn);
        await HisTeamAsync(conn, Club, Team, 9902);

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("nog niet opgehaald");

        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9902, new PouleSamenvatting(8, 8));
        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("een poule van 8 heeft geen schemaspoor");
    }

    [PostgresFact]
    public async Task Speelschema_TeamInNieuwePoule_ErftNooitDeOudeWaarde()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var team = await SeniorenTeamAsync(conn);
        await HisTeamAsync(conn, Club, Team, 9903);
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9903, new PouleSamenvatting(14, 14));
        (await Poort().HaalSpeelschemaOpAsync(team)).Should().Be(14);

        await ExecAsync(conn, "UPDATE his.teams SET poulecode = 9904 WHERE clubcode = @club AND teamnaam = @naam", ("club", Club), ("naam", Team));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("poule 9904 is nog niet opgehaald; 9903 hoort bij een andere poule");
    }

    [PostgresFact]
    public async Task Speelschema_MeerdereReguliereSoortenOfPoules_KiestNiets()
    {
        await using var conn = await OpenSchoonAsync(Club);
        var team = await SeniorenTeamAsync(conn);
        await HisTeamAsync(conn, Club, Team, 9905);
        await HisTeamAsync(conn, Club, Team, 9906);
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9905, new PouleSamenvatting(12, 12));
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9906, new PouleSamenvatting(12, 12));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull("twee reguliere poules: nooit raden");
    }

    [PostgresFact]
    public async Task Speelschema_BekerrijOfRijVanEenAndereClub_TeltNietMee()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await OpenSchoonAsync(Andere);
        var team = await SeniorenTeamAsync(conn);
        await HisTeamAsync(conn, Club, Team, 9907, soort: "beker");
        await HisTeamAsync(conn, Andere, Team, 9908);
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9907, new PouleSamenvatting(12, 12));
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Andere, 9908, new PouleSamenvatting(12, 12));

        (await Poort().HaalSpeelschemaOpAsync(team)).Should().BeNull();
    }

    [PostgresFact]
    public async Task Bewaar_BestaandePoule_WerktBijEnWistHetSchemaBijEenLegeRespons()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9909, new PouleSamenvatting(12, 12));
        await PouleSpeelschemaRepository.BewaarAsync(ConnectionString, Club, 9909, new PouleSamenvatting(0, null));

        var rij = await ScalarAsync<long>(conn, "SELECT COUNT(*) FROM public.poulespeelschema WHERE clubcode = @club AND poulecode = 9909 AND speelschema IS NULL AND aantalteams = 0", ("club", Club));
        rij.Should().Be(1);
        var opgehaald = await ScalarAsync<DateTime>(conn, "SELECT (opgehaaldop AT TIME ZONE 'UTC') FROM public.poulespeelschema WHERE clubcode = @club AND poulecode = 9909", ("club", Club));
        opgehaald.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(5), "opgehaald-op is UTC");
    }

    [PostgresFact]
    public async Task Tabel_HeeftRowLevelSecurityZonderPolicies()
    {
        await using var conn = await OpenSchoonAsync(Club);

        (await ScalarAsync<bool>(conn, "SELECT relrowsecurity FROM pg_class WHERE oid = 'public.poulespeelschema'::regclass")).Should().BeTrue();
        (await ScalarAsync<long>(conn, "SELECT COUNT(*) FROM pg_policies WHERE schemaname = 'public' AND tablename = 'poulespeelschema'")).Should().Be(0);
    }

    [PostgresFact]
    public async Task SyncStap_HaaltAlleenSeniorenpoulesOp_EnEenMislukteAanroepBreektNietAf()
    {
        await using var conn = await OpenSchoonAsync(Club);
        await HisTeamAsync(conn, Club, "tc-poulespeelschema 1", 9911);
        await HisTeamAsync(conn, Club, "tc-poulespeelschema 2", 9912);
        await HisTeamAsync(conn, Club, "tc-poulespeelschema 3", 9913);
        await HisTeamAsync(conn, Club, "tc-poulespeelschema JO19-1", 9914, leeftijd: "JO19", competitie: "Onder 19", klasse: "Hoofdklasse");
        await HisTeamAsync(conn, Club, "tc-poulespeelschema 1", 9915, soort: "beker");
        var gevraagd = new List<long>();

        var uitkomst = await PostgresSyncPipeline.HaalPouleSpeelschemasOpAsync(
            ConnectionString, "https://data.invalid", "clientId=test", Club, new HerhaalBudget(), NullLogger.Instance,
            code =>
            {
                gevraagd.Add(code);
                return code == 9912 ? throw new HttpRequestException("storing") : Task.FromResult(
                    code == 9911 ? "[{\"speelnummer\":\"11\"},{\"speelnummer\":\"12\"}]" : "[{\"speelnummer\":14}]");
            });

        gevraagd.Should().Equal(9911, 9912, 9913);
        uitkomst.Should().Be(new PouleSyncUitkomst(2, 1));
        (await ScalarAsync<long>(conn, "SELECT COUNT(*) FROM public.poulespeelschema WHERE clubcode = @club", ("club", Club))).Should().Be(2);
        (await ScalarAsync<short>(conn, "SELECT speelschema FROM public.poulespeelschema WHERE clubcode = @club AND poulecode = 9911", ("club", Club))).Should().Be(12);
        (await ScalarAsync<short>(conn, "SELECT speelschema FROM public.poulespeelschema WHERE clubcode = @club AND poulecode = 9913", ("club", Club))).Should().Be(14);
    }

    [PostgresFact]
    public async Task SyncStap_TabelOntbreektOfDatabaseFout_GooitNiet()
    {
        var uitkomst = await PostgresSyncPipeline.HaalPouleSpeelschemasOpAsync(
            "Host=127.0.0.1;Port=1;Username=x;Password=x;Database=x;Timeout=1", "https://data.invalid", "clientId=test", Club,
            new HerhaalBudget(), NullLogger.Instance, _ => throw new InvalidOperationException("mag niet"));

        uitkomst.Should().Be(new PouleSyncUitkomst(0, 0));
    }
}
