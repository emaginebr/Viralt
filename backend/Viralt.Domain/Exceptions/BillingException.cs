using Viralt.DTO.Billing;

namespace Viralt.Domain.Exceptions;

/// <summary>
/// Refusal of a billing action with HTTP status, stable <c>code</c> and fixed message (feature 017,
/// contracts/api-billing.md): 400 <c>saved_card_unavailable</c>, 402 <c>payment_refused</c> /
/// <c>payment_required</c>, 409 <c>payment_pending</c> / <c>subscription_pending</c>, 503
/// <c>payments_unavailable</c>. Never carries a message of the provider.
/// </summary>
public class BillingException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }
    /// <summary>Order related to the refusal (<c>payment_refused</c>, <c>payment_pending</c>).</summary>
    public PaymentCheckoutInfo Payment { get; init; }
    /// <summary>Pending order of the account (<c>subscription_pending</c>).</summary>
    public long? PendingOrderId { get; init; }
    /// <summary>Plan of the <c>payment_required</c> answer.</summary>
    public string PlanKey { get; init; }

    public BillingException(int statusCode, string code, string message) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public static BillingException Unavailable(string message = null) =>
        new(503, BillingCodes.PAYMENTS_UNAVAILABLE, message ?? Services.BillingMessages.PAYMENT_UNAVAILABLE);
}
