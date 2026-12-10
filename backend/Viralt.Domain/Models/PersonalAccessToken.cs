using System.Security.Cryptography;
using System.Text;
using Viralt.DTO.AccessToken;

namespace Viralt.Domain.Models;

/// <summary>
/// Personal access token of an organizer (table <c>personal_access_tokens</c>, feature 013, research
/// R3): used by AI assistants through the MCP server. The value (<c>vrt_pat_</c> + 32 random bytes in
/// base64url, 51 characters) exists only in the creation answer; the database keeps its SHA-256 (hex)
/// and the first 12 characters for display.
/// </summary>
public class PersonalAccessToken
{
    /// <summary>Fixed prefix of every value: lets secret scanners recognize a leaked token.</summary>
    public const string VALUE_PREFIX = "vrt_pat_";
    public const int RANDOM_BYTES = 32;
    /// <summary><see cref="VALUE_PREFIX"/> (8) + 43 base64url characters without padding.</summary>
    public const int VALUE_LENGTH = 51;
    public const int DISPLAY_PREFIX_LENGTH = 12;
    public const int NAME_MAX_LENGTH = 60;
    public const int MAX_ACTIVE_PER_USER = 10;
    public const int MAX_DAYS = 366;
    public static readonly TimeSpan MIN_VALIDITY = TimeSpan.FromHours(1);
    /// <summary>Window of the <c>expiring</c> status and of the expiry e-mail.</summary>
    public static readonly TimeSpan EXPIRING_WINDOW = TimeSpan.FromDays(7);
    /// <summary>
    /// Tokens whose total lifetime (<c>expires_at − created_at</c>) is this many days or less get no
    /// expiry e-mail: the panel sends the end of the chosen day, so the "7 days" shortcut can yield up to
    /// ~8 days of validity, and such a token was created already knowing it would expire soon.
    /// </summary>
    public const int MIN_LIFETIME_FOR_NOTICE_DAYS = 8;
    public static readonly TimeSpan MIN_LIFETIME_FOR_NOTICE = TimeSpan.FromDays(MIN_LIFETIME_FOR_NOTICE_DAYS);
    /// <summary><c>last_used_at</c> is written at most once per this interval.</summary>
    public static readonly TimeSpan LAST_USED_RESOLUTION = TimeSpan.FromMinutes(1);

    public long PatId { get; set; }
    public long UserId { get; set; }
    public string Name { get; set; }
    public string TokenPrefix { get; set; }
    public string TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime? ExpiryNoticeSentAt { get; set; }

    public virtual User User { get; set; }

    public bool IsRevoked => RevokedAt.HasValue;

    public bool IsExpired(DateTime now) => ExpiresAt <= now;

    /// <summary>Neither revoked nor expired: authenticates and counts towards <see cref="MAX_ACTIVE_PER_USER"/>.</summary>
    public bool IsActive(DateTime now) => !IsRevoked && !IsExpired(now);

    /// <summary>Derived status (<see cref="AccessTokenStatus"/>), never stored.</summary>
    public string GetStatus(DateTime now)
    {
        if (IsRevoked)
            return AccessTokenStatus.REVOKED;
        if (IsExpired(now))
            return AccessTokenStatus.EXPIRED;
        return ExpiresAt <= now.Add(EXPIRING_WINDOW) ? AccessTokenStatus.EXPIRING : AccessTokenStatus.ACTIVE;
    }

    /// <summary>Definitive; revoking again keeps the first date (idempotent).</summary>
    public void Revoke(DateTime now)
    {
        if (!IsRevoked)
            RevokedAt = now;
    }

    /// <summary>
    /// Creates a token for <paramref name="userId"/> and returns it with its value. The value must be
    /// shown once and discarded: only <see cref="TokenHash"/> and <see cref="TokenPrefix"/> are kept.
    /// </summary>
    public static (PersonalAccessToken Token, string Value) Create(long userId, string name, DateTime expiresAt, DateTime now)
    {
        var value = GenerateValue();
        var token = new PersonalAccessToken
        {
            UserId = userId,
            Name = name,
            TokenPrefix = value[..DISPLAY_PREFIX_LENGTH],
            TokenHash = HashValue(value),
            CreatedAt = now,
            ExpiresAt = expiresAt
        };
        return (token, value);
    }

    /// <summary><c>vrt_pat_</c> + 32 bytes of <see cref="RandomNumberGenerator"/> in base64url without padding.</summary>
    public static string GenerateValue() =>
        VALUE_PREFIX + Convert.ToBase64String(RandomNumberGenerator.GetBytes(RANDOM_BYTES))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>SHA-256 of the value, lower-case hex (64 characters): the only form stored.</summary>
    public static string HashValue(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value ?? string.Empty))).ToLowerInvariant();

    /// <summary>Cheap shape check before any database lookup.</summary>
    public static bool HasValidShape(string value) =>
        value != null && value.Length == VALUE_LENGTH && value.StartsWith(VALUE_PREFIX, StringComparison.Ordinal);
}
