using System;
using System.Collections.Generic;
using System.Linq;

namespace Viralt.DTO.Billing;

/// <summary>
/// One plan of the catalog (feature 017, FR-002). <c>null</c> limits mean unlimited.
/// </summary>
public sealed class PlanDefinition
{
    public string Key { get; init; }
    public string Name { get; init; }
    /// <summary>Monthly price in BRL.</summary>
    public decimal Price { get; init; }
    /// <summary>Campaigns of the owner (<c>null</c> = unlimited).</summary>
    public int? MaxCampaigns { get; init; }
    /// <summary>Brands of the owner (<c>null</c> = unlimited).</summary>
    public int? MaxBrands { get; init; }
    /// <summary>Team (feature 016) included; when included it is unlimited.</summary>
    public bool Team { get; init; }
    /// <summary>Every social action in the tasks; otherwise only the "visit" level (<see cref="PlanCatalog.PaidSocialEntryTypes"/> blocked).</summary>
    public bool AllSocialActions { get; init; }
    /// <summary>MCP server with personal access tokens (feature 013).</summary>
    public bool Mcp { get; init; }
    /// <summary>"Feito com Viralt" badge on public pages, widget and participant e-mails.</summary>
    public bool ViraltBadge { get; init; }
    /// <summary>Recommended plan of the pricing table.</summary>
    public bool Highlight { get; init; }
    /// <summary>Position in the catalog (also the upgrade order).</summary>
    public int Order { get; init; }

    public bool IsPaid => Price > 0;
}

/// <summary>
/// Single source of the plans, prices and limits (feature 017, FR-003): the pricing table, the limit
/// checks and the charges all read from here. Prices change with a deploy (research R2).
/// </summary>
public static class PlanCatalog
{
    public const string FREE = "free";
    public const string BASIC = "basic";
    public const string BUSINESS = "business";
    public const string ENTERPRISE = "enterprise";

    /// <summary>
    /// Entry action types (<c>EntryActionType</c>) above the "visit" level of a social network, blocked on
    /// plans without <see cref="PlanDefinition.AllSocialActions"/>: Instagram follow (2), like (53),
    /// comment (54), tag friends (55), share (56) and publish post (57). Visit links and 52 stay allowed.
    /// </summary>
    public static readonly IReadOnlySet<int> PaidSocialEntryTypes = new HashSet<int> { 2, 53, 54, 55, 56, 57 };

    public static readonly PlanDefinition Free = new()
    {
        Key = FREE, Name = "Gratuito", Price = 0.00m, MaxCampaigns = 1, MaxBrands = 1,
        Team = false, AllSocialActions = false, Mcp = false, ViraltBadge = true, Highlight = false, Order = 0
    };

    public static readonly PlanDefinition Basic = new()
    {
        Key = BASIC, Name = "Basic", Price = 49.90m, MaxCampaigns = 10, MaxBrands = 3,
        Team = true, AllSocialActions = true, Mcp = false, ViraltBadge = false, Highlight = false, Order = 1
    };

    public static readonly PlanDefinition Business = new()
    {
        Key = BUSINESS, Name = "Business", Price = 99.90m, MaxCampaigns = null, MaxBrands = 10,
        Team = true, AllSocialActions = true, Mcp = true, ViraltBadge = false, Highlight = true, Order = 2
    };

    public static readonly PlanDefinition Enterprise = new()
    {
        Key = ENTERPRISE, Name = "Enterprise", Price = 199.90m, MaxCampaigns = null, MaxBrands = null,
        Team = true, AllSocialActions = true, Mcp = true, ViraltBadge = false, Highlight = false, Order = 3
    };

    /// <summary>Every plan, cheapest first.</summary>
    public static readonly IReadOnlyList<PlanDefinition> All = new[] { Free, Basic, Business, Enterprise };

    /// <summary>True when <paramref name="key"/> is a plan of the catalog (case-insensitive).</summary>
    public static bool Exists(string key) => Find(key) != null;

    /// <summary>Plan of <paramref name="key"/> or <c>null</c> when unknown.</summary>
    public static PlanDefinition Find(string key) =>
        string.IsNullOrWhiteSpace(key)
            ? null
            : All.FirstOrDefault(p => string.Equals(p.Key, key.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Plan of <paramref name="key"/>; unknown or empty keys fall back to <see cref="Free"/>.</summary>
    public static PlanDefinition Get(string key) => Find(key) ?? Free;

    /// <summary>Cheapest plan that satisfies <paramref name="predicate"/> (the plan that unlocks a limit).</summary>
    public static PlanDefinition Cheapest(Func<PlanDefinition, bool> predicate) =>
        All.FirstOrDefault(predicate);

    /// <summary>True when <paramref name="entryType"/> needs a plan with every social action.</summary>
    public static bool RequiresPaidPlan(int entryType) => PaidSocialEntryTypes.Contains(entryType);

    /// <summary>True when the plan accepts <paramref name="entryType"/> in a task.</summary>
    public static bool AllowsEntryType(PlanDefinition plan, int entryType) =>
        plan.AllSocialActions || !RequiresPaidPlan(entryType);
}
