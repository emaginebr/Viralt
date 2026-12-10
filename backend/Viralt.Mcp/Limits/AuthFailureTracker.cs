using System.Net;
using Microsoft.Extensions.Caching.Memory;

namespace Viralt.Mcp.Limits;

/// <summary>
/// Blocking by address (research R5, FR-023): 10 responses 401 of the API within 1 minute from the
/// same client IP block that IP for 5 minutes (429 + <c>Retry-After</c>). It also remembers the hash of
/// every token the API refused, so the next request with it gets 401 without calling the API (a
/// revoked, expired or unknown token never becomes valid again). In memory (<see cref="IMemoryCache"/>):
/// each replica counts on its own.
/// </summary>
public sealed class AuthFailureTracker
{
    public const int MAX_FAILURES = 10;
    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan BlockDuration = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan InvalidTokenMemory = TimeSpan.FromMinutes(10);

    private readonly IMemoryCache _cache;
    private readonly TimeProvider _clock;
    private readonly object _sync = new();

    public AuthFailureTracker(IMemoryCache cache, TimeProvider? clock = null)
    {
        _cache = cache;
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary>Registers a 401 of the API for <paramref name="ip"/> and the refused token.</summary>
    public void RecordUnauthorized(IPAddress? ip, string? tokenHash)
    {
        if (!string.IsNullOrEmpty(tokenHash))
            _cache.Set(InvalidTokenKey(tokenHash), true, InvalidTokenMemory);

        if (ip == null)
            return;

        var now = _clock.GetUtcNow();
        lock (_sync)
        {
            var key = FailuresKey(ip);
            if (!_cache.TryGetValue(key, out FailureWindowState? state) || state == null
                || now - state.WindowStart >= FailureWindow)
            {
                state = new FailureWindowState(now, 0);
            }

            state = state with { Count = state.Count + 1 };
            _cache.Set(key, state, state.WindowStart + FailureWindow);

            if (state.Count >= MAX_FAILURES)
            {
                var until = now + BlockDuration;
                _cache.Set(BlockKey(ip), until, until);
                _cache.Remove(key);
            }
        }
    }

    /// <summary>True when <paramref name="ip"/> is blocked; <paramref name="retryAfter"/> = time left.</summary>
    public bool IsBlocked(IPAddress? ip, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        if (ip == null || !_cache.TryGetValue(BlockKey(ip), out DateTimeOffset until))
            return false;

        retryAfter = until - _clock.GetUtcNow();
        if (retryAfter <= TimeSpan.Zero)
            return false;
        return true;
    }

    /// <summary>True when the API already refused the token with this hash.</summary>
    public bool IsKnownInvalid(string tokenHash) =>
        _cache.TryGetValue(InvalidTokenKey(tokenHash), out bool invalid) && invalid;

    private static string FailuresKey(IPAddress ip) => $"mcp:auth-fail:{ip}";
    private static string BlockKey(IPAddress ip) => $"mcp:ip-block:{ip}";
    private static string InvalidTokenKey(string hash) => $"mcp:invalid-token:{hash}";

    private sealed record FailureWindowState(DateTimeOffset WindowStart, int Count);
}
