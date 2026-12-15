using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Campaign tools (contracts/mcp-tools.md): list, get, create, update (patch), publish, duplicate, delete.</summary>
[McpServerToolType]
public sealed class CampaignTools : ToolBase
{
    /// <summary>Same code as the API (feature 014): a campaign without brand.</summary>
    public const string BRAND_REQUIRED = "BRAND_REQUIRED";

    public CampaignTools(ViraltApiClient api, ILogger<CampaignTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "campaigns_list", Title = "List campaigns", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the campaigns of the account and of the teams it belongs to, newest first, with summary fields (campaignId, title, slug, status, " +
                 "isPublished, dates, totals, brand, owner, access { role, canWrite }). " +
                 "Optional filters: search, status and brandId (combined). Use the returned campaignId in the other tools. Paged: { items, totalCount, hasMore, nextSkip }.")]
    public Task<CallToolResult> CampaignsList(
        [Description("Optional text contained in the title or slug (case-sensitive), e.g. \"Natal\".")] string? search = null,
        [Description("Optional status filter: 0 draft, 1 scheduled, 2 active, 3 ended, 4 paused, 5 archived.")] int? status = null,
        [Description("Only campaigns of this brand (from brand_list).")] long? brandId = null,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        var (s, t) = Paging.Normalize(skip, take);
        var hasSearch = !string.IsNullOrWhiteSpace(search);
        var variables = new Dictionary<string, object?>();
        if (hasSearch)
            variables["search"] = search!.Trim();
        if (status.HasValue)
            variables["status"] = status.Value;
        if (brandId.HasValue)
        {
            RequirePositive(brandId.Value, nameof(brandId));
            variables["brandId"] = brandId.Value;
        }

        var page = await Api.GraphQLOffsetPageAsync(GraphQLQueries.CampaignsList(hasSearch, status.HasValue, brandId.HasValue), "campaigns",
            variables, s, t, cancellationToken);
        return ToolResults.Ok(page, PageText(page, "campaigns"));
    });

    [McpServerTool(Name = "campaign_get", Title = "Get campaign", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Gets one campaign of the account with all its settings plus its entry methods (campaignEntries, ordered by sortOrder), " +
                 "registration fields (campaignFields) and prizes. Inform campaignId or slug. The logo (logoImageUrl) is always the brand logo. " +
                 "The secret code of type 8 tasks and per-task stats are only in entries_list; password, geoCountries and welcome e-mail texts are never returned. " +
                 "owner/access/createdByUserId tell whose campaign it is and what the account can do (readers of a team cannot change it).")]
    public Task<CallToolResult> CampaignGet(
        [Description("Campaign id (from campaigns_list).")] long? campaignId = null,
        [Description("Campaign slug (public address /c/{slug}), used when campaignId is not informed.")] string? slug = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        JsonObject data;
        string root;
        if (campaignId is > 0)
        {
            data = await Api.GraphQLAsync(GraphQLQueries.CAMPAIGN_BY_ID,
                new Dictionary<string, object?> { ["id"] = campaignId.Value }, cancellationToken);
            root = "campaignById";
        }
        else if (!string.IsNullOrWhiteSpace(slug))
        {
            data = await Api.GraphQLAsync(GraphQLQueries.CAMPAIGN_BY_SLUG,
                new Dictionary<string, object?> { ["slug"] = slug.Trim() }, cancellationToken);
            root = "campaignBySlug";
        }
        else
        {
            throw ViraltApiException.InvalidArgument("Inform campaignId or slug.");
        }

        var campaign = (JsonObject)FirstOrNotFound(data, root, "Campanha não encontrada (ou não pertence a esta conta).").DeepClone();
        if (campaign["campaignEntries"] is JsonArray entries)
        {
            var sorted = entries
                .OfType<JsonObject>()
                .OrderBy(e => e["sortOrder"]?.GetValue<int>() ?? 0)
                .ThenBy(e => e["entryId"]?.GetValue<long>() ?? 0)
                .Select(e => (JsonNode?)e.DeepClone())
                .ToArray();
            campaign["campaignEntries"] = new JsonArray(sorted);
        }

        return ToolResults.Ok(campaign,
            $"Campaign {campaign["campaignId"]} \"{campaign["title"]}\" (slug {campaign["slug"]}, published {campaign["isPublished"]}): " +
            $"{(campaign["campaignEntries"] as JsonArray)?.Count ?? 0} entry methods, {(campaign["prizes"] as JsonArray)?.Count ?? 0} prizes, " +
            $"{(campaign["campaignFields"] as JsonArray)?.Count ?? 0} registration fields.");
    });

    [McpServerTool(Name = "campaign_create", Title = "Create campaign", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates a campaign as a draft (not published). Required: title and brandId (the brand of the campaign: get it with brand_list or create it with brand_create; " +
                 "without it the tool answers BRAND_REQUIRED, a brand without access answers BRAND_NOT_FOUND; a team brand needs write permission, else ACCESS_WRITE_REQUIRED — " +
                 "the campaign then belongs to the brand owner). The logo, website and social profiles shown on the page come from the brand. " +
                 "Defaults: giveaway type (entryType 1), status 2, name and e-mail required, 1 winner. " +
                 "Then add entry methods (entry_create), prizes (prize_create) and publish with campaign_set_published. Returns the created campaign (with campaignId and slug). " +
                 "Requires a confirmed account e-mail: otherwise the API refuses with code EMAIL_NOT_CONFIRMED (403); ask the user to confirm the e-mail " +
                 "(link sent on sign-up, or resend it in the Viralt panel) and try again.")]
    public Task<CallToolResult> CampaignCreate(
        [Description("Campaign fields. title and brandId are required.")] CampaignInput campaign,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        if (campaign == null)
            throw ViraltApiException.InvalidArgument("campaign is required.");
        RequireText(campaign.Title, "campaign.title");
        if (campaign.BrandId is null or <= 0)
            throw new ViraltApiException(BRAND_REQUIRED,
                "campaign.brandId is required: every campaign belongs to a brand. Use brand_list to get the brandId, or brand_create to create a brand.");

        var defaults = new JsonObject
        {
            ["campaignId"] = 0,
            ["userId"] = 0,
            ["status"] = 2,
            ["entryType"] = 1,
            ["nameRequired"] = true,
            ["emailRequired"] = true,
            ["phoneRequired"] = false,
            ["requireEmailVerification"] = false,
            ["welcomeEmailEnabled"] = false,
            ["blockVpn"] = false,
            ["winnerCount"] = 1,
            ["isPublished"] = false,
            ["bgImageMode"] = 1,
            ["bgOverlay"] = 2,
            ["totalEntries"] = 0,
            ["totalParticipants"] = 0,
            ["viewCount"] = 0
        };

        var body = ToRequestBody(JsonPatch.Apply(defaults, JsonPatch.ToObject(campaign)));
        body["campaignId"] = 0;
        body["isPublished"] = false;

        var created = await Api.PostJsonAsync(ApiRoutes.CAMPAIGN_INSERT, body, cancellationToken);
        return ToolResults.Ok(created,
            $"Campaign {created?["campaignId"]} created as a draft (slug {created?["slug"]}). Add entry methods and prizes, then publish it.");
    });

    [McpServerTool(Name = "campaign_update", Title = "Update campaign", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Changes a campaign (patch): send only the fields to change; the tool reads the current campaign and saves it whole. " +
                 "Use campaign_set_published to publish/unpublish. The brand (brandId) can change only while the campaign is not published and has no participants " +
                 "(otherwise BRAND_CHANGE_NOT_ALLOWED), only to another brand of the same owner with write access; its tasks must fit the new brand " +
                 "(BRAND_PROFILE_MISSING / URL_NOT_FROM_BRAND). Needs write access (reader → ACCESS_WRITE_REQUIRED). " +
                 "The logo belongs to the brand (brand_update), not to the campaign. Returns the saved campaign.")]
    public Task<CallToolResult> CampaignUpdate(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Fields to change; omitted fields keep their value. Use an empty string to clear a text field.")] CampaignInput changes,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var patch = JsonPatch.ToObject(changes);
        if (patch.Count == 0)
            throw ViraltApiException.InvalidArgument("Inform at least one field in changes.");

        var current = await ReadForUpdateAsync(campaignId, cancellationToken);
        var body = ToRequestBody(JsonPatch.Apply(current, patch));
        body["campaignId"] = campaignId;

        var saved = await Api.PostJsonAsync(ApiRoutes.CAMPAIGN_UPDATE, body, cancellationToken);
        return ToolResults.Ok(saved, $"Campaign {campaignId} updated ({string.Join(", ", patch.Select(p => p.Key))}).");
    });

    [McpServerTool(Name = "campaign_set_published", Title = "Publish or unpublish campaign", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Publishes (published=true) or unpublishes (published=false) a campaign. Publishing requires at least one entry method " +
                 "(the API refuses otherwise) and, with add-to-calendar tasks without their own end, a campaign endTime. " +
                 "The public page is /c/{slug}. Every other setting is kept.")]
    public Task<CallToolResult> CampaignSetPublished(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("true to publish, false to unpublish.")] bool published,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var current = await ReadForUpdateAsync(campaignId, cancellationToken);
        var body = ToRequestBody(current);
        body["campaignId"] = campaignId;
        body["isPublished"] = published;

        var saved = await Api.PostJsonAsync(ApiRoutes.CAMPAIGN_UPDATE, body, cancellationToken);
        return ToolResults.Ok(saved,
            (published ? $"Campaign {campaignId} published: public page /c/{saved?["slug"]}." : $"Campaign {campaignId} unpublished."));
    });

    [McpServerTool(Name = "campaign_duplicate", Title = "Duplicate campaign", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates an unpublished copy of a campaign (title + \" (Copy)\", new slug, counters reset) in the same brand, whose logo it shows. Returns the new campaign. " +
                 "Requires a confirmed account e-mail: otherwise the API refuses with code EMAIL_NOT_CONFIRMED (403); ask the user to confirm the e-mail " +
                 "(link sent on sign-up, or resend it in the Viralt panel) and try again.")]
    public Task<CallToolResult> CampaignDuplicate(
        [Description("Id of the campaign to copy (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var copy = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.CAMPAIGN_DUPLICATE, campaignId), null, cancellationToken);
        return ToolResults.Ok(copy, $"Campaign {campaignId} duplicated as campaign {copy?["campaignId"]} (slug {copy?["slug"]}, unpublished).");
    });

    [McpServerTool(Name = "campaign_delete", Title = "Delete campaign", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: permanently deletes a campaign and its images. Cannot be undone: confirm with the user first." +
                 " Needs write access on the brand (owner or team member with permission): a reader gets ACCESS_WRITE_REQUIRED.")]
    public Task<CallToolResult> CampaignDelete(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.CAMPAIGN_DELETE, campaignId), cancellationToken);
        return ToolResults.Ok(result, $"Campaign {campaignId} deleted.");
    });

    [McpServerTool(Name = "campaign_end", Title = "End campaign", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: Ends the campaign (status Ended): the public page stops accepting participants and shows the " +
                 "winners. Cannot be undone from the panel; ask the user to confirm." +
                 " Calling it again on an ended campaign changes nothing. An archived campaign answers CAMPAIGN_ARCHIVED." +
                 " Needs write access on the brand (owner or team member with permission): a reader gets ACCESS_WRITE_REQUIRED.")]
    public Task<CallToolResult> CampaignEnd(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var ended = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.CAMPAIGN_END, campaignId), null, cancellationToken);
        return ToolResults.Ok(ended, $"Campaign {campaignId} ended (status {ended?["status"]}).");
    });

    /// <summary>
    /// Current campaign as the base of a full update: <c>GET api/Campaign/get/{id}</c> returns the whole
    /// <c>CampaignInfo</c> of the owner (password, geoCountries and welcome e-mail texts included), so the
    /// update keeps every field not informed. Other owner or missing → NOT_FOUND.
    /// </summary>
    private async Task<JsonObject> ReadForUpdateAsync(long campaignId, CancellationToken cancellationToken) =>
        await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.CAMPAIGN_GET, campaignId), cancellationToken) as JsonObject
            ?? throw ViraltApiException.NotFound("Campanha não encontrada (ou não pertence a esta conta).");

    /// <summary>
    /// REST body of <c>CampaignInfo</c>: without the read-only URLs, <c>entryType</c> as a string, dates
    /// as UTC wall-clock, counters and background options always present (the update overwrites the row).
    /// </summary>
    internal static JsonObject ToRequestBody(JsonObject campaign)
    {
        var body = (JsonObject)campaign.DeepClone();
        // brand / canChangeBrand are read-only summaries of GET api/Campaign/get (feature 014); the logo
        // always comes from the brand, so the legacy logoImage is never sent (feature 015).
        body.Without("logoImage", "logoImageUrl", "topImageUrl", "bgImageUrl", "brand", "canChangeBrand")
            .NumberToString("entryType", "1")
            .NormalizeDates("startTime", "endTime")
            .Default("bgImageMode", 1)
            .Default("bgOverlay", 2)
            .Default("totalEntries", 0)
            .Default("totalParticipants", 0)
            .Default("viewCount", 0)
            .Default("winnerCount", 1);
        body["userId"] = 0;

        // "Require e-mail confirmation" implies "e-mail required" (same rule as the panel builder).
        if (body["requireEmailVerification"] is JsonValue verify && verify.TryGetValue(out bool required) && required)
            body["emailRequired"] = true;
        return body;
    }
}
