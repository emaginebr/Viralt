namespace Viralt.Domain.Utils;

/// <summary>
/// Time zone of a campaign (IANA id in <c>campaigns.timezone</c>) and calendar dates in it. Used by
/// the once-per-day rule of entry completion, the organizer e-mails and the performance series
/// (feature 015).
/// </summary>
public static class CampaignTimeZone
{
    public const string DEFAULT_TIME_ZONE = "America/Sao_Paulo";

    /// <summary>
    /// IANA time zone of the campaign; blank or unknown falls back to <see cref="DEFAULT_TIME_ZONE"/>
    /// (and to UTC if even that one is missing on the host).
    /// </summary>
    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        if (TryFindTimeZone(timeZoneId, out var timeZone) || TryFindTimeZone(DEFAULT_TIME_ZONE, out timeZone))
            return timeZone;
        return TimeZoneInfo.Utc;
    }

    /// <summary>Calendar date, in <paramref name="timeZone"/>, of a stored UTC wall-clock value.</summary>
    public static DateOnly LocalDate(DateTime utc, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone));

    private static bool TryFindTimeZone(string timeZoneId, out TimeZoneInfo timeZone)
    {
        timeZone = null;
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return false;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId.Trim());
            return true;
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException
                                   or ArgumentException or System.Security.SecurityException)
        {
            return false;
        }
    }
}
