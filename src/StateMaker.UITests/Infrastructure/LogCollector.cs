using Microsoft.Extensions.Logging;

namespace StateMaker.UITests.Infrastructure;

// The StateMaker library has types with the same names.
using ILogger = Microsoft.Extensions.Logging.ILogger;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

/// <summary>An entry in the viewer's log. <see cref="Category"/> says which part wrote it.</summary>
public sealed record LogEntry(LogLevel Level, string Category, string Message, Exception? Exception);

/// <summary>
/// Keeps what the viewer of one test logs. It gets what passes the viewer's own level settings,
/// so the same entries as the viewer's console. Every test has its own, so the entries of tests
/// that run at the same time do not mix.
/// </summary>
public sealed class LogCollector : ILoggerProvider
{
    public RecordedEntries<LogEntry> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new Logger(Entries, categoryName);

    // The entries must stay readable after the viewer has stopped.
    public void Dispose()
    {
    }

    private sealed class Logger(RecordedEntries<LogEntry> entries, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            ArgumentNullException.ThrowIfNull(formatter);
            entries.Add(new LogEntry(logLevel, category, formatter(state, exception), exception));
        }
    }
}
