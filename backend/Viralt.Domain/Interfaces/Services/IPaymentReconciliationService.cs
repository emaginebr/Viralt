namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Reconciliation of the payments (feature 017, skill <c>pagamento-asaas</c> "Conciliação"), driven by
/// the hosted service of the API: it lists ids, then processes <b>each item in its own DI scope</b> with
/// its own error handling (one failure never stops the others nor poisons the next item). Every effect is
/// protected by the database (conditional updates), so several replicas and restarts never repeat an
/// e-mail or a plan change.
/// </summary>
public interface IPaymentReconciliationService
{
    /// <summary>True when a provider key is configured (otherwise only the steps without the provider run).</summary>
    bool PaymentsEnabled { get; }

    /// <summary>Pending orders older than 5 minutes (read again at the provider).</summary>
    Task<List<long>> ListPendingOrderIdsAsync(int take);

    /// <summary>Reads the order again at the provider and applies/moves it (<see cref="IPaymentApplyService"/>).</summary>
    Task ReconcileOrderAsync(long orderId, CancellationToken cancellationToken = default);

    /// <summary>Paid orders whose <c>apply_at</c> was reached (renewal with a scheduled downgrade).</summary>
    Task<List<long>> ListDueToApplyOrderIdsAsync(int take);

    /// <summary>Applies a paid order whose <c>apply_at</c> was reached.</summary>
    Task ApplyDueOrderAsync(long orderId, CancellationToken cancellationToken = default);

    /// <summary>Canceled subscriptions whose paid period ended (back to free + e-mail).</summary>
    Task<List<long>> ListEndedCanceledSubscriptionIdsAsync();

    /// <summary>Accounts on a paid plan whose coverage plus tolerance ended.</summary>
    Task<List<long>> ListExpiredPlanUserIdsAsync(int take);

    /// <summary>Ends a canceled subscription at the end of its period (status Canceled, plan free, e-mail once).</summary>
    Task FinishCanceledSubscriptionAsync(long subscriptionId, CancellationToken cancellationToken = default);

    /// <summary>Back to the free plan when the paid coverage (plus tolerance) ended (e-mail once).</summary>
    Task ExpirePlanAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>Subscriptions in force with a provider subscription (daily round).</summary>
    Task<List<long>> ListInForceSubscriptionIdsAsync(int take);

    /// <summary>
    /// Daily round of one subscription: provider charges without an order, next due date and value
    /// re-applied at the provider, second overdue notice.
    /// </summary>
    Task ReconcileSubscriptionDailyAsync(long subscriptionId, CancellationToken cancellationToken = default);
}
