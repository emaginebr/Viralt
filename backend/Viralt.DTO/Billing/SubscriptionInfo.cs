using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Viralt.DTO.Domain;

namespace Viralt.DTO.Billing;

/// <summary>Usage of the account (computed on read, data-model "Sem tabela").</summary>
public class PlanUsageInfo
{
    [JsonPropertyName("campaigns")]
    public int Campaigns { get; set; }

    [JsonPropertyName("brands")]
    public int Brands { get; set; }

    [JsonPropertyName("members")]
    public int Members { get; set; }
}

/// <summary>Saved card shown to the owner (brand and last digits only).</summary>
public class SavedCardInfo
{
    [JsonPropertyName("brand")]
    public string Brand { get; set; }

    [JsonPropertyName("last4")]
    public string Last4 { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }
}

/// <summary>Answer of <c>GET api/Billing/subscription</c>: effective plan, next charge, usage × limits.</summary>
public class SubscriptionInfo
{
    /// <summary>Effective plan (free after the tolerance of an unpaid renewal).</summary>
    [JsonPropertyName("planKey")]
    public string PlanKey { get; set; }

    [JsonPropertyName("planName")]
    public string PlanName { get; set; }

    /// <summary>End of the paid coverage (<c>null</c> on the free plan).</summary>
    [JsonPropertyName("planRenewsAt")]
    public DateTime? PlanRenewsAt { get; set; }

    /// <summary><see cref="SubscriptionStatuses"/> or <c>null</c> without a subscription.</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("billingCycle")]
    public string BillingCycle { get; set; }

    [JsonPropertyName("nextDueDate")]
    public DateTime? NextDueDate { get; set; }

    [JsonPropertyName("nextChargeAmount")]
    public decimal? NextChargeAmount { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; }

    [JsonPropertyName("card")]
    public SavedCardInfo Card { get; set; }

    [JsonPropertyName("scheduledPlanKey")]
    public string ScheduledPlanKey { get; set; }

    [JsonPropertyName("cancelAtPeriodEnd")]
    public bool CancelAtPeriodEnd { get; set; }

    /// <summary>True while a renewal is unpaid but still inside the tolerance.</summary>
    [JsonPropertyName("overdue")]
    public bool Overdue { get; set; }

    /// <summary>
    /// Order awaiting payment that needs attention. Renewals due later than the notice window
    /// (<c>Payments:RenewalNoticeDays</c>) are not included: they are the next charge (<see cref="NextChargeOrderId"/>).
    /// </summary>
    [JsonPropertyName("pendingOrderId")]
    public long? PendingOrderId { get; set; }

    /// <summary>Renewal already generated that pays the next monthly charge (can be paid in advance); <c>null</c> otherwise.</summary>
    [JsonPropertyName("nextChargeOrderId")]
    public long? NextChargeOrderId { get; set; }

    [JsonPropertyName("usage")]
    public PlanUsageInfo Usage { get; set; }

    [JsonPropertyName("limits")]
    public PlanLimitsInfo Limits { get; set; }
}

public class SubscriptionResult : StatusResult
{
    [JsonPropertyName("subscription")]
    public SubscriptionInfo Subscription { get; set; }
}

/// <summary>Answer of <c>GET api/Billing/plan/preview?planKey=</c>.</summary>
public class PlanPreviewInfo
{
    [JsonPropertyName("planKey")]
    public string PlanKey { get; set; }

    /// <summary><see cref="PlanChangeKinds"/>.</summary>
    [JsonPropertyName("changeKind")]
    public string ChangeKind { get; set; }

    [JsonPropertyName("listAmount")]
    public decimal ListAmount { get; set; }

    [JsonPropertyName("prorationCredit")]
    public decimal ProrationCredit { get; set; }

    [JsonPropertyName("prorationDays")]
    public int ProrationDays { get; set; }

    [JsonPropertyName("totalAmount")]
    public decimal TotalAmount { get; set; }

    [JsonPropertyName("minimumApplied")]
    public bool MinimumApplied { get; set; }

    [JsonPropertyName("effectiveAt")]
    public DateTime? EffectiveAt { get; set; }

    [JsonPropertyName("nextChargeAmount")]
    public decimal? NextChargeAmount { get; set; }

    [JsonPropertyName("nextChargeDate")]
    public DateTime? NextChargeDate { get; set; }
}

public class PlanPreviewResult : StatusResult
{
    [JsonPropertyName("preview")]
    public PlanPreviewInfo Preview { get; set; }
}

/// <summary>Order of the history (<c>GET api/Billing/orders</c>).</summary>
public class OrderInfo
{
    [JsonPropertyName("orderId")]
    public long OrderId { get; set; }

    /// <summary><see cref="OrderKinds"/>.</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    [JsonPropertyName("planKey")]
    public string PlanKey { get; set; }

    [JsonPropertyName("amount")]
    public decimal Amount { get; set; }

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; }

    /// <summary><see cref="CheckoutStatuses"/>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("dueDate")]
    public DateTime? DueDate { get; set; }

    [JsonPropertyName("paidAt")]
    public DateTime? PaidAt { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }

    /// <summary>Pending renewal due later than the notice window: next charge, not a pending payment.</summary>
    [JsonPropertyName("upcoming")]
    public bool Upcoming { get; set; }

    /// <summary>True when <c>POST api/Billing/orders/{id}/cancel</c> accepts this order.</summary>
    [JsonPropertyName("canCancel")]
    public bool CanCancel { get; set; }
}

public class OrderListResult : StatusResult
{
    [JsonPropertyName("items")]
    public IList<OrderInfo> Items { get; set; } = new List<OrderInfo>();

    [JsonPropertyName("hasMore")]
    public bool HasMore { get; set; }
}

/// <summary>Billing data of the owner (<c>GET/PUT api/Billing/profile</c>); the CPF/CNPJ is masked on read.</summary>
public class BillingProfileInfo
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("cpfCnpj")]
    public string CpfCnpj { get; set; }
}

public static class SubscriptionStatuses
{
    public const string PENDING = "pending";
    public const string ACTIVE = "active";
    public const string OVERDUE = "overdue";
    public const string CANCELED = "canceled";
    public const string REPLACED = "replaced";
    public const string FAILED = "failed";
}

public static class PlanChangeKinds
{
    public const string UPGRADE = "upgrade";
    public const string DOWNGRADE = "downgrade";
    public const string SAME = "same";
}

public static class OrderKinds
{
    public const string SUBSCRIPTION = "subscription";
    public const string RENEWAL = "renewal";
    public const string UPGRADE = "upgrade";
}

/// <summary>Status of an order as shown to the user (skill <c>pagamento-asaas</c>).</summary>
public static class CheckoutStatuses
{
    public const string NOT_CHARGED = "not_charged";
    public const string PENDING = "pending";
    public const string PAID = "paid";
    public const string REFUSED = "refused";
    public const string EXPIRED = "expired";
    public const string CANCELED = "canceled";
    public const string REFUNDED = "refunded";
    public const string REVIEW = "review";
}
