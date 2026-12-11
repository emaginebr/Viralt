using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Numbers of the account and of a campaign (GraphQL <c>dashboardAnalytics</c> / <c>campaignAnalytics</c>) and the
/// performance of a campaign (feature 015, REST <c>api/Campaign/performance/{campaignId}</c>).
/// </summary>
[McpServerToolType]
public sealed class AnalyticsTools : ToolBase
{
    public AnalyticsTools(ViraltApiClient api, ILogger<AnalyticsTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "dashboard_get_analytics", Title = "Account analytics", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Totals of the whole account: activeCampaigns (status 2), totalParticipantsAll and totalEntriesAll (sum of participants' points).")]
    public Task<CallToolResult> DashboardGetAnalytics(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var data = await Api.GraphQLAsync(GraphQLQueries.DASHBOARD_ANALYTICS, null, cancellationToken);
        var analytics = data["dashboardAnalytics"]?.DeepClone() as JsonObject ?? new JsonObject();
        return ToolResults.Ok(analytics,
            $"{analytics["activeCampaigns"]} active campaigns, {analytics["totalParticipantsAll"]} participants, {analytics["totalEntriesAll"]} points in total.");
    });

    [McpServerTool(Name = "campaign_get_analytics", Title = "Campaign analytics", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Numbers of one campaign: totalParticipants, totalEntries (points), totalViews, conversionRate (% of views that registered) and referralCount.")]
    public Task<CallToolResult> CampaignGetAnalytics(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var data = await Api.GraphQLAsync(GraphQLQueries.CAMPAIGN_ANALYTICS,
            new Dictionary<string, object?> { ["campaignId"] = campaignId }, cancellationToken);
        var campaign = FirstOrNotFound(data, "campaignById", "Campanha não encontrada (ou não pertence a esta conta).");

        var analytics = data["campaignAnalytics"]?.DeepClone() as JsonObject ?? new JsonObject();
        analytics["campaignId"] = campaignId;
        return ToolResults.Ok(analytics,
            $"Campaign {campaignId} \"{campaign["title"]}\": {analytics["totalParticipants"]} participants, {analytics["totalEntries"]} points, " +
            $"{analytics["totalViews"]} views, conversion {analytics["conversionRate"]}%, {analytics["referralCount"]} referrals.");
    });

    [McpServerTool(Name = "campaign_get_performance", Title = "Campaign performance", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Gets the performance of a campaign of the account: new participants per day (in the campaign time zone, zero days included) " +
                 "and, for every entry method, approved completions, points and distinct participants, ordered from the best to the worst. " +
                 "Disqualified participants and pending/rejected submissions are not counted.")]
    public Task<CallToolResult> CampaignGetPerformance(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var node = await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.CAMPAIGN_PERFORMANCE, campaignId), cancellationToken);
        var performance = (node as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        performance.Without("sucesso", "mensagem", "erros");

        var days = performance["daily"] as JsonArray;
        var entries = performance["entries"] as JsonArray;
        var period = performance["from"] is null
            ? "no registrations yet"
            : $"{performance["from"]} to {performance["to"]} ({days?.Count ?? 0} days, {performance["timezone"]})";
        var best = entries?.OfType<JsonObject>().FirstOrDefault();
        var bestText = best == null ? "no entry methods" : $"best entry method \"{best["title"]}\" with {best["completions"]} completions";
        return ToolResults.Ok(performance,
            $"Campaign {campaignId}: {performance["totalParticipants"]} participants, {period}; {bestText}.");
    });
}
