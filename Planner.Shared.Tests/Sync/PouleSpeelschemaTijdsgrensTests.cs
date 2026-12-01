using AwesomeAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Planner.Shared.Sync;
using Xunit;

namespace Planner.Shared.Tests.Sync;

/// <summary>
/// De tijdsgrens van de poulestap (#2045, Codex-review #2048 ronde 2): loopt de harde wachtgrens eerder af dan de
/// annuleringstimer van het token, dan moet de uitgaande aanroep toch geannuleerd worden. Een nepklok laat de
/// timers in omgekeerde aanmaakvolgorde afgaan, zodat dat geval vast reproduceert.
/// </summary>
public class PouleSpeelschemaTijdsgrensTests
{
    /// <summary>Handmatige klok; timers gaan bij <see cref="Verzet"/> af in omgekeerde aanmaakvolgorde.</summary>
    private sealed class OmgekeerdeKlok : TimeProvider
    {
        private readonly List<Timer> _timers = new();
        private DateTimeOffset _nu = new(2026, 12, 1, 3, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _nu;
        public override long GetTimestamp() => _nu.UtcTicks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(this, callback, state);
            timer.Change(dueTime, period);
            lock (_timers) _timers.Add(timer);
            return timer;
        }

        public void Verzet(TimeSpan duur)
        {
            _nu += duur;
            List<Timer> kopie;
            lock (_timers) kopie = _timers.AsEnumerable().Reverse().ToList();
            foreach (var timer in kopie)
                timer.GaAfAlsVerlopen(_nu);
        }

        private sealed class Timer(OmgekeerdeKlok klok, TimerCallback callback, object? state) : ITimer
        {
            private DateTimeOffset? _moment;

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _moment = dueTime == Timeout.InfiniteTimeSpan ? null : klok._nu + dueTime;
                return true;
            }

            public void GaAfAlsVerlopen(DateTimeOffset nu)
            {
                if (_moment is not { } moment || moment > nu)
                    return;
                _moment = null;
                callback(state);
            }

            public void Dispose() => _moment = null;
            public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
        }
    }

    [Fact]
    public async Task HardeWachtgrensEerst_AnnuleertTochDeUitgaandeAanroep()
    {
        var klok = new OmgekeerdeKlok();
        var budget = new HerhaalBudget(looptijd: TimeSpan.FromSeconds(10), klok: klok);
        var gestart = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);

        var stap = PouleSpeelschemaSync.HaalOpAsync(
            [1],
            (_, ct) =>
            {
                gestart.TrySetResult(ct);
                return new TaskCompletionSource<string>().Task; // hangt en negeert het token
            },
            (_, _) => Task.CompletedTask, NullLogger.Instance, budget, TimeSpan.FromSeconds(1));

        var token = await gestart.Task.WaitAsync(TimeSpan.FromSeconds(5));
        klok.Verzet(TimeSpan.FromSeconds(10)); // beide grenzen (9 s) verstrijken; de wachtgrens gaat als eerste af

        var uitkomst = await stap.WaitAsync(TimeSpan.FromSeconds(5));

        uitkomst.Mislukt.Should().Be(1);
        token.IsCancellationRequested.Should().BeTrue("de uitgaande aanroep mag niet doorlopen tot zijn eigen client-time-out");
    }

    [Fact]
    public async Task HardeWachtgrensEerst_AnnuleertOokDeHttpAanvraagViaHaalTekst()
    {
        // Hetzelfde geval door het echte HTTP-pad: de handler ziet zijn eigen token geannuleerd worden.
        var klok = new OmgekeerdeKlok();
        var budget = new HerhaalBudget(looptijd: TimeSpan.FromSeconds(10), klok: klok);
        var handler = new WachtendeHandler();
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(100) };

        var stap = PouleSpeelschemaSync.HaalOpAsync(
            [1],
            (_, ct) => SportlinkDataserviceHttp.HaalTekstAsync(
                client, "https://data.invalid/poule-indeling", budget, "POULES", NullLogger.Instance, TimeSpan.Zero, ct),
            (_, _) => Task.CompletedTask, NullLogger.Instance, budget, TimeSpan.FromSeconds(1));

        var aanvraagToken = await handler.Gestart.Task.WaitAsync(TimeSpan.FromSeconds(5));
        klok.Verzet(TimeSpan.FromSeconds(10));

        var uitkomst = await stap.WaitAsync(TimeSpan.FromSeconds(5));

        uitkomst.Mislukt.Should().Be(1);
        aanvraagToken.IsCancellationRequested.Should().BeTrue("de HTTP-aanvraag mag niet doorlopen nadat de poule als mislukt telt");
    }

    private sealed class WachtendeHandler : HttpMessageHandler
    {
        public TaskCompletionSource<CancellationToken> Gestart { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Gestart.TrySetResult(ct);
            await Task.Delay(Timeout.Infinite, ct);
            return new HttpResponseMessage();
        }
    }
}
