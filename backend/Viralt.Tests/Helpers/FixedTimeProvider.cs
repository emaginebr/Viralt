namespace Viralt.Tests.Helpers;

/// <summary>Deterministic <see cref="TimeProvider"/> whose clock only moves when the test says so.</summary>
public sealed class FixedTimeProvider : TimeProvider
{
    private DateTimeOffset _now;

    public FixedTimeProvider(DateTimeOffset now)
    {
        _now = now;
    }

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan delta) => _now = _now.Add(delta);

    /// <summary>Current time as the domain stores it (UTC wall clock, <see cref="DateTimeKind.Unspecified"/>).</summary>
    public DateTime NowUnspecified => DateTime.SpecifyKind(_now.UtcDateTime, DateTimeKind.Unspecified);
}
