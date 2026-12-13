namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Subscriptions of the accounts (<c>subscriptions</c>, feature 017).</summary>
public interface ISubscriptionRepository<TModel> where TModel : class
{
    Task<TModel> GetByIdAsync(long subscriptionId);

    /// <summary>Subscription in force (active or overdue) of the account, or null.</summary>
    Task<TModel> GetInForceByUserAsync(long userId);

    /// <summary>Most recent subscription of the account in any status, or null.</summary>
    Task<TModel> GetLatestByUserAsync(long userId);

    Task<TModel> GetByGatewayIdAsync(string gatewaySubscriptionId);

    /// <summary>Subscriptions in force whose period ended before <paramref name="now"/> (reconciliation).</summary>
    Task<List<TModel>> ListPeriodEndedAsync(DateTime now);

    /// <summary>Most recent subscription waiting for its first payment (<c>Pending</c>) of the account, or null.</summary>
    Task<TModel> GetPendingByUserAsync(long userId);

    /// <summary>Subscriptions in force (Active/Overdue) with a provider subscription, oldest first (daily reconciliation).</summary>
    Task<List<TModel>> ListInForceAsync(int take);

    /// <summary>
    /// Conditional count of the overdue notices: <c>UPDATE … SET overdue_notices = expected + 1 WHERE
    /// subscription_id = … AND overdue_notices = expected</c>. True only for the caller that counted it
    /// (one e-mail per notice even with several replicas).
    /// </summary>
    Task<bool> TryAdvanceOverdueNoticeAsync(long subscriptionId, short expected, DateTime now);

    /// <summary>Reads <paramref name="model"/> again from the database (after a conditional update lost a race).</summary>
    Task ReloadAsync(TModel model);

    Task<TModel> InsertAsync(TModel model);

    Task<TModel> UpdateAsync(TModel model);
}
