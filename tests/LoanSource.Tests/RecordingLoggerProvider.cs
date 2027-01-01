using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace LoanSource.Tests;

internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception, string Scopes);

/// <summary>Keeps log entries in memory, using the log levels from the application's settings.</summary>
internal sealed class RecordingLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new RecordingLogger(this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    private sealed class RecordingLogger(RecordingLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => provider._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var scopes = new List<string>();
            provider._scopes.ForEachScope((scope, list) => list.Add($"{scope}"), scopes);
            provider.Entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), exception, string.Join(' ', scopes)));
        }
    }
}
