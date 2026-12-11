using Microsoft.Extensions.Caching.Memory;

namespace Viralt.Domain.Services;

/// <summary>
/// Cache of "is the account e-mail confirmed?" (feature 016, research R6): 30 s per user in the shared
/// <see cref="IMemoryCache"/>, read by <see cref="AccessService"/> (filter of the API and admin GraphQL)
/// and invalidated when the e-mail is confirmed or changed (<see cref="AuthService"/>).
/// </summary>
public static class EmailConfirmedCache
{
    public static readonly TimeSpan DURATION = TimeSpan.FromSeconds(30);

    public static string Key(long userId) => $"email-confirmed:{userId}";

    public static void Invalidate(IMemoryCache cache, long userId) => cache?.Remove(Key(userId));
}
