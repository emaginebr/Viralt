using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Participants (clients) of a campaign: lists, leaderboard, exports, answers, disqualify and delete.</summary>
[McpServerToolType]
public sealed class ParticipantTools : ToolBase
{
    public const int MAX_LEADERBOARD = 100;
    public const int DEFAULT_LEADERBOARD = 10;

    public ParticipantTools(ViraltApiClient api, ILogger<ParticipantTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "participants_list", Title = "List participants", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the participants of a campaign (clientId, name, createdAt, totalEntries = points, emailVerified, isWinner, isDisqualified, referral data, country). " +
                 "E-mail and phone are not included (use participants_export). Optional filters and ordering. Paged.")]
    public Task<CallToolResult> ParticipantsList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Optional text contained in the name (case-sensitive).")] string? search = null,
        [Description("Optional: only winners (true) or only non-winners (false).")] bool? isWinner = null,
        [Description("Optional: only disqualified (true) or only valid participants (false).")] bool? isDisqualified = null,
        [Description("Optional: only participants with confirmed (true) or unconfirmed (false) e-mail.")] bool? emailVerified = null,
        [Description("Ordering: \"recent\" (newest registration first, default) or \"points\" (most points first).")] string? orderBy = null,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var order = (orderBy ?? "recent").Trim().ToLowerInvariant() switch
        {
            "recent" or "" => GraphQLQueries.ClientOrder.Recent,
            "points" => GraphQLQueries.ClientOrder.Points,
            _ => throw ViraltApiException.InvalidArgument("orderBy must be \"recent\" or \"points\".")
        };
        var (s, t) = Paging.Normalize(skip, take);
        var page = await QueryAsync(campaignId, search, isWinner, isDisqualified, emailVerified, order, s, t, cancellationToken);
        return ToolResults.Ok(page, PageText(page, "participants"));
    });

    [McpServerTool(Name = "participant_get", Title = "Get participant", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Gets one participant by id (same fields as participants_list; e-mail and phone are not included).")]
    public Task<CallToolResult> ParticipantGet(
        [Description("Participant id (clientId from participants_list).")] long clientId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(clientId, nameof(clientId));
        var data = await Api.GraphQLAsync(GraphQLQueries.CLIENT_BY_ID,
            new Dictionary<string, object?> { ["id"] = clientId }, cancellationToken);
        var client = FirstOrNotFound(data, "clientById", "Participante não encontrado (ou não pertence a esta conta).");
        return ToolResults.Ok(client.DeepClone(), $"Participant {clientId} \"{client["name"]}\": {client["totalEntries"]} points.");
    });

    [McpServerTool(Name = "participants_leaderboard", Title = "Participants leaderboard", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Ranking of a campaign: participants with the most points (totalEntries) first, disqualified participants excluded; ties by oldest registration.")]
    public Task<CallToolResult> ParticipantsLeaderboard(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("How many positions (default 10, max 100).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var (_, t) = Paging.Normalize(0, take, MAX_LEADERBOARD, DEFAULT_LEADERBOARD);
        var page = await QueryAsync(campaignId, null, null, false, null, GraphQLQueries.ClientOrder.Points, 0, t, cancellationToken);

        var position = 0;
        foreach (var item in (page["items"] as JsonArray ?? new JsonArray()).OfType<JsonObject>())
            item["position"] = ++position;

        return ToolResults.Ok(page, $"Top {position} of {page["totalCount"]} valid participants.");
    });

    [McpServerTool(Name = "participants_export", Title = "Export participants (CSV)", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Exports every participant of a campaign as CSV text (ClientId, Name, Email, Phone, Birthday, CreatedAt, TotalEntries, EmailVerified, IsWinner, " +
                 "IsDisqualified, ReferralToken, ReferredByClientId, IpAddress, CountryCode). Contains personal data: share it only with the account owner. Personal data: owner or team member with write permission only (reader → ACCESS_WRITE_REQUIRED).")]
    public Task<CallToolResult> ParticipantsExport(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Export format: only \"csv\" (default).")] string? format = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        if (!string.IsNullOrWhiteSpace(format) && !string.Equals(format.Trim(), "csv", StringComparison.OrdinalIgnoreCase))
            throw ViraltApiException.InvalidArgument("format must be \"csv\".");

        var csv = await Api.GetTextAsync(ApiRoutes.Format(ApiRoutes.CLIENT_EXPORT, campaignId) + "?format=csv", cancellationToken);
        return CsvResult(campaignId, $"participants-campaign-{campaignId}.csv", csv);
    });

    [McpServerTool(Name = "participant_disqualify", Title = "Disqualify participant", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: disqualifies a participant (excluded from draws and the leaderboard). Confirm with the user first. Personal data: owner or team member with write permission only (reader → ACCESS_WRITE_REQUIRED).")]
    public Task<CallToolResult> ParticipantDisqualify(
        [Description("Participant id (clientId from participants_list).")] long clientId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(clientId, nameof(clientId));
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.CLIENT_DISQUALIFY, clientId), null, cancellationToken);
        return ToolResults.Ok(result, $"Participant {clientId} disqualified.");
    });

    [McpServerTool(Name = "participant_delete", Title = "Delete participant", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: permanently deletes a participant and their data. Cannot be undone: confirm with the user first.")]
    public Task<CallToolResult> ParticipantDelete(
        [Description("Participant id (clientId from participants_list).")] long clientId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(clientId, nameof(clientId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.CLIENT_DELETE, clientId), cancellationToken);
        return ToolResults.Ok(result, $"Participant {clientId} deleted.");
    });

    [McpServerTool(Name = "answers_list", Title = "List task answers", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the answers participants gave to bonus question (7), secret code (8), crypto wallet (22) and survey (46) tasks: " +
                 "{ clientId, entryId, entryType, entryTitle, value, answers (survey), completedAt }. Paged. Personal data: owner or team member with write permission only (reader → ACCESS_WRITE_REQUIRED).")]
    public Task<CallToolResult> AnswersList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var (s, t) = Paging.Normalize(skip, take);
        var answers = await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.CLIENT_ANSWERS, campaignId), cancellationToken) as JsonArray;
        var page = Paging.FromArray(answers, s, t);
        return ToolResults.Ok(page, PageText(page, "answers"));
    });

    [McpServerTool(Name = "newsletter_export", Title = "Export newsletter consents (CSV)", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Exports the newsletter consents (task type 4) of a campaign as CSV text: Nome, E-mail, Data, Consentimento. Contains personal data. Personal data: owner or team member with write permission only (reader → ACCESS_WRITE_REQUIRED).")]
    public Task<CallToolResult> NewsletterExport(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var csv = await Api.GetTextAsync(ApiRoutes.Format(ApiRoutes.CLIENT_NEWSLETTER, campaignId), cancellationToken);
        return CsvResult(campaignId, $"newsletter-{campaignId}.csv", csv);
    });

    private async Task<JsonObject> QueryAsync(long campaignId, string? search, bool? isWinner, bool? isDisqualified,
        bool? emailVerified, GraphQLQueries.ClientOrder order, int skip, int take, CancellationToken cancellationToken)
    {
        var hasSearch = !string.IsNullOrWhiteSpace(search);
        var variables = new Dictionary<string, object?> { ["campaignId"] = campaignId };
        if (hasSearch) variables["search"] = search!.Trim();
        if (isWinner.HasValue) variables["isWinner"] = isWinner.Value;
        if (isDisqualified.HasValue) variables["isDisqualified"] = isDisqualified.Value;
        if (emailVerified.HasValue) variables["emailVerified"] = emailVerified.Value;

        var query = GraphQLQueries.ClientsByCampaign(hasSearch, isWinner.HasValue, isDisqualified.HasValue, emailVerified.HasValue, order);
        return await Api.GraphQLOffsetPageAsync(query, "clientsByCampaign", variables, skip, take, cancellationToken,
            EnsureCampaignOwned);
    }

    /// <summary>CSV as text content, with metadata (and the same text) in the structured content.</summary>
    private static CallToolResult CsvResult(long campaignId, string fileName, string csv)
    {
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
        var structured = new JsonObject
        {
            ["campaignId"] = campaignId,
            ["format"] = "csv",
            ["fileName"] = fileName,
            ["rowCount"] = Math.Max(0, lines - 1),
            ["content"] = csv
        };
        return ToolResults.Ok(structured, csv);
    }
}
