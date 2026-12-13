namespace Viralt.Domain.Models;

/// <summary>Status of an order (<c>orders.payment_status</c>, skill <c>pagamento-asaas</c>). Final states never go back.</summary>
public enum OrderPaymentStatus : short
{
    NotCharged = 1,
    Pending = 2,
    Paid = 3,
    Refused = 4,
    Expired = 5,
    Canceled = 6,
    Refunded = 7,
    /// <summary>Amount paid differs from the charged one: manual review, nothing applied.</summary>
    Review = 8
}

/// <summary>
/// One charge of the account (table <c>orders</c>, feature 017): first charge of a subscription, renewal
/// or upgrade. <see cref="AppliedAt"/> guarantees that a payment unlocks the plan only once (conditional
/// UPDATE, <c>TryMarkApplied</c>). The external reference sent to the provider is neutral
/// (<c>order:{id}</c> / <c>subscription:{id}</c>).
/// </summary>
public class Order
{
    public const string KIND_SUBSCRIPTION = "subscription";
    public const string KIND_RENEWAL = "renewal";
    public const string KIND_UPGRADE = "upgrade";

    public long OrderId { get; set; }
    public long UserId { get; set; }
    public long? SubscriptionId { get; set; }
    public string Kind { get; set; }
    public string PlanKey { get; set; }
    public string BillingCycle { get; set; }
    /// <summary>Full price.</summary>
    public decimal ListAmount { get; set; }
    /// <summary>Credit of the upgrade (0 when none).</summary>
    public decimal ProrationCredit { get; set; }
    /// <summary>Charged amount = max(list − credit, minimum).</summary>
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; }
    public OrderPaymentStatus PaymentStatus { get; set; } = OrderPaymentStatus.Pending;
    public string GatewayPaymentId { get; set; }
    public string CardBrand { get; set; }
    public string CardLast4 { get; set; }
    public bool PaidWithSavedCard { get; set; }
    public bool SavedCardOnOrder { get; set; }
    public DateTime? DueDate { get; set; }
    public string PixPayload { get; set; }
    public string PixQrImage { get; set; }
    public string BoletoDigitableLine { get; set; }
    public DateTime? PaidAt { get; set; }
    /// <summary>When the plan was unlocked; guarantees a single application.</summary>
    public DateTime? AppliedAt { get; set; }
    /// <summary>Paid renewal that only takes effect at the end of the period.</summary>
    public DateTime? ApplyAt { get; set; }
    /// <summary>Last provider check by the polling (at most once every 30 s).</summary>
    public DateTime? StatusCheckedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public virtual User User { get; set; }
    public virtual Subscription Subscription { get; set; }
}
