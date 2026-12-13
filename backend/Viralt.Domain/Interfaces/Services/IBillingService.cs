using Viralt.DTO.Billing;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Plans, subscription and payments of the signed-in account (feature 017,
/// specs/017-asaas-plans/contracts/api-billing.md). The resource charged is the account itself: every method
/// acts on <paramref name="userId"/> only. Errors are <see cref="Exceptions.BillingException"/> (stable
/// <c>code</c> and fixed message), <see cref="Exceptions.DomainValidationException"/> or
/// <see cref="Exceptions.NotFoundException"/>; the provider is never named.
/// </summary>
public interface IBillingService
{
    /// <summary>True when a provider key is configured.</summary>
    bool PaymentsEnabled { get; }

    /// <summary>Effective plan, subscription, next charge, saved card, usage × limits.</summary>
    Task<SubscriptionInfo> GetSubscriptionAsync(long userId);

    /// <summary>Server-side quote of a change to <paramref name="planKey"/> (upgrade with proportional credit, downgrade, same).</summary>
    Task<PlanPreviewInfo> PreviewAsync(long userId, string planKey);

    /// <summary>New subscription or upgrade with payment (PIX, boleto, card, saved card). Double-click safe.</summary>
    Task<PaymentCheckoutInfo> SubscribeAsync(long userId, SubscribeInfo input, string remoteIp, CancellationToken cancellationToken = default);

    /// <summary>Scheduled downgrade/free; same plan undoes a scheduled change or the cancellation; upgrade → 402.</summary>
    Task<string> ChangePlanAsync(long userId, string planKey, CancellationToken cancellationToken = default);

    /// <summary>Cancels the subscription (the plan lasts until the end of the paid period).</summary>
    Task<string> CancelSubscriptionAsync(long userId, CancellationToken cancellationToken = default);

    /// <summary>Replaces the card of the next charges of a card subscription.</summary>
    Task<SavedCardResult> UpdateSubscriptionCardAsync(long userId, UpdateSubscriptionCardInfo input, string remoteIp, CancellationToken cancellationToken = default);

    /// <summary>Payer data (CPF/CNPJ masked).</summary>
    Task<BillingProfileInfo> GetProfileAsync(long userId);

    /// <summary>Saves the payer data; a new CPF/CNPJ removes the saved card. Returns the message.</summary>
    Task<(BillingProfileInfo Profile, string Message)> UpdateProfileAsync(long userId, BillingProfileInfo input);

    /// <summary>Saved card (brand and last 4) or null.</summary>
    Task<SavedCardInfo> GetSavedCardAsync(long userId);

    /// <summary>Removes the saved card (active subscriptions keep their card at the provider).</summary>
    Task DeleteSavedCardAsync(long userId);

    /// <summary>Payment history, most recent first.</summary>
    Task<OrderListResult> ListOrdersAsync(long userId, int skip, int take);

    /// <summary>Status of the order + PIX/boleto data (polling; reads the provider at most every 30 s).</summary>
    Task<PaymentCheckoutInfo> GetOrderPaymentAsync(long userId, long orderId, CancellationToken cancellationToken = default);

    /// <summary>PDF of the boleto of the order (served by the API).</summary>
    Task<byte[]> GetBoletoPdfAsync(long userId, long orderId, CancellationToken cancellationToken = default);

    /// <summary>Cancels a pending order (renewals are canceled with the subscription).</summary>
    Task<PaymentCheckoutInfo> CancelOrderAsync(long userId, long orderId, CancellationToken cancellationToken = default);
}
