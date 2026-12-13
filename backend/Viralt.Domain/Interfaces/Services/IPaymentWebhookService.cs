using Viralt.DTO.Asaas;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Notices of the payment provider (feature 017, <c>POST api/webhooks/payments</c>): idempotent by event
/// id (<c>payment_events</c>), only <c>PAYMENT_*</c> with a charge id, and every change goes through
/// <see cref="IPaymentApplyService"/> (which reads the charge again at the provider). Never throws: the
/// webhook answers 200 after the event is recorded.
/// </summary>
public interface IPaymentWebhookService
{
    /// <summary>Records and processes <paramref name="notice"/>; returns the final result recorded.</summary>
    Task<string> HandleAsync(AsaasWebhookEvent notice, CancellationToken cancellationToken = default);
}
