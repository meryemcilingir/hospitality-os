using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace HospitalityOS.BuildingBlocks.Tests.Dispatching;

/// <summary>Captures log entries with their scope values.</summary>
internal sealed class TestLoggerProvider : ILoggerProvider, ISupportExternalScope
{
    private IExternalScopeProvider _scopes = new LoggerExternalScopeProvider();

    public ConcurrentQueue<LogEntry> Entries { get; } = new();

    public ILogger CreateLogger(string categoryName) => new TestLogger(this);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => _scopes = scopeProvider;

    public void Dispose()
    {
    }

    internal sealed record LogEntry(LogLevel Level, string Message, IReadOnlyDictionary<string, object?> Properties);

    private sealed class TestLogger(TestLoggerProvider provider) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => provider._scopes.Push(state);

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var properties = new Dictionary<string, object?>(StringComparer.Ordinal);
            provider._scopes.ForEachScope(
                static (scope, target) =>
                {
                    if (scope is IEnumerable<KeyValuePair<string, object>> pairs)
                    {
                        foreach (var pair in pairs)
                        {
                            target[pair.Key] = pair.Value;
                        }
                    }
                },
                properties);
            if (state is IEnumerable<KeyValuePair<string, object?>> stateProperties)
            {
                foreach (var pair in stateProperties)
                {
                    properties[pair.Key] = pair.Value;
                }
            }

            provider.Entries.Enqueue(new LogEntry(logLevel, formatter(state, exception), properties));
        }
    }
}
