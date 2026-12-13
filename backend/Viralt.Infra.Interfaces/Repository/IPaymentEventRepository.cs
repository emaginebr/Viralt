namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Webhook notices of the payment provider (<c>payment_events</c>, feature 017).</summary>
public interface IPaymentEventRepository<TModel> where TModel : class
{
    /// <summary>
    /// Records the notice; false when <c>gateway_event_id</c> was already recorded (unique index:
    /// idempotent webhook).
    /// </summary>
    Task<bool> TryInsertAsync(TModel model);

    Task MarkProcessedAsync(long paymentEventId, string result, DateTime now);
}
