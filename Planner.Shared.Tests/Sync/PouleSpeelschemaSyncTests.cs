using AwesomeAssertions;
using Microsoft.Extensions.Logging;
using Planner.Shared.Knvb;
using Planner.Shared.Sync;
using Xunit;

namespace Planner.Shared.Tests.Sync;

/// <summary>De kern van het ophalen van het speelschema per seniorenpoule (#2045); alleen verzonnen teams en poulecodes.</summary>
public class PouleSpeelschemaSyncTests
{
    private static string Indeling(int teams, int hoogste)
        => "[" + string.Join(",", Enumerable.Range(1, teams).Select(n => $"{{\"speelnummer\":\"{(n == teams ? hoogste : n)}\"}}")) + "]";

    private sealed class TellendeLogger : ILogger
    {
        public List<(LogLevel Niveau, string Tekst)> Meldingen { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Meldingen.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public void SeniorenPoulecodes_KiestAlleenReguliereSeniorencompetities_EnElkeCodeEenKeer()
    {
        var teams = new[]
        {
            new PouleTeamRij(300, "regulier", "Senioren", "Mannen Zaterdag Standaard", "3e klasse"),
            new PouleTeamRij(300, "regulier", "Senioren", "Mannen Zaterdag Standaard", "3e klasse"),
            new PouleTeamRij(100, "Regulier", "Senioren Vrouwen", "Vrouwen Zaterdag", "2e klasse"),
            new PouleTeamRij(400, "beker", "Senioren", "Beker Mannen", null),
            new PouleTeamRij(500, "regulier", "JO19", "Onder 19", "Hoofdklasse"),
            new PouleTeamRij(600, "regulier", "Senioren", "O23 Divisie", null),
            new PouleTeamRij(700, null, "Senioren", "Mannen", null),
        };

        PouleSpeelschemaSync.SeniorenPoulecodes(teams).Should().Equal(100, 300);
    }

    [Fact]
    public async Task HaalOp_TimeOutVanEenPoule_TeltAlsMislukt_EnDeRestWordtGewoonOpgehaald()
    {
        var bewaard = new Dictionary<long, PouleSamenvatting>();
        var opgevraagd = new List<long>();
        var logger = new TellendeLogger();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1, 2, 3],
            code =>
            {
                opgevraagd.Add(code);
                return code == 2
                    ? throw new TaskCanceledException("time-out van de HTTP-aanroep")
                    : Task.FromResult(Indeling(14, 14));
            },
            (code, samenvatting) => { bewaard[code] = samenvatting; return Task.CompletedTask; }, logger);

        uitkomst.Should().Be(new PouleSyncUitkomst(2, 1));
        opgevraagd.Should().Equal(1, 2, 3);
        bewaard.Keys.Should().BeEquivalentTo(new long[] { 1, 3 });
        logger.Meldingen.Should().ContainSingle(m => m.Niveau == LogLevel.Warning);
    }

    [Fact]
    public void IsMislukteAanroep_TimeOutIsMislukt_EchteAnnuleringNiet()
    {
        PouleSpeelschemaSync.IsMislukteAanroep(new TaskCanceledException()).Should().BeTrue();
        PouleSpeelschemaSync.IsMislukteAanroep(new HttpRequestException()).Should().BeTrue();
        PouleSpeelschemaSync.IsMislukteAanroep(new OperationCanceledException()).Should().BeFalse();
    }

