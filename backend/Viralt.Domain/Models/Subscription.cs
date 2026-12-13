namespace Viralt.Domain.Models;

/// <summary>Stored status of a subscription (<c>subscriptions.status</c>, skill <c>pagamento-asaas</c>).</summary>
public enum SubscriptionStatus : short
{
    /// <summary>Created, waiting for the first payment.</summary>
    Pending = 1,
    /// <summary>First payment confirmed; renews every period.</summary>
    Active = 2,
    /// <summary>Renewal overdue without payment (the plan stays during the tolerance).</summary>
    Overdue = 3,
    /// <summary>Canceled by the owner, change to the free plan or refund.</summary>
    Canceled = 4,
    /// <summary>Replaced by another one (upgrade).</summary>
    Replaced = 5,
    /// <summary>First payment refused, expired or canceled, or failure at the provider.</summary>
    Failed = 6
}

/// <summary>
/// Monthly subscription of a paid plan of the account (table <c>subscriptions</c>, feature 017,
/// data-model). At most one subscription in force (Active/Overdue) per user (unique partial index).
/// </summary>
public class Subscription
{
    public const string CYCLE_MONTHLY = "monthly";

    public long SubscriptionId { get; set; }
    public long UserId { get; set; }
    public string PlanKey { get; set; }
    public string BillingCycle { get; set; } = CYCLE_MONTHLY;
    /// <summary>Full price of the cycle (the upgrade discount is only on the first charge).</summary>
    public decimal Value { get; set; }
    public string PaymentMethod { get; set; }
    public string CardBrand { get; set; }
    public string CardLast4 { get; set; }
    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Pending;
    public string GatewaySubscriptionId { get; set; }
    public DateTime? CurrentPeriodStart { get; set; }
    public DateTime? CurrentPeriodEnd { get; set; }
    public DateTime? NextDueDate { get; set; }
    /// <summary>Downgrade (or free plan) scheduled for the end of the period.</summary>
    public string ScheduledPlanKey { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public DateTime? OverdueSince { get; set; }
    public short OverdueNotices { get; set; }
    public DateTime? CanceledAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public virtual User User { get; set; }

    /// <summary>Active or overdue: the subscription in force of the account.</summary>
    public bool IsInForce => Status is SubscriptionStatus.Active or SubscriptionStatus.Overdue;
}
