namespace Viralt.Domain.Utils;

/// <summary>
/// Clock for values persisted in <c>timestamp without time zone</c> columns. All stored dates are
/// UTC wall-clock with <see cref="DateTimeKind.Unspecified"/>: Npgsql 6+ rejects
/// <see cref="DateTimeKind.Utc"/> in those columns, and <see cref="DateTime.Now"/> would mix the
/// server time zone with the UTC dates written elsewhere.
/// </summary>
public static class DbClock
{
    public static DateTime UtcNow() => ToDb(DateTime.UtcNow);

    public static DateTime UtcNow(TimeProvider timeProvider) =>
        ToDb((timeProvider ?? TimeProvider.System).GetUtcNow().UtcDateTime);

    /// <summary>Converts to UTC (when Kind is Local/Utc) and drops the Kind.</summary>
    public static DateTime ToDb(DateTime value) => value.Kind switch
    {
        DateTimeKind.Unspecified => value,
        _ => DateTime.SpecifyKind(value.ToUniversalTime(), DateTimeKind.Unspecified)
    };
}