    [Fact]
    public async Task HaalOp_BewaartPerPouleDeSamenvatting()
    {
        var bewaard = new Dictionary<long, PouleSamenvatting>();
        var indelingen = new Dictionary<long, string> { [1] = Indeling(11, 12), [2] = Indeling(14, 14), [3] = Indeling(8, 8), [4] = "[]" };

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1, 2, 3, 4], code => Task.FromResult(indelingen[code]),
            (code, samenvatting) => { bewaard[code] = samenvatting; return Task.CompletedTask; }, new TellendeLogger());

        uitkomst.Should().Be(new PouleSyncUitkomst(4, 0));
        bewaard.Should().HaveCount(4);
        bewaard[1].Speelschema.Should().Be(12);
        bewaard[2].Speelschema.Should().Be(14);
        bewaard[3].Speelschema.Should().BeNull();
        bewaard[3].AantalTeams.Should().Be(8);
        bewaard[4].Should().Be(new PouleSamenvatting(0, null), "een lege respons wist een eerder opgeslagen schema van die poule");
    }

    [Fact]
    public async Task HaalOp_MislukteAanroepOfOnleesbareRespons_BreektNietAfEnBewaartNietsVoorDiePoule()
    {
        var bewaard = new List<long>();
        var log = new TellendeLogger();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [111111, 222222, 333333],
            code => code switch
            {
                111111 => throw new HttpRequestException("verbinding verbroken voor https://geheim.example/?clientId=XYZ"),
                222222 => Task.FromResult("geen json"),
                _ => Task.FromResult(Indeling(12, 12)),
            },
            (code, _) => { bewaard.Add(code); return Task.CompletedTask; }, log);

        uitkomst.Should().Be(new PouleSyncUitkomst(1, 2));
        bewaard.Should().Equal(333333);
        var waarschuwing = log.Meldingen.Single(m => m.Niveau == LogLevel.Warning).Tekst;
        waarschuwing.Should().Contain("2 van 3");
        waarschuwing.Should().NotContain("111111").And.NotContain("222222").And.NotContain("clientId").And.NotContain("geheim");
    }

    [Fact]
    public async Task HaalOp_FoutBijOpslaan_TeltAlsMislukt_EnDeVolgendePouleGaatDoor()
    {
        var bewaard = new List<long>();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1, 2], _ => Task.FromResult(Indeling(14, 14)),
            (code, _) => code == 1 ? throw new InvalidOperationException("opslag stuk") : Task.Run(() => bewaard.Add(code)),
            new TellendeLogger());

        uitkomst.Should().Be(new PouleSyncUitkomst(1, 1));
        bewaard.Should().Equal(2);
    }

    [Fact]
    public async Task HaalOp_ZonderPoules_DoetNietsEnLogtNiets()
    {
        var log = new TellendeLogger();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [], _ => throw new InvalidOperationException("mag niet"), (_, _) => throw new InvalidOperationException("mag niet"), log);

        uitkomst.Should().Be(new PouleSyncUitkomst(0, 0));
        log.Meldingen.Should().BeEmpty();
    }

    [Fact]
    public async Task HaalOp_Annulering_WordtNietOpgeslokt()
    {
        var act = () => PouleSpeelschemaSync.HaalOpAsync(
            [1], _ => throw new OperationCanceledException(), (_, _) => Task.CompletedTask, new TellendeLogger());

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    private static readonly TimeSpan Ruim = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task HaalOp_HangendePouleBijBijnaOpBudget_StoptBinnenDeGrens_EnOverslaatDeRest()
    {
        // Looptijd 2,5 s, reserve 1 s: de eerste aanroep mag hoogstens ~1,5 s duren; daarna is er minder dan
        // MinimaleAanroepduur over, dus worden de andere twee overgeslagen.
        var budget = new HerhaalBudget(looptijd: TimeSpan.FromMilliseconds(2500));
        var log = new TellendeLogger();
        var aanroepen = 0;
        var klok = System.Diagnostics.Stopwatch.StartNew();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [111111, 222222, 333333],
            // negeert het token met opzet: de harde wachtgrens moet het afhandelen
            (_, _) => { aanroepen++; return new TaskCompletionSource<string>().Task; },
            (_, _) => Task.CompletedTask, log, budget, TimeSpan.FromSeconds(1));

        klok.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5));
        aanroepen.Should().Be(1);
        uitkomst.Should().Be(new PouleSyncUitkomst(0, 1, 2));
        var waarschuwingen = log.Meldingen.Where(m => m.Niveau == LogLevel.Warning).Select(m => m.Tekst).ToList();
        waarschuwingen.Should().HaveCount(2);
        waarschuwingen.Should().OnlyContain(t => !t.Contains("111111") && !t.Contains("222222") && !t.Contains("333333"));
    }

    [Fact]
    public async Task HaalOp_TokenWordtGeannuleerdBijDeGrens()
    {
        var budget = new HerhaalBudget(looptijd: TimeSpan.FromMilliseconds(2500));
        CancellationToken gezien = default;

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1],
            async (_, ct) => { gezien = ct; await Task.Delay(Ruim, ct); return "[]"; },
            (_, _) => Task.CompletedTask, new TellendeLogger(), budget, TimeSpan.FromSeconds(1));

        gezien.IsCancellationRequested.Should().BeTrue();
        uitkomst.Should().Be(new PouleSyncUitkomst(0, 1, 0));
    }

    [Fact]
    public async Task HaalOp_GewoneOperationCanceledExceptionBijDeEigenGrens_TeltAlsMislukteEnDeRestGaatDoor()
    {
        // Een aanroep die bij de eigen grens een gewone OperationCanceledException gooit (geen TaskCanceledException),
        // mag niet ontsnappen: de poule telt als mislukt en de stap eindigt zonder fout.
        var budget = new HerhaalBudget(looptijd: TimeSpan.FromMilliseconds(2500));
        var aanroepen = 0;

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1, 2],
            async (poule, ct) =>
            {
                aanroepen++;
                if (poule == 1)
                {
                    using var wacht = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    while (!ct.IsCancellationRequested) await Task.Delay(20, CancellationToken.None);
                    throw new OperationCanceledException(ct);
                }
                return "[]";
            },
            (_, _) => Task.CompletedTask, new TellendeLogger(), budget, TimeSpan.FromSeconds(1));

        aanroepen.Should().Be(1, "na de begrensde eerste aanroep is er te weinig looptijd voor de tweede");
        uitkomst.Should().Be(new PouleSyncUitkomst(0, 1, 1));
    }

    [Fact]
    public async Task HaalOp_BudgetAlOnderDeReserve_DoetGeenEnkeleAanroep()
    {
        var budget = new HerhaalBudget(looptijd: TimeSpan.FromSeconds(30));
        var log = new TellendeLogger();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1, 2, 3], (_, _) => throw new InvalidOperationException("mag niet"),
            (_, _) => throw new InvalidOperationException("mag niet"), log, budget, TimeSpan.FromSeconds(60));

        uitkomst.Should().Be(new PouleSyncUitkomst(0, 0, 3));
        log.Meldingen.Should().ContainSingle(m => m.Niveau == LogLevel.Warning).Which.Tekst.Should().Contain("3 van 3");
    }

    [Fact]
    public async Task HaalOp_RuimBudget_GedraagtZichAlsZonderBudget()
    {
        var bewaard = new List<long>();

        var uitkomst = await PouleSpeelschemaSync.HaalOpAsync(
            [1, 2], (code, _) => code == 1 ? throw new HttpRequestException("storing") : Task.FromResult(Indeling(14, 14)),
            (code, _) => { bewaard.Add(code); return Task.CompletedTask; }, new TellendeLogger(), new HerhaalBudget());

        uitkomst.Should().Be(new PouleSyncUitkomst(1, 1, 0));
        bewaard.Should().Equal(2);
    }

    [Fact]
    public async Task HaalTekst_HangendeEersteAanroepMetBegrensdToken_StoptBinnenDeGrens()
    {
        using var client = new HttpClient(new HangendeHandler()) { Timeout = TimeSpan.FromSeconds(100) };
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        var klok = System.Diagnostics.Stopwatch.StartNew();

        var act = () => SportlinkDataserviceHttp.HaalTekstAsync(
            client, "https://data.invalid/poule-indeling", new HerhaalBudget(), "POULES", new TellendeLogger(),
            TimeSpan.Zero, cts.Token);

        await act.Should().ThrowAsync<TaskCanceledException>();
        klok.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5), "de eerste poging volgt het token, niet de HttpClient-time-out van 100 s");
        PouleSpeelschemaSync.IsMislukteAanroep(new TaskCanceledException()).Should().BeTrue();
    }

    private sealed class HangendeHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        }
    }
}
