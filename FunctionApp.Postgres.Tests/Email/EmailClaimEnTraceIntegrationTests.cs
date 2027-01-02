using AwesomeAssertions;
using Database.Postgres.Tests;
using FunctionApp.Postgres.Email;
using FunctionApp.Postgres.Tests.Email.TestDoubles;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Planner.Shared.Email;
using Planner.Shared.Email.Trace;
using Xunit;

namespace FunctionApp.Postgres.Tests.Email;

/// <summary>
/// #2107 op een echte Postgres: de exclusieve claim op een bestaande rij en de registratie van een afgevallen
/// bericht met zijn trace in één transactie.
/// </summary>
public class EmailClaimEnTraceIntegrationTests
{
    private const string Club = "testclub-claim";

    private static string Cs => PostgresTestEnvironment.ConnectionStringOrNull
        ?? throw new InvalidOperationException($"{PostgresTestEnvironment.ConnectionStringEnvVar} niet gezet.");

    private static InkomendBericht Bericht(string messageId) => new()
    {
        MessageId = messageId,
        Afzender = "trainer@voorbeeld.nl",
        Onderwerp = "Vraag over zaterdag",
        OntvangstDatum = DateTime.UtcNow,
        Body = "De tekst"
    };

    [PostgresTheory]
    [InlineData("BuitenScope", 0)]
    [InlineData("Fout", 1)]
    public async Task TweeInvocatiesMetDezelfdeStand_PreciesEenGaatDoor(string status, int pogingen)
    {
        await SchoonAsync();
        var messageId = $"claim-{Guid.NewGuid():N}";
        await SqlEmailPersistenceRepository.InsertEmailVerwerkingAsync(Cs, Bericht(messageId), Club);
        await ExecAsync("UPDATE planner.emailverwerking SET status = @status, pogingen = @pogingen WHERE messageid = @id",
            ("status", status), ("pogingen", pogingen), ("id", messageId));
        var graph = new FakeEmailGraphService();
        var beideGelezen = new Ontmoeting(2);

        var uitkomsten = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
            EmailVerwerkingsAfhandeling.BepaalVerwerkingIdAsync(
                messageId,
                new WachtNaLezen(new EmailVerwerkingOpslagAdapter(Cs, Club, Bericht(messageId)), beideGelezen),
                new EmailMailboxAdapter(graph), NullLogger.Instance))));

        uitkomsten.Count(id => id is not null).Should().Be(1);
        var na = await SqlEmailPersistenceRepository.HaalVerwerkingStandOpAsync(Cs, messageId);
        na!.Pogingen.Should().Be(pogingen + 1);
        graph.MarkedAsReadIds.Should().BeEmpty("de verliezer laat de mailbox ongemoeid");
    }

    [PostgresFact]
    public async Task VolledigeTrace_BlijftStaan_AlsHetBerichtNogEensAfvalt()
    {
        await SchoonAsync();
        var messageId = $"trace-{Guid.NewGuid():N}";
        var afgevallen = Afgevallen(messageId);
        await AfgevallenBerichtOpslag.RegistreerAsync(Cs, Club, afgevallen, "1.0.0.0");
        var id = await EmailProcessorFunction.BepaalVerwerkingIdAsync(
            Cs, Club, Bericht(messageId), new FakeEmailGraphService(), NullLogger.Instance);
        id.Should().NotBeNull();
        var volledig = new TraceBuilder()
            .Voeg(TraceCodes.Tak, "Volledige verwerking", "Beschikbaarheid gecontroleerd", ZekerheidsNiveau.Zeker)
            .Bouw();
        await EmailTraceRepository.UpsertAsync(Cs, EmailTraceRecord.Van(id!.Value, Club, "BeschikbaarheidCheck", volledig, "2.0.0.0"));
        await SqlEmailPersistenceRepository.UpdateStatusAsync(Cs, id.Value, EmailStatus.Review, null);

        await AfgevallenBerichtOpslag.RegistreerAsync(Cs, Club, afgevallen, "1.0.0.0");

        (await SqlEmailPersistenceRepository.HaalVerwerkingStandOpAsync(Cs, messageId))!.Status.Should().Be("Review");
        (await ScalarAsync("SELECT appversie FROM planner.emailtrace WHERE verwerkingid = @id", ("id", id.Value)))
            .Should().Be("2.0.0.0");
    }

    [PostgresFact]
    public async Task RijEnTrace_WordenSamenZichtbaar()
    {
        await SchoonAsync();
        var messageId = $"samen-{Guid.NewGuid():N}";
        await using var houder = new NpgsqlConnection(Cs);
        await houder.OpenAsync();
        await using var slot = await houder.BeginTransactionAsync();
        await using (var lockCmd = new NpgsqlCommand("LOCK TABLE planner.emailtrace IN EXCLUSIVE MODE", houder, slot))
            await lockCmd.ExecuteNonQueryAsync();

        var registratie = Task.Run(() => AfgevallenBerichtOpslag.RegistreerAsync(Cs, Club, Afgevallen(messageId), "1.0.0.0"));
        await WachtTotAsync(async () => (long)(await ScalarAsync(
            "SELECT count(*) FROM pg_stat_activity WHERE wait_event_type = 'Lock' AND query LIKE '%INSERT INTO planner.emailtrace%' AND pid <> pg_backend_pid()"))! > 0);

        (await SqlEmailPersistenceRepository.HaalVerwerkingStandOpAsync(Cs, messageId))
            .Should().BeNull("de rij is pas zichtbaar als ook de trace is vastgelegd");

        await slot.RollbackAsync();
        await registratie;
        var stand = await SqlEmailPersistenceRepository.HaalVerwerkingStandOpAsync(Cs, messageId);
        (await ScalarAsync("SELECT count(*)::int FROM planner.emailtrace WHERE verwerkingid = @id", ("id", stand!.VerwerkingId)))
            .Should().Be(1);
    }

    [PostgresFact]
    public async Task TraceMislukt_DeRijBlijftBestaan()
    {
        await SchoonAsync();
        var messageId = $"zondertrace-{Guid.NewGuid():N}";
        await using var houder = new NpgsqlConnection(Cs);
        await houder.OpenAsync();
        await using var slot = await houder.BeginTransactionAsync();
        await using (var lockCmd = new NpgsqlCommand("LOCK TABLE planner.emailtrace IN EXCLUSIVE MODE", houder, slot))
            await lockCmd.ExecuteNonQueryAsync();
        // Alleen de trace-insert wacht op het slot en loopt dan in deze korte lock_timeout.
        var kortGeduld = new NpgsqlConnectionStringBuilder(Cs) { Options = "-c lock_timeout=500" }.ConnectionString;

        var registreer = () => AfgevallenBerichtOpslag.RegistreerAsync(kortGeduld, Club, Afgevallen(messageId), "1.0.0.0");

        await registreer.Should().ThrowAsync<PostgresException>();
        await slot.RollbackAsync();
        var stand = await SqlEmailPersistenceRepository.HaalVerwerkingStandOpAsync(Cs, messageId);
        stand!.Status.Should().Be("BuitenScope");
        (await ScalarAsync("SELECT count(*)::int FROM planner.emailtrace WHERE verwerkingid = @id", ("id", stand.VerwerkingId)))
            .Should().Be(0);
    }

    private static AfgevallenBericht Afgevallen(string messageId)
        => AfgevallenBericht.Van(Bericht(messageId), "c1", "De tekst", AfvalReden.UitgeslotenAdres, null);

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
    {
        await ExecAsync("DELETE FROM planner.emailtrace WHERE clubcode = @club", ("club", Club));
        await ExecAsync("DELETE FROM planner.emailverwerking WHERE clubcode = @club", ("club", Club));
    }

    private static async Task ExecAsync(string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var conn = new NpgsqlConnection(Cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
        foreach (var (naam, waarde) in parameters) cmd.Parameters.AddWithValue(naam, waarde);
        await cmd.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ScalarAsync(string sql, params (string Naam, object Waarde)[] parameters)
    {
        await using var conn = new NpgsqlConnection(Cs);
        await conn.OpenAsync();
        await using var cmd = new NpgsqlCommand(sql, conn);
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
