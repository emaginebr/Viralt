namespace Viralt.Domain.Utils;

/// <summary>
/// Paid period of a plan (feature 017, skill <c>pagamento-asaas</c> "Período de 30 dias"): pure functions,
/// dates in the Brasília calendar (<see cref="CampaignTimeZone"/> default). The period starts on the
/// confirmation (or on the previous due date when the renewal is paid on time) and covers
/// <c>periodDays</c> calendar days: the plan is valid until the end of the due day.
/// </summary>
public static class PlanPeriod
{
    public static TimeZoneInfo Zone => CampaignTimeZone.ResolveTimeZone(null);

    /// <summary>Brasília calendar date of a UTC instant (stored without Kind).</summary>
    public static DateOnly LocalDate(DateTime utc)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);
        return DateOnly.FromDateTime(local);
    }

    /// <summary>Last instant (23:59:59) of the Brasília day <paramref name="date"/>, in UTC without Kind.</summary>
    public static DateTime EndOfLocalDayUtc(DateOnly date)
    {
        var local = date.ToDateTime(new TimeOnly(23, 59, 59), DateTimeKind.Unspecified);
        var utc = TimeZoneInfo.ConvertTimeToUtc(local, Zone);
        return DateTime.SpecifyKind(utc, DateTimeKind.Unspecified);
    }

    /// <summary>
    /// Period opened by a payment confirmed at <paramref name="confirmedAtUtc"/>. With a previous coverage
    /// still running (<paramref name="previousEndUtc"/> ≥ confirmation) the new period starts on the
    /// previous due date (no day lost); otherwise it starts on the confirmation day.
    /// </summary>
    public static PlanPeriodResult Compute(DateTime confirmedAtUtc, DateTime? previousEndUtc, int periodDays)
    {
        if (periodDays <= 0)
            throw new ArgumentOutOfRangeException(nameof(periodDays));
        var onTime = previousEndUtc.HasValue && confirmedAtUtc <= previousEndUtc.Value;
        var start = onTime ? previousEndUtc.Value : confirmedAtUtc;
        var due = LocalDate(start).AddDays(periodDays);
        return new PlanPeriodResult(start, EndOfLocalDayUtc(due), due);
    }

    /// <summary>
    /// Whole days left of the paid period for the upgrade credit: the start day and the day of the change
    /// count as used (at most <c>periodDays - 1</c>).
    /// </summary>
    public static int RemainingDays(DateTime nowUtc, DateTime? periodEndUtc, int periodDays)
    {
        if (!periodEndUtc.HasValue || periodDays <= 0)
            return 0;
        var days = LocalDate(periodEndUtc.Value).DayNumber - LocalDate(nowUtc).DayNumber - 1;
        return Math.Clamp(days, 0, periodDays - 1);
    }

    /// <summary>Upgrade credit: <c>paid × remainingDays ÷ periodDays</c>, truncated to the cent.</summary>
    public static decimal ProrationCredit(decimal paidValue, int remainingDays, int periodDays)
    {
        if (paidValue <= 0 || remainingDays <= 0 || periodDays <= 0)
            return 0m;
        var credit = paidValue * remainingDays / periodDays;
        return Math.Truncate(credit * 100m) / 100m;
    }

    /// <summary>Provider date format (<c>yyyy-MM-dd</c>).</summary>
    public static string ToProviderDate(DateOnly date) => date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Parses a provider date (<c>yyyy-MM-dd</c>); null when empty or invalid.</summary>
    public static DateOnly? ParseProviderDate(string value) =>
        DateOnly.TryParseExact(value ?? string.Empty, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var date) ? date : null;
}

/// <summary>Paid period: start and end (UTC, end of the due day) and the due date in Brasília.</summary>
public readonly record struct PlanPeriodResult(DateTime Start, DateTime End, DateOnly DueDate);
