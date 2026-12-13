namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Charges of the accounts (<c>orders</c>, feature 017).</summary>
public interface IOrderRepository<TModel> where TModel : class
{
    Task<TModel> GetByIdAsync(long orderId);

    Task<TModel> GetByGatewayPaymentIdAsync(string gatewayPaymentId);

    /// <summary>History of the account, newest first; <c>take + 1</c> items are read to compute <c>hasMore</c>.</summary>
    Task<List<TModel>> ListByUserAsync(long userId, int skip, int take);

    /// <summary>Pending charge (payment_status = 2) of the account for <paramref name="kind"/>, or null.</summary>
    Task<TModel> GetPendingByUserAsync(long userId, string kind);

    /// <summary>Pending charges created before <paramref name="createdBefore"/> (reconciliation).</summary>
    Task<List<TModel>> ListPendingAsync(DateTime createdBefore, int take);

    /// <summary>Paid renewals that take effect at the end of the period and are due (<c>apply_at ≤ now</c>, not applied).</summary>
    Task<List<TModel>> ListDueToApplyAsync(DateTime now, int take);

    Task<TModel> InsertAsync(TModel model);

    Task<TModel> UpdateAsync(TModel model);

    /// <summary>
    /// Atomic single application: <c>UPDATE orders SET applied_at = now WHERE order_id = … AND
    /// applied_at IS NULL</c>. True only for the caller that marked it (webhook and reconciliation race).
    /// </summary>
    Task<bool> TryMarkAppliedAsync(long orderId, DateTime now);

    /// <summary>
    /// Conditional status transition: <c>UPDATE … SET payment_status = next WHERE order_id = … AND
    /// payment_status = expected</c>. Protects against out-of-order notices (final states never go back).
    /// </summary>
    Task<bool> TryTransitionStatusAsync(long orderId, short expected, short next, DateTime now);

    /// <summary>Pending orders of a subscription (renewals to cancel with it).</summary>
    Task<List<TModel>> ListPendingBySubscriptionAsync(long subscriptionId);

    /// <summary>
    /// Undoes <see cref="TryMarkAppliedAsync"/> when the effects of the payment could not be saved, so the
    /// reconciliation applies it again (<c>UPDATE … SET applied_at = NULL WHERE order_id = …</c>).
    /// </summary>
    Task ClearAppliedAsync(long orderId, DateTime now);

    /// <summary>Reads <paramref name="model"/> again from the database (after a conditional update lost a race).</summary>
    Task ReloadAsync(TModel model);
}
