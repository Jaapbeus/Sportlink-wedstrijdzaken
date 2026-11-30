using Microsoft.Extensions.Logging;

namespace FunctionApp.Tests.Sync;

/// <summary>
/// Vangt per logregel het niveau, de ruwe structured-logging-velden (naam → waarde) en het
/// exception-object op (#2005). Anders dan <c>RecordingLogger</c> (dat alles tot tekst platslaat)
/// kan een test hiermee eisen dat een veld een bepaalde waarde heeft én dat er géén exception aan
/// de logregel hangt. Eén bronbestand voor beide tiers: <c>FunctionApp.Postgres.Tests</c> linkt dit
/// bestand (zie het <c>Compile Link</c>-patroon in die csproj).
/// </summary>
internal sealed class VeldenLogger : ILogger
{
    public List<(LogLevel Level, Dictionary<string, string?> Velden, Exception? Exception)> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var velden = new Dictionary<string, string?>();
        if (state is IEnumerable<KeyValuePair<string, object?>> paren)
            foreach (var (naam, waarde) in paren) velden[naam] = waarde?.ToString();
        Entries.Add((logLevel, velden, exception));
    }
}
