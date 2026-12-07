using Microsoft.Extensions.Caching.Memory;

namespace Viralt.Domain.Services;

/// <summary>
/// Per-entity limits of e-mail requests (feature 010, research R6/R7), kept in the singleton
/// <see cref="IMemoryCache"/> (one API replica): sliding windows of the request timestamps per key.
/// The IP limit is the <c>email</c> rate limit policy, applied by the API.
/// </summary>
public static class EmailSendLimiter
{
    /// <summary>Participant: 1 confirmation link per minute.</summary>
    public static readonly IReadOnlyList<EmailSendLimit> PARTICIPANT_LIMITS = new[]
    {
        new EmailSendLimit(1, TimeSpan.FromMinutes(1))
    };

    /// <summary>Organizer: 1 confirmation e-mail per minute and 5 per hour.</summary>
    public static readonly IReadOnlyList<EmailSendLimit> ACCOUNT_LIMITS = new[]
    {
        new EmailSendLimit(1, TimeSpan.FromMinutes(1)),
        new EmailSendLimit(5, TimeSpan.FromHours(1))
    };

    private static readonly object LOCK = new();

    public static string ParticipantKey(long clientId) => $"email-confirm:client:{clientId}";

    public static string AccountKey(long userId) => $"email-confirm:user:{userId}";

    /// <summary>
    /// Records a request for <paramref name="key"/> when every limit allows it and returns true;
    /// otherwise returns false with the seconds until the next request is accepted.
    /// </summary>
    public static bool TryAcquire(IMemoryCache cache, string key, IReadOnlyList<EmailSendLimit> limits,
        DateTimeOffset now, out int retryAfterSeconds)
    {
        retryAfterSeconds = 0;
        var longest = limits.Max(l => l.Window);

        lock (LOCK)
        {
            var history = cache.TryGetValue(key, out List<DateTimeOffset> stored)
                ? stored.Where(t => t > now - longest).ToList()
                : new List<DateTimeOffset>();

            foreach (var limit in limits)
            {
                var inWindow = history.Where(t => t > now - limit.Window).OrderBy(t => t).ToList();
                if (inWindow.Count < limit.Count)
                    continue;
                // The oldest request of the window must leave it before a new one is accepted.
                var freeAt = inWindow[inWindow.Count - limit.Count] + limit.Window;
                retryAfterSeconds = Math.Max(retryAfterSeconds, Math.Max(1, (int)Math.Ceiling((freeAt - now).TotalSeconds)));
            }
            if (retryAfterSeconds > 0)
                return false;

            history.Add(now);
            cache.Set(key, history, new MemoryCacheEntryOptions
            {
                // Housekeeping only (system clock); the decision uses the stored timestamps.
                AbsoluteExpirationRelativeToNow = longest + TimeSpan.FromMinutes(1)
            });
            return true;
        }
    }
}

/// <summary>At most <see cref="Count"/> requests per <see cref="Window"/>.</summary>
public sealed record EmailSendLimit(int Count, TimeSpan Window);
