namespace Viralt.DTO.Billing;

/// <summary>Stable error codes of the plans and payments (feature 017, contracts/api-billing.md).</summary>
public static class BillingCodes
{
    /// <summary>403: action above the limit of the plan of the owner (<see cref="PlanLimitKinds"/>).</summary>
    public const string PLAN_LIMIT_REACHED = "PLAN_LIMIT_REACHED";
    /// <summary>402: credit card refused.</summary>
    public const string PAYMENT_REFUSED = "payment_refused";
    /// <summary>402: <c>PUT api/Billing/plan</c> to a more expensive plan (needs a payment).</summary>
    public const string PAYMENT_REQUIRED = "payment_required";
    /// <summary>400: no saved card to use.</summary>
    public const string SAVED_CARD_UNAVAILABLE = "saved_card_unavailable";
    /// <summary>503: payments disabled (no provider key).</summary>
    public const string PAYMENTS_UNAVAILABLE = "payments_unavailable";
    /// <summary>409: there is already a pending order for the same plan and method (body carries its payment).</summary>
    public const string PAYMENT_PENDING = "payment_pending";
    /// <summary>409: another subscription is waiting for its first payment (body carries <c>pendingOrderId</c>), or a payment is in progress.</summary>
    public const string SUBSCRIPTION_PENDING = "subscription_pending";
    /// <summary>400: the payer data (name, CPF/CNPJ) is missing: <c>PUT api/Billing/profile</c> first.</summary>
    public const string BILLING_PROFILE_REQUIRED = "billing_profile_required";
}

/// <summary>Values of <c>limit</c> in the 403 <see cref="BillingCodes.PLAN_LIMIT_REACHED"/> answer.</summary>
public static class PlanLimitKinds
{
    public const string CAMPAIGNS = "campaigns";
    public const string BRANDS = "brands";
    public const string TEAM = "team";
    public const string MCP = "mcp";
    public const string SOCIAL = "social";
}
