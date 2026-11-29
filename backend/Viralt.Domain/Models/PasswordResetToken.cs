namespace Viralt.Domain.Models;

/// <summary>
/// Single-use password reset token (table <c>password_reset_tokens</c>). Only the SHA-256 hash of
/// the token sent by e-mail is stored.
/// </summary>
public class PasswordResetToken
{
    public static readonly TimeSpan VALIDITY = TimeSpan.FromHours(1);

    public long PasswordResetTokenId { get; set; }
    public long UserId { get; set; }
    public string TokenHash { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public DateTime CreatedAt { get; set; }

    public virtual User User { get; set; }

    public bool IsActive(DateTime now) => !UsedAt.HasValue && ExpiresAt > now;

    public void MarkUsed(DateTime now) => UsedAt = now;
}
