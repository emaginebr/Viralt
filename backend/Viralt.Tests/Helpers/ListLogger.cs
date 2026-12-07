using Microsoft.Extensions.Logging;

namespace Viralt.Tests.Helpers;

/// <summary>
/// <see cref="ILogger{T}"/> that keeps every entry (level, formatted message and exception) so a test
/// can check what was logged and, above all, what must never be logged (codes, links, e-mail bodies).
/// </summary>
public sealed class ListLogger<T> : ILogger<T>
{
    public List<(LogLevel Level, string Message, Exception Exception)> Entries { get; } = new();

    /// <summary>Every message plus the full text of every exception (message, inner exceptions, stack).</summary>
    public string AllText => string.Join("\n", Entries.Select(e => e.Message + "\n" + e.Exception));

    public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception,
        Func<TState, Exception, string> formatter) =>
        Entries.Add((logLevel, formatter(state, exception), exception));
}
