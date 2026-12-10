using System.ComponentModel;
using System.Globalization;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Prize tools: list (GraphQL), create, update (patch), delete.</summary>
[McpServerToolType]
public sealed class PrizeTools : ToolBase
{
    public PrizeTools(ViraltApiClient api, ILogger<PrizeTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "prizes_list", Title = "List prizes", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the prizes of a campaign ordered by sortOrder (prizeId, title, description, image key and imageUrl, quantity, prizeType, minEntriesRequired). " +
                 "The coupon code is not included. Paged.")]
    public Task<CallToolResult> PrizesList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var (s, t) = Paging.Normalize(skip, take);
        var prizes = await ListAsync(campaignId, cancellationToken);
        var page = Paging.FromArray(prizes, s, t);
        return ToolResults.Ok(page, PageText(page, "prizes"));
    });

    [McpServerTool(Name = "prize_create", Title = "Create prize", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Adds a prize to a campaign. Example: title \"JBL Tune 520BT headphone\", quantity 1, prizeType 0. " +
                 "For a picture, upload it first with image_upload_campaign and pass the returned key in image. Returns the saved prize.")]
    public Task<CallToolResult> PrizeCreate(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Prize name, e.g. \"iPhone 16\".")] string title,
        [Description("Description (optional).")] string? description = null,
        [Description("How many units (default 1).")] int quantity = 1,
        [Description("Type: 0 physical (default), 1 digital, 2 coupon.")] int prizeType = 0,
        [Description("Coupon code delivered to the winner (type 2). Not shown by prizes_list.")] string? couponCode = null,
        [Description("Image key returned by image_upload_campaign (optional).")] string? image = null,
        [Description("Position in the list (0 = first; default 0).")] int sortOrder = 0,
        [Description("Minimum points to be eligible for this prize (default 0).")] int minEntriesRequired = 0,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        RequireText(title, nameof(title));

        var body = new JsonObject
        {
            ["campaignId"] = campaignId,
            ["title"] = title.Trim(),
            ["description"] = description,
            ["image"] = image,
            ["quantity"] = quantity,
            ["prizeType"] = prizeType.ToString(CultureInfo.InvariantCulture),
            ["couponCode"] = couponCode,
            ["sortOrder"] = sortOrder,
            ["minEntriesRequired"] = minEntriesRequired
        };
        var saved = await Api.PostJsonAsync(ApiRoutes.PRIZE_INSERT, body, cancellationToken);
        return ToolResults.Ok(saved, $"Prize {saved?["prizeId"]} \"{saved?["title"]}\" added to campaign {campaignId}.");
    });

    [McpServerTool(Name = "prize_update", Title = "Update prize", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Changes a prize (patch): send only what changes; the tool reads the current prize and saves it whole. Fields not informed (coupon code included) keep their value.")]
    public Task<CallToolResult> PrizeUpdate(
        [Description("Prize id (from prizes_list).")] long prizeId,
        [Description("New name (optional).")] string? title = null,
        [Description("New description (optional; empty string clears it).")] string? description = null,
        [Description("New quantity (optional).")] int? quantity = null,
        [Description("New type: 0 physical, 1 digital, 2 coupon (optional).")] int? prizeType = null,
        [Description("New coupon code (optional).")] string? couponCode = null,
        [Description("New image key from image_upload_campaign (optional; empty string removes the image).")] string? image = null,
        [Description("New position (optional).")] int? sortOrder = null,
        [Description("New minimum points to be eligible (optional).")] int? minEntriesRequired = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(prizeId, nameof(prizeId));

        var patch = new JsonObject();
        if (title != null) patch["title"] = title.Trim();
        if (description != null) patch["description"] = description;
        if (quantity.HasValue) patch["quantity"] = quantity.Value;
        if (prizeType.HasValue) patch["prizeType"] = prizeType.Value;
        if (couponCode != null) patch["couponCode"] = couponCode;
        if (image != null) patch["image"] = image;
        if (sortOrder.HasValue) patch["sortOrder"] = sortOrder.Value;
        if (minEntriesRequired.HasValue) patch["minEntriesRequired"] = minEntriesRequired.Value;
        if (patch.Count == 0)
            throw ViraltApiException.InvalidArgument("Inform at least one field to change.");

        // Full prize of the owner (couponCode included), so the update keeps every field not informed.
        var current = await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.PRIZE_GET, prizeId), cancellationToken) as JsonObject
            ?? throw ViraltApiException.NotFound("Prêmio não encontrado (ou não pertence a esta conta).");

        var body = JsonPatch.Apply((JsonObject)current.DeepClone(), patch)
            .Without("imageUrl")
            .NumberToString("prizeType", "0")
            .Default("minEntriesRequired", 0);
        body["prizeId"] = prizeId;
        var saved = await Api.PostJsonAsync(ApiRoutes.PRIZE_UPDATE, body, cancellationToken);
        return ToolResults.Ok(saved, $"Prize {prizeId} updated ({string.Join(", ", patch.Select(p => p.Key))}).");
    });

    [McpServerTool(Name = "prize_delete", Title = "Delete prize", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: deletes a prize (and its image when no longer used). Cannot be undone: confirm with the user first.")]
    public Task<CallToolResult> PrizeDelete(
        [Description("Prize id (from prizes_list).")] long prizeId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(prizeId, nameof(prizeId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.PRIZE_DELETE, prizeId), cancellationToken);
        return ToolResults.Ok(result, $"Prize {prizeId} deleted.");
    });

    /// <summary>Prizes of an owned campaign (NOT_FOUND when the campaign is missing or of another owner).</summary>
    private async Task<JsonArray> ListAsync(long campaignId, CancellationToken cancellationToken)
    {
        var data = await Api.GraphQLAsync(GraphQLQueries.PRIZES_BY_CAMPAIGN,
            new Dictionary<string, object?> { ["campaignId"] = campaignId }, cancellationToken);
        EnsureCampaignOwned(data);
        return data["prizesByCampaign"] as JsonArray ?? new JsonArray();
    }
}
