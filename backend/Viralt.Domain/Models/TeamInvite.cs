using System.Security.Cryptography;
using System.Text;

namespace Viralt.Domain.Models;

/// <summary>Kind of a team invite (<c>team_invites.kind</c>).</summary>
public enum TeamInviteKind
{
    Email = 1,
    Link = 2
}

/// <summary>Stored status of a team invite (<c>team_invites.status</c>); "expired" is computed.</summary>
public enum TeamInviteStatus
{
    Pending = 1,
    Accepted = 2,
    Revoked = 3
}

/// <summary>
/// Invite to the team of <see cref="OwnerUserId"/> (table <c>team_invites</c>, feature 016, research R7):
/// by e-mail (one address, accepted once) or by link (any confirmed account, optional use limit). The
/// value (<c>vrt_inv_</c> + 32 random bytes in base64url) exists only in the e-mail / creation answer;
/// the database keeps its SHA-256 (hex) and the first 12 characters.
/// </summary>
public class TeamInvite
{
    public const string VALUE_PREFIX = "vrt_inv_";
    public const int RANDOM_BYTES = 32;
    /// <summary><see cref="VALUE_PREFIX"/> (8) + 43 base64url characters without padding.</summary>
    public const int VALUE_LENGTH = 51;
    public const int DISPLAY_PREFIX_LENGTH = 12;
    public const int EMAIL_MAX_LENGTH = 180;

    public const string STATUS_PENDING = "pending";
    public const string STATUS_EXPIRED = "expired";
    public const string STATUS_REVOKED = "revoked";
    public const string STATUS_ACCEPTED = "accepted";

    public const string KIND_EMAIL = "email";
    public const string KIND_LINK = "link";

    public long TeamInviteId { get; set; }
    public long OwnerUserId { get; set; }
    /// <summary><see cref="TeamInviteKind"/> as integer.</summary>
    public int Kind { get; set; }
    /// <summary>Normalized (lower-case) address; only for <see cref="TeamInviteKind.Email"/>.</summary>
    public string Email { get; set; }
    public string TokenHash { get; set; }
    public string TokenPrefix { get; set; }
    /// <summary><see cref="TeamInviteStatus"/> as integer.</summary>
    public int Status { get; set; }
    /// <summary>Link only; null = unlimited.</summary>
    public int? MaxUses { get; set; }
    public int UseCount { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? AcceptedAt { get; set; }
    public DateTime? RevokedAt { get; set; }

    public virtual User Owner { get; set; }

    public bool IsEmailInvite => Kind == (int)TeamInviteKind.Email;

    /// <summary>Effective status: revoked → accepted → expired (date or uses) → pending.</summary>
    public string GetStatus(DateTime now)
    {
        if (Status == (int)TeamInviteStatus.Revoked)
            return STATUS_REVOKED;
        if (Status == (int)TeamInviteStatus.Accepted)
            return STATUS_ACCEPTED;
        if (ExpiresAt <= now || (MaxUses.HasValue && UseCount >= MaxUses.Value))
            return STATUS_EXPIRED;
        return STATUS_PENDING;
    }

    public bool IsUsable(DateTime now) => GetStatus(now) == STATUS_PENDING;

    public string KindName => IsEmailInvite ? KIND_EMAIL : KIND_LINK;

    /// <summary>Creates an invite and returns it with its value (to be sent/shown once, never stored).</summary>
    public static (TeamInvite Invite, string Value) Create(long ownerUserId, TeamInviteKind kind, string email,
        int? maxUses, DateTime expiresAt, DateTime now)
    {
        var value = GenerateValue();
        var invite = new TeamInvite
        {
            OwnerUserId = ownerUserId,
            Kind = (int)kind,
            Email = kind == TeamInviteKind.Email ? email : null,
            TokenHash = HashValue(value),
            TokenPrefix = value[..DISPLAY_PREFIX_LENGTH],
            Status = (int)TeamInviteStatus.Pending,
            MaxUses = kind == TeamInviteKind.Link ? maxUses : null,
            UseCount = 0,
            ExpiresAt = expiresAt,
            CreatedAt = now
        };
        return (invite, value);
    }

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
