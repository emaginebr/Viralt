using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Plan tools (feature 017, specs/017-asaas-plans/contracts/mcp-tools.md). Read only: paying, changing or
/// cancelling the plan happens only in the Viralt panel (interactive session).
/// </summary>
[McpServerToolType]
public sealed class BillingTools : ToolBase
{
    public BillingTools(ViraltApiClient api, ILogger<BillingTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "billing_plans_list", Title = "List plans", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Plans of Viralt with monthly price in BRL and limits: plans [{ key (free|basic|business|enterprise), name, price, highlight, " +
                 "limits { campaigns, brands (null = unlimited), team, allSocialActions, mcp, viraltBadge } }] and payments " +
                 "{ enabled, methods, minimumChargeBrl }. When an action answers PLAN_LIMIT_REACHED, use this list to tell the user which plan " +
                 "unlocks it; upgrading and paying are done only in the Viralt panel.")]
    public Task<CallToolResult> BillingPlansList(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var result = await Api.GetJsonAsync(ApiRoutes.BILLING_PLANS, cancellationToken) as JsonObject ?? new JsonObject();
        var plans = result["plans"] as JsonArray ?? new JsonArray();
        var summary = string.Join("; ", plans.OfType<JsonObject>().Select(p => $"{p["name"]} R$ {p["price"]}"));
        return ToolResults.Ok(new JsonObject
        {
            ["plans"] = plans.DeepClone(),
            ["payments"] = result["payments"]?.DeepClone()
        }, $"{plans.Count} plans: {summary}.");
    });

    [McpServerTool(Name = "billing_subscription_get", Title = "Get plan and subscription", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Plan of the account and its subscription: subscription { planKey, planName, planRenewsAt (paid until, UTC), status " +
                 "(null without subscription, else pending|active|overdue|canceled), nextDueDate, nextChargeAmount (BRL), paymentMethod (pix|boleto|credit_card), card " +
                 "{ brand, last4 }, scheduledPlanKey (downgrade at the next renewal), cancelAtPeriodEnd, overdue, pendingOrderId (order awaiting " +
                 "payment that needs attention; a renewal due more than a few days ahead is not included), nextChargeOrderId (renewal already " +
                 "generated for the next monthly charge, null otherwise; nextDueDate and nextChargeAmount come from it), " +
                 "usage { campaigns, brands, members }, limits }. Paying, changing or cancelling the plan is done only in the Viralt panel.")]
    public Task<CallToolResult> BillingSubscriptionGet(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var result = await Api.GetJsonAsync(ApiRoutes.BILLING_SUBSCRIPTION, cancellationToken) as JsonObject ?? new JsonObject();
        var subscription = result["subscription"] as JsonObject ?? new JsonObject();
        var renews = subscription["planRenewsAt"] is JsonNode r ? $", paid until {r}" : string.Empty;
        return ToolResults.Ok(new JsonObject { ["subscription"] = subscription.DeepClone() },
            $"Plan {subscription["planName"]} (status {subscription["status"]}{renews}).");
    });

    [McpServerTool(Name = "billing_orders_list", Title = "List payments", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Payment history of the account, most recent first: items [{ orderId, kind (subscription|upgrade|renewal), planKey, " +
                 "amount (BRL), paymentMethod, status (pending|paid|refused|expired|canceled|refunded|review), " +
                 "dueDate, paidAt, createdAt, upcoming (pending renewal due more than a few days ahead: the next charge, not a pending payment), " +
                 "canCancel (the order can be cancelled; renewals never, they stop by cancelling the plan) }] and hasMore/nextSkip. Paged with skip/take (default 20, max 100).")]
    public Task<CallToolResult> BillingOrdersList(
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 20, max 100).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        var (s, t) = Paging.Normalize(skip, take, maxTake: 100, defaultTake: 20);
        var result = await Api.GetJsonAsync($"{ApiRoutes.BILLING_ORDERS}?skip={s}&take={t}", cancellationToken) as JsonObject ?? new JsonObject();
        var items = result["items"] as JsonArray ?? new JsonArray();
        var hasMore = result["hasMore"]?.GetValue<bool>() == true;
        var page = new JsonObject
        {
            ["items"] = items.DeepClone(),
            ["hasMore"] = hasMore,
            ["nextSkip"] = hasMore ? s + items.Count : null
        };
        return ToolResults.Ok(page, PageText(page, "payments"));
    });
}
