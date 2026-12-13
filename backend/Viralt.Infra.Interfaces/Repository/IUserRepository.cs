namespace Viralt.Infra.Interfaces.Repository;

public interface IUserRepository<TModel> where TModel : class
{
    Task<TModel> GetByIdAsync(long userId);
    /// <summary>Looks up by the normalized (trimmed, lower-case) e-mail.</summary>
    Task<TModel> GetByEmailAsync(string email);
    /// <summary>True when another account (other than <paramref name="exceptUserId"/>) already uses the e-mail.</summary>
    Task<bool> ExistsEmailAsync(string email, long? exceptUserId = null);
    Task<TModel> InsertAsync(TModel model);
    Task<TModel> UpdateAsync(TModel model);
    /// <summary>Users of <paramref name="userIds"/> (read only, one query; feature 017 plan batch).</summary>
    Task<List<TModel>> ListByIdsAsync(IReadOnlyCollection<long> userIds);

    /// <summary>
    /// Feature 017: ids of the accounts on a paid <c>plan_key</c> whose coverage ended before
    /// <paramref name="cutoff"/> (<c>plan_renews_at + tolerance</c>), to bring them back to the free plan.
    /// </summary>
    Task<List<long>> ListExpiredPaidPlanUserIdsAsync(DateTime cutoff, int take);

    /// <summary>
    /// Feature 017: conditional return to the free plan (<c>UPDATE … SET plan_key = 'free', plan_renews_at =
    /// NULL WHERE user_id = … AND plan_key = expectedPlanKey AND plan_renews_at &lt; cutoff</c>). True only for
    /// the caller that changed it (one "plan-downgraded" e-mail even with several replicas).
    /// </summary>
    Task<bool> TryResetExpiredPlanAsync(long userId, string expectedPlanKey, DateTime cutoff);

    /// <summary>
    /// Feature 017: writes the plan of the account (<c>plan_key</c>, <c>plan_renews_at</c>) without touching
    /// the other columns.
    /// </summary>
    Task SetPlanAsync(long userId, string planKey, DateTime? planRenewsAt);
}
