using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Moderation: files/proofs sent to moderated tasks (upload file 5, manual purchase 16; feature 009)
/// and gallery submissions (UGC, <c>api/Submission</c>).
/// </summary>
[McpServerToolType]
public sealed class SubmissionTools : ToolBase
{
    /// <summary>Largest submission file returned through MCP (same as the upload limit, research R7).</summary>
    public const int MAX_FILE_BYTES = 10 * 1024 * 1024;

    public SubmissionTools(ViraltApiClient api, ILogger<SubmissionTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "entry_submissions_list", Title = "List task submissions", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the files and proofs of purchase sent to the moderated tasks (upload file 5, manual purchase 16) of a campaign, newest first: " +
                 "clientEntryId, clientId, clientName, clientEmail, entryId, entryTitle, status (1 approved, 2 pending, 3 rejected), orderNumber, " +
                 "fileContentType, submittedAt, reviewedAt, rejectionReason. Paged.")]
    public Task<CallToolResult> EntrySubmissionsList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Optional status filter: 1 approved, 2 pending, 3 rejected.")] int? status = null,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        if (status is not (null or 1 or 2 or 3))
            throw ViraltApiException.InvalidArgument("status must be 1 (approved), 2 (pending) or 3 (rejected).");

        var (s, t) = Paging.Normalize(skip, take);
        var path = ApiRoutes.Format(ApiRoutes.CLIENT_SUBMISSIONS, campaignId) + (status.HasValue ? $"?status={status.Value}" : string.Empty);
        var list = await Api.GetJsonAsync(path, cancellationToken) as JsonArray;
        var page = Paging.FromArray(list, s, t);
        return ToolResults.Ok(page, PageText(page, "submissions"));
    });

    [McpServerTool(Name = "entry_submission_get_file", Title = "Get submission file", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Returns the private file of a task submission (image or PDF, up to 10 MB) as embedded content, so it can be checked before approving. " +
                 "The file never gets a public URL.")]
    public Task<CallToolResult> EntrySubmissionGetFile(
        [Description("Submission id (clientEntryId from entry_submissions_list).")] long clientEntryId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(clientEntryId, nameof(clientEntryId));
        var file = await Api.GetFileAsync(ApiRoutes.Format(ApiRoutes.CLIENT_SUBMISSION_FILE, clientEntryId), MAX_FILE_BYTES, cancellationToken);

        ContentBlock block = file.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            ? ImageContentBlock.FromBytes(file.Content, file.ContentType)
            : new EmbeddedResourceBlock
            {
                Resource = BlobResourceContents.FromBytes(file.Content, $"viralt://submission-file/{clientEntryId}", file.ContentType)
            };

        var structured = new JsonObject
        {
            ["clientEntryId"] = clientEntryId,
            ["contentType"] = file.ContentType,
            ["sizeBytes"] = file.Content.Length
        };
        var result = ToolResults.Ok(structured, $"File of submission {clientEntryId} ({file.ContentType}, {file.Content.Length} bytes).");
        result.Content.Add(block);
        return result;
    });

    [McpServerTool(Name = "entry_submission_approve", Title = "Approve task submission", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Approves a pending task submission: the participant earns the current points of the task. " +
                 "Already reviewed → SUBMISSION_ALREADY_REVIEWED; task deleted → SUBMISSION_ENTRY_DELETED. Returns the updated submission.")]
    public Task<CallToolResult> EntrySubmissionApprove(
        [Description("Submission id (clientEntryId from entry_submissions_list).")] long clientEntryId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(clientEntryId, nameof(clientEntryId));
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.CLIENT_SUBMISSION_APPROVE, clientEntryId), null, cancellationToken);
        return ToolResults.Ok(result, $"Submission {clientEntryId} approved.");
    });

    [McpServerTool(Name = "entry_submission_reject", Title = "Reject task submission", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: rejects a pending task submission (no points). The participant sees the optional reason and can send again. Confirm with the user first.")]
    public Task<CallToolResult> EntrySubmissionReject(
        [Description("Submission id (clientEntryId from entry_submissions_list).")] long clientEntryId,
        [Description("Optional reason shown to the participant (up to 300 characters).")] string? reason = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(clientEntryId, nameof(clientEntryId));
        var trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        var body = new JsonObject { ["reason"] = trimmed };
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.CLIENT_SUBMISSION_REJECT, clientEntryId), body, cancellationToken);
        return ToolResults.Ok(result, $"Submission {clientEntryId} rejected.");
    });

    [McpServerTool(Name = "gallery_submissions_list", Title = "List gallery submissions", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the gallery (UGC) submissions of a campaign: submissionId, clientId, fileUrl, fileType, caption, status, voteCount, judgeScore, submittedAt. Paged.")]
    public Task<CallToolResult> GallerySubmissionsList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var (s, t) = Paging.Normalize(skip, take);
        var result = await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.SUBMISSION_LIST, campaignId), cancellationToken);
        var page = Paging.FromArray(result?["submissions"] as JsonArray, s, t);
        return ToolResults.Ok(page, PageText(page, "gallery submissions"));
    });

    [McpServerTool(Name = "gallery_submission_moderate", Title = "Moderate gallery submission", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Approves (status 1) or rejects (status 2) a gallery submission. Returns the updated submission.")]
    public Task<CallToolResult> GallerySubmissionModerate(
        [Description("Gallery submission id (submissionId from gallery_submissions_list).")] long submissionId,
        [Description("1 approve, 2 reject.")] int status,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(submissionId, nameof(submissionId));
        if (status is not (1 or 2))
            throw ViraltApiException.InvalidArgument("status must be 1 (approve) or 2 (reject).");

        var body = new Viralt.DTO.Campaign.ModerateSubmissionRequest { SubmissionId = submissionId, Status = status };
        var result = await Api.PostJsonAsync(ApiRoutes.SUBMISSION_MODERATE, body, cancellationToken);
        var updated = (result?["submissions"] as JsonArray)?.FirstOrDefault()?.DeepClone() ?? result;
        return ToolResults.Ok(updated, $"Gallery submission {submissionId} {(status == 1 ? "approved" : "rejected")}.");
    });
}
