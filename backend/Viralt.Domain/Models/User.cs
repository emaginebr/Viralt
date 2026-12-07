namespace Viralt.Domain.Models;

/// <summary>Organizer account (table <c>users</c>).</summary>
public class User
{
    public const int MAX_FAILED_LOGINS = 5;
    public static readonly TimeSpan LOCKOUT_DURATION = TimeSpan.FromMinutes(15);

    public long UserId { get; set; }
    public string Name { get; set; }
    public string Email { get; set; }
    public string PasswordHash { get; set; }
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
    /// <summary>
    /// Feature 010: when the account e-mail was confirmed; null = not confirmed (nothing is blocked).
    /// Accounts created before the feature were filled with <c>created_at</c> by the migration.
    /// </summary>
    public DateTime? EmailConfirmedAt { get; set; }

    public bool EmailConfirmed => EmailConfirmedAt.HasValue;

    public virtual ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();

    public static string NormalizeEmail(string email) => (email ?? string.Empty).Trim().ToLowerInvariant();

    public bool IsLockedOut(DateTime now) => LockoutUntil.HasValue && LockoutUntil.Value > now;

    /// <summary>
    /// Counts a failed password check. The 5th consecutive failure locks the account for 15
    /// minutes and restarts the counter, so the next window starts fresh after the lockout.
    /// </summary>
    public void RegisterFailedLogin(DateTime now)
    {
        FailedLoginCount++;
        if (FailedLoginCount >= MAX_FAILED_LOGINS)
        {
            LockoutUntil = now.Add(LOCKOUT_DURATION);
            FailedLoginCount = 0;
        }
        UpdatedAt = now;
    }

    public void RegisterSuccessfulLogin(DateTime now)
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
        LastLoginAt = now;
        UpdatedAt = now;
    }

    public void ClearLockout(DateTime now)
    {
        FailedLoginCount = 0;
        LockoutUntil = null;
        UpdatedAt = now;
    }
}
