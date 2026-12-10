using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace Viralt.Tests.Helpers;

/// <summary>
/// <see cref="ILoggerProvider"/> that keeps every entry of every category (thread-safe), for tests
/// that run a whole pipeline (TestServer) and must prove a secret never reaches any log.
/// </summary>
public sealed class ListLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<(string Category, LogLevel Level, string Message, Exception Exception)> _entries = new();

    public IReadOnlyCollection<(string Category, LogLevel Level, string Message, Exception Exception)> Entries => _entries.ToArray();

    /// <summary>Every category, message and exception text.</summary>
    public string AllText => string.Join("\n", _entries.Select(e => e.Category + " " + e.Message + "\n" + e.Exception));

    public ILogger CreateLogger(string categoryName) => new Logger(categoryName, _entries);

    public void Dispose()
    {
    }

    private sealed class Logger : ILogger
    {
        private readonly string _category;
        private readonly ConcurrentQueue<(string, LogLevel, string, Exception)> _entries;

        public Logger(string category, ConcurrentQueue<(string, LogLevel, string, Exception)> entries)
        {
            _category = category;
            _entries = entries;
        }

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception,
            Func<TState, Exception, string> formatter) =>
            _entries.Enqueue((_category, logLevel, formatter(state, exception), exception));
    }
}
