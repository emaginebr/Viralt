using System.Collections.Generic;
using System.Text.Json.Serialization;
using Viralt.DTO.Domain;

namespace Viralt.DTO.Billing;

/// <summary>Limits of a plan (<c>null</c> = unlimited).</summary>
public class PlanLimitsInfo
{
    [JsonPropertyName("campaigns")]
    public int? Campaigns { get; set; }

    [JsonPropertyName("brands")]
    public int? Brands { get; set; }

    [JsonPropertyName("team")]
    public bool Team { get; set; }

    [JsonPropertyName("allSocialActions")]
    public bool AllSocialActions { get; set; }

    [JsonPropertyName("mcp")]
    public bool Mcp { get; set; }

    [JsonPropertyName("viraltBadge")]
    public bool ViraltBadge { get; set; }

    public static PlanLimitsInfo From(PlanDefinition plan) => new()
    {
        Campaigns = plan.MaxCampaigns,
        Brands = plan.MaxBrands,
        Team = plan.Team,
        AllSocialActions = plan.AllSocialActions,
        Mcp = plan.Mcp,
        ViraltBadge = plan.ViraltBadge
    };
}

/// <summary>Plan of the catalog as shown by the pricing table.</summary>
public class PlanInfo
{
    [JsonPropertyName("key")]
    public string Key { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    /// <summary>Monthly price in BRL.</summary>
    [JsonPropertyName("price")]
    public decimal Price { get; set; }

    [JsonPropertyName("highlight")]
    public bool Highlight { get; set; }

    [JsonPropertyName("limits")]
    public PlanLimitsInfo Limits { get; set; }

    public static PlanInfo From(PlanDefinition plan) => new()
    {
        Key = plan.Key,
        Name = plan.Name,
        Price = plan.Price,
        Highlight = plan.Highlight,
        Limits = PlanLimitsInfo.From(plan)
    };
}

/// <summary>Payment availability shown with the plans.</summary>
public class PaymentsAvailabilityInfo
{
    /// <summary>False when the payment provider is not configured: plans are shown, nothing is charged.</summary>
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; }

    /// <summary><see cref="PaymentMethods"/> accepted (<c>pix</c>, <c>boleto</c>, <c>credit_card</c>).</summary>
    [JsonPropertyName("methods")]
    public IList<string> Methods { get; set; } = new List<string>();

    [JsonPropertyName("minimumChargeBrl")]
    public decimal MinimumChargeBrl { get; set; }
}

/// <summary>Answer of <c>GET api/Billing/plans</c> (anonymous).</summary>
public class BillingPlansResult : StatusResult
{
    [JsonPropertyName("plans")]
    public IList<PlanInfo> Plans { get; set; } = new List<PlanInfo>();

    [JsonPropertyName("payments")]
    public PaymentsAvailabilityInfo Payments { get; set; }
}

/// <summary>Payment methods (no debit card, FR-005).</summary>
public static class PaymentMethods
{
    public const string PIX = "pix";
    public const string BOLETO = "boleto";
    public const string CREDIT_CARD = "credit_card";

    public static readonly IReadOnlyList<string> All = new[] { PIX, BOLETO, CREDIT_CARD };
}

/// <summary>403 <see cref="BillingCodes.PLAN_LIMIT_REACHED"/> answer.</summary>
public class PlanLimitResult : CodedStatusResult
{
    /// <summary><see cref="PlanLimitKinds"/>.</summary>
    [JsonPropertyName("limit")]
    public string Limit { get; set; }

    [JsonPropertyName("current")]
    public int? Current { get; set; }

    [JsonPropertyName("max")]
    public int? Max { get; set; }

    /// <summary>Cheapest plan key that unlocks the action.</summary>
    [JsonPropertyName("requiredPlan")]
    public string RequiredPlan { get; set; }
}
