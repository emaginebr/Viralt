using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.DTO.Campaign;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Winners: list, draw and notification by e-mail (the writes are destructive, FR-020).</summary>
[McpServerToolType]
public sealed class WinnerTools : ToolBase
{
    public WinnerTools(ViraltApiClient api, ILogger<WinnerTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "winners_list", Title = "List winners", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the winners of a campaign, most recent first: winnerId, clientId, prizeId, selectedAt, selectionMethod (1 weighted random, 2 leaderboard), notified, claimed. " +
                 "Use participant_get with clientId for the winner's name. Paged.")]
    public Task<CallToolResult> WinnersList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var (s, t) = Paging.Normalize(skip, take);
        var data = await Api.GraphQLAsync(GraphQLQueries.WINNERS_BY_CAMPAIGN,
            new Dictionary<string, object?> { ["campaignId"] = campaignId }, cancellationToken);
        EnsureCampaignOwned(data);
        var page = Paging.FromArray(data["winnersByCampaign"] as JsonArray, s, t);
        return ToolResults.Ok(page, PageText(page, "winners"));
    });

    [McpServerTool(Name = "winners_draw", Title = "Draw winners", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = false)]
    [Description("DESTRUCTIVE: draws winners among the valid participants (not disqualified, not already winners) and marks them as winners. " +
                 "selectionMethod 1 = random weighted by points, 2 = top of the leaderboard. Cannot be undone: confirm with the user first. Returns the new winners.")]
    public Task<CallToolResult> WinnersDraw(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("How many winners to draw (>= 1).")] int winnerCount,
        [Description("1 random weighted by points (default), 2 leaderboard (most points).")] int selectionMethod = 1,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        if (winnerCount < 1)
            throw ViraltApiException.InvalidArgument("winnerCount must be at least 1.");
        if (selectionMethod is not (1 or 2))
            throw ViraltApiException.InvalidArgument("selectionMethod must be 1 (random weighted) or 2 (leaderboard).");

        var body = new DrawRequest { WinnerCount = winnerCount, SelectionMethod = selectionMethod };
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.CAMPAIGN_DRAW, campaignId), body, cancellationToken);
        var drawn = (result?["winners"] as JsonArray)?.Count ?? 0;
        return ToolResults.Ok(result, drawn == 0
            ? $"No winner drawn for campaign {campaignId} (no eligible participants)."
            : $"{drawn} winner(s) drawn for campaign {campaignId}. Use winner_notify or winners_notify_all to e-mail them.");
    });

    [McpServerTool(Name = "winner_notify", Title = "Notify winner", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = true)]
    [Description("DESTRUCTIVE (sends an e-mail): notifies one winner by e-mail. Calling again sends another e-mail. Confirm with the user first.")]
    public Task<CallToolResult> WinnerNotify(
        [Description("Winner id (winnerId from winners_list).")] long winnerId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(winnerId, nameof(winnerId));
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.WINNER_NOTIFY, winnerId), null, cancellationToken);
        return ToolResults.Ok(result, $"Winner {winnerId} notified by e-mail.");
    });

    [McpServerTool(Name = "winners_notify_all", Title = "Notify all winners", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = true)]
    [Description("DESTRUCTIVE (sends e-mails): e-mails every winner of the campaign not notified yet. Returns { total, notificados, falhas [...] }. Confirm with the user first.")]
    public Task<CallToolResult> WinnersNotifyAll(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.WINNER_NOTIFY_ALL, campaignId), null, cancellationToken);
        return ToolResults.Ok(result,
            $"Winners of campaign {campaignId}: {result?["notificados"]} of {result?["total"]} notified, {(result?["falhas"] as JsonArray)?.Count ?? 0} failures.");
    });
}
