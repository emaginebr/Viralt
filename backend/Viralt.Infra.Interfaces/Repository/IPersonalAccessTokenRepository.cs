namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Personal access tokens (<c>personal_access_tokens</c>, feature 013).</summary>
public interface IPersonalAccessTokenRepository<TModel> where TModel : class
{
    /// <summary>Token by the SHA-256 of its value (unique index), whatever its status.</summary>
    Task<TModel> GetByHashAsync(string tokenHash);

    Task<TModel> GetByIdAsync(long patId);

    /// <summary>Every token of the organizer, newest first (revoked and expired included).</summary>
    Task<List<TModel>> ListByUserAsync(long userId);

    /// <summary>Tokens of the organizer neither revoked nor expired at <paramref name="now"/>.</summary>
    Task<int> CountActiveByUserAsync(long userId, DateTime now);

    Task<TModel> InsertAsync(TModel model);

    /// <summary>
    /// Sets <c>revoked_at</c> when it is still null. Returns false when the token does not exist or
    /// belongs to another organizer (revoking twice is not an error).
    /// </summary>
    Task<bool> RevokeAsync(long patId, long userId, DateTime now);

    /// <summary>
    /// Conditional <c>UPDATE … SET last_used_at = now WHERE pat_id = … AND (last_used_at IS NULL OR
    /// last_used_at &lt; now - <paramref name="resolution"/>)</c>: at most one write per interval.
    /// </summary>
    Task<bool> TouchLastUsedAsync(long patId, DateTime now, TimeSpan resolution);

    /// <summary>
    /// Active tokens (not revoked, <c>expires_at</c> in (<paramref name="now"/>, <paramref name="until"/>]),
    /// without expiry notice, whose total lifetime (<c>expires_at − created_at</c>) is greater than
    /// <paramref name="minLifetime"/>.
    /// </summary>
    Task<List<TModel>> ListPendingExpiryNoticeAsync(DateTime now, DateTime until, TimeSpan minLifetime);

    /// <summary>
    /// <c>UPDATE … SET expiry_notice_sent_at = now WHERE pat_id = … AND expiry_notice_sent_at IS NULL</c>:
    /// true only for the caller that marked it (one e-mail even with several replicas).
    /// </summary>
    Task<bool> TryMarkExpiryNoticeAsync(long patId, DateTime now);
}
