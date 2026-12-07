using Viralt.DTO.Email;

namespace Viralt.Domain.Models;

/// <summary>
/// Single-use e-mail confirmation token (table <c>email_confirmation_tokens</c>, feature 010, research
/// R5) of an organizer (<see cref="EmailConfirmationPurpose.Account"/>, <see cref="UserId"/>) or a
/// participant (<see cref="EmailConfirmationPurpose.Participant"/>, <see cref="ClientId"/>). Only the
/// SHA-256 of the code sent by e-mail is stored.
/// </summary>
public class EmailConfirmationToken
{
    public static readonly TimeSpan VALIDITY = TimeSpan.FromHours(24);

    public long TokenId { get; set; }
    public int Purpose { get; set; }
    public long? UserId { get; set; }
    public long? ClientId { get; set; }
    /// <summary>Normalized e-mail at the time of the request: a later e-mail change is not confirmed by it.</summary>
    public string Email { get; set; }
    public string TokenHash { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    /// <summary>Used, or replaced by a newer request of the same owner.</summary>
    public DateTime? UsedAt { get; set; }

    public virtual User User { get; set; }
    public virtual Client Client { get; set; }

    public bool IsUsed => UsedAt.HasValue;

    public bool IsExpired(DateTime now) => ExpiresAt <= now;

    public bool IsActive(DateTime now) => !IsUsed && !IsExpired(now);

    public void MarkUsed(DateTime now) => UsedAt = now;
}
