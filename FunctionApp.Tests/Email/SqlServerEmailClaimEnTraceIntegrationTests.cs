using AwesomeAssertions;
using FunctionApp.Tests.Email.TestDoubles;
using FunctionApp.Tests.Feedback;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;
using SportlinkFunction.Email;

namespace FunctionApp.Tests.Email;

/// <summary>
/// #2107 op een echte SQL Server: de exclusieve claim op een bestaande rij en de registratie van een afgevallen
/// bericht met zijn trace in één transactie. Draait alleen met <c>SQLSERVER_TEST_CONNECTION_STRING</c>.
/// </summary>
public class SqlServerEmailClaimEnTraceIntegrationTests
{
    private const string Club = "ZCLAIM2107";

    private static string Cs => Environment.GetEnvironmentVariable(SqlServerFactAttribute.EnvVar)!;

    private static InkomendBericht Bericht(string messageId) => new()
    {
        MessageId = messageId,
        Afzender = "trainer@voorbeeld.nl",
        Onderwerp = "Vraag over zaterdag",
        OntvangstDatum = DateTime.UtcNow
    };

    [SqlServerFact]
    public async Task TweeInvocatiesMetDezelfdeStand_PreciesEenGaatDoor()
    {
        await SchoonAsync();
        var repository = new SqlEmailPersistenceRepository(Cs);
        var persistence = new EmailPersistenceService(repository, () => Club);

        foreach (var (status, pogingen) in new[] { ("BuitenScope", 0), ("Fout", 1) })
        {
            var messageId = $"claim-{Guid.NewGuid():N}";
            await RijAsync(messageId, status, pogingen);
            var graph = new FakeEmailGraphService();
            var beideGelezen = new Ontmoeting(2);

            var uitkomsten = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
                EmailVerwerkingsAfhandeling.BepaalVerwerkingIdAsync(
                    messageId,
                    new WachtNaLezen(new EmailVerwerkingOpslagAdapter(Bericht(messageId), persistence), beideGelezen),
                    new EmailMailboxAdapter(graph), NullLogger.Instance))));

            uitkomsten.Count(id => id is not null).Should().Be(1, status);
            (await repository.HaalVerwerkingStandOpAsync(messageId))!.Pogingen.Should().Be(pogingen + 1);
            graph.MarkedAsReadIds.Should().BeEmpty("de verliezer laat de mailbox ongemoeid");
        }
    }

    [SqlServerFact]
    public async Task VolledigeTrace_BlijftStaan_AlsHetBerichtNogEensAfvalt()
    {
        await SchoonAsync();
        var repository = new SqlEmailPersistenceRepository(Cs);
        var messageId = $"trace-{Guid.NewGuid():N}";
        var id = (await repository.RegistreerAfgevallenAsync(Afgevallen(messageId), Club, "1.0.0.0"))!.Value;
        (await repository.VerhoogPogingenAsync(id, 0, "BuitenScope")).Should().BeTrue();
        var volledig = new TraceBuilder()
            .Voeg(TraceCodes.Tak, "Volledige verwerking", "Beschikbaarheid gecontroleerd", ZekerheidsNiveau.Zeker)
            .Bouw();
        await using (var conn = await VerbindAsync())
            await EmailTraceRepository.UpsertAsync(
                conn, null, EmailTraceRecord.Van(id, Club, "BeschikbaarheidCheck", volledig, "2.0.0.0"));
        await repository.UpdateStatusAsync(id, EmailStatus.Review, null);

        (await repository.RegistreerAfgevallenAsync(Afgevallen(messageId), Club, "1.0.0.0")).Should().BeNull();

        (await repository.HaalVerwerkingStandOpAsync(messageId))!.Status.Should().Be("Review");
        (await ScalarAsync("SELECT [AppVersie] FROM [planner].[EmailTrace] WHERE [VerwerkingId] = @Id", ("@Id", id)))
            .Should().Be("2.0.0.0");
    }

    [SqlServerFact]
    public async Task RijEnTrace_WordenSamenVastgelegd()
    {
        await SchoonAsync();
        var repository = new SqlEmailPersistenceRepository(Cs);
        var messageId = $"samen-{Guid.NewGuid():N}";
        await using var houder = await VerbindAsync();
        await using var slot = houder.BeginTransaction();
        // Gedeeld tabelslot: lezen mag, invoegen van de trace wacht.
        await using (var lockCmd = new SqlCommand("SELECT COUNT(*) FROM [planner].[EmailTrace] WITH (TABLOCK, HOLDLOCK)", houder, slot))
            await lockCmd.ExecuteScalarAsync();
        var spid = houder.ServerProcessId;

        var registratie = Task.Run(() => repository.RegistreerAfgevallenAsync(Afgevallen(messageId), Club, "1.0.0.0"));
        await WachtTotAsync(async () => (int)(await ScalarAsync(
            "SELECT COUNT(*) FROM sys.dm_exec_requests WHERE [blocking_session_id] = @Spid", ("@Spid", spid)))! > 0);

        const string tel = "SELECT COUNT(*) FROM [planner].[EmailVerwerking] WITH ({0}) WHERE [MessageId] = @Id";
        (await ScalarAsync(string.Format(tel, "NOLOCK"), ("@Id", messageId))).Should().Be(1, "de rij is al geschreven");
        (await ScalarAsync(string.Format(tel, "READCOMMITTEDLOCK, READPAST"), ("@Id", messageId)))
            .Should().Be(0, "maar nog niet vastgelegd zolang de trace wacht");

        await slot.RollbackAsync();
        var id = await registratie;
        (await ScalarAsync("SELECT COUNT(*) FROM [planner].[EmailTrace] WHERE [VerwerkingId] = @Id", ("@Id", id!.Value)))
            .Should().Be(1);
    }

    [SqlServerFact]
    public async Task TraceMislukt_DeRijBlijftBestaan()
    {
        await SchoonAsync();
        var messageId = $"zondertrace-{Guid.NewGuid():N}";
        await using var houder = await VerbindAsync();
        await using var slot = houder.BeginTransaction();
        await using (var lockCmd = new SqlCommand("SELECT COUNT(*) FROM [planner].[EmailTrace] WITH (TABLOCK, HOLDLOCK)", houder, slot))
            await lockCmd.ExecuteScalarAsync();
        // Alleen de trace-insert wacht op het slot en loopt dan in deze korte time-out.
        var repository = new SqlEmailPersistenceRepository(
            new SqlConnectionStringBuilder(Cs) { CommandTimeout = 2 }.ConnectionString);

        var registreer = () => repository.RegistreerAfgevallenAsync(Afgevallen(messageId), Club, "1.0.0.0");

        await registreer.Should().ThrowAsync<SqlException>();
        await slot.RollbackAsync();
        var stand = await repository.HaalVerwerkingStandOpAsync(messageId);
        stand!.Status.Should().Be("BuitenScope");
        (await ScalarAsync("SELECT COUNT(*) FROM [planner].[EmailTrace] WHERE [VerwerkingId] = @Id", ("@Id", stand.VerwerkingId)))
            .Should().Be(0);
    }

    private static AfgevallenBericht Afgevallen(string messageId)
        => AfgevallenBericht.Van(Bericht(messageId), "c1", "De tekst", AfvalReden.UitgeslotenAdres, null);

    private static async Task RijAsync(string messageId, string status, int pogingen)
        => await ScalarAsync(@"
            INSERT INTO [planner].[EmailVerwerking]
                ([MessageId], [Afzender], [Onderwerp], [OntvangstDatum], [VerzoekType], [Status], [ClubCode], [Pogingen])
            VALUES (@Id, 'trainer@voorbeeld.nl', N'Vraag', GETUTCDATE(), 'Onbekend', @Status, @Club, @Pogingen)",
            ("@Id", messageId), ("@Status", status), ("@Club", Club), ("@Pogingen", pogingen));

    private static async Task WachtTotAsync(Func<Task<bool>> klaar)
    {
        for (var poging = 0; poging < 200; poging++)
        {
            if (await klaar()) return;
            await Task.Delay(50);
        }

        throw new TimeoutException("De trace-insert kwam niet in de wachtstand.");
    }

    private static async Task SchoonAsync()
        => await ScalarAsync(@"DELETE FROM [planner].[EmailTrace] WHERE [ClubCode] = @Club;
                               DELETE FROM [planner].[EmailVerwerking] WHERE [ClubCode] = @Club;", ("@Club", Club));

    private static async Task<SqlConnection> VerbindAsync()
    {
        var conn = new SqlConnection(Cs);
        await conn.OpenAsync();
        return conn;
    }

    private static async Task<object?> ScalarAsync(string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var conn = await VerbindAsync();
        await using var cmd = new SqlCommand(sql, conn);
        foreach (var (naam, waarde) in parameters) cmd.Parameters.AddWithValue(naam, waarde);
        return await cmd.ExecuteScalarAsync();
    }

    /// <summary>Laat niemand verder voordat iedereen gelezen heeft.</summary>
    private sealed class Ontmoeting(int deelnemers)
    {
        private readonly TaskCompletionSource _iedereen = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _aangekomen;

        public Task WachtAsync()
        {
            if (Interlocked.Increment(ref _aangekomen) == deelnemers) _iedereen.SetResult();
            return _iedereen.Task.WaitAsync(TimeSpan.FromSeconds(20));
        }
    }

    private sealed class WachtNaLezen(IEmailVerwerkingOpslag echt, Ontmoeting ontmoeting) : IEmailVerwerkingOpslag
    {
        public async Task<EmailVerwerkingStandInfo?> HaalStandOpAsync()
        {
            var stand = await echt.HaalStandOpAsync();
            await ontmoeting.WachtAsync();
            return stand;
        }

        public Task<int> RegistreerNieuweVerwerkingAsync() => echt.RegistreerNieuweVerwerkingAsync();
        public bool IsGelijktijdigeRegistratie(Exception ex) => echt.IsGelijktijdigeRegistratie(ex);
        public Task<bool> VerhoogPogingenAsync(int verwerkingId, int gelezenPogingen, string gelezenStatus)
            => echt.VerhoogPogingenAsync(verwerkingId, gelezenPogingen, gelezenStatus);
        public Task UpdateFoutAsync(int verwerkingId, string foutMelding) => echt.UpdateFoutAsync(verwerkingId, foutMelding);
        public Task ZetOpReviewAsync(int verwerkingId) => echt.ZetOpReviewAsync(verwerkingId);
    }
}
