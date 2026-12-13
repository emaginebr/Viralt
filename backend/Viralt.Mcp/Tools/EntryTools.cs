using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;
using Viralt.Mcp.Catalog;

namespace Viralt.Mcp.Tools;

/// <summary>Entry method ("task", método de pontuar) tools and the static type catalog.</summary>
[McpServerToolType]
public sealed class EntryTools : ToolBase
{
    public EntryTools(ViraltApiClient api, ILogger<EntryTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "entry_types_catalog", Title = "Entry method types catalog", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the entry method (task) types that can be created: id, name, category, required and optional fields, " +
                 "and whether each type is once only, can be daily or mandatory, is moderated or has listed answers, and whether it requires a paid plan (requiresPaidPlan: refused on the free plan with PLAN_LIMIT_REACHED). Call it before entry_create.")]
    public Task<CallToolResult> EntryTypesCatalogTool() => Run(() =>
    {
        var catalog = EntryTypesCatalog.Build();
        return Task.FromResult(ToolResults.Ok(catalog, $"{catalog["enabledCount"]} enabled entry method types."));
    });

    [McpServerTool(Name = "entries_list", Title = "List entry methods", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the entry methods (tasks) of a campaign in their saved order, with every field (including the private secret code " +
                 "entryValue of type 8, as in the panel; targetUrl already resolved from the brand when useBrandProfile is true) and stats { approved, pending, rejected } of the completions. Paged." +
                 " Because of the secret code it needs write access on the brand (team reader → ACCESS_WRITE_REQUIRED; campaign_get shows the tasks without it).")]
    public Task<CallToolResult> EntriesList(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Items to skip (default 0).")] int? skip = null,
        [Description("Items to return (default 50, max 200).")] int? take = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        var (s, t) = Paging.Normalize(skip, take);
        var list = await ListAsync(campaignId, cancellationToken);
        var page = Paging.FromArray(list, s, t);
        return ToolResults.Ok(page, PageText(page, "entry methods"));
    });

    [McpServerTool(Name = "entry_create", Title = "Create entry method", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Adds an entry method (task) to a campaign. Required: entry.entryType, entry.title and entry.entries (points), plus the fields " +
                 "the type requires (see entry_types_catalog). Tasks that point to a profile or page of the company use the campaign brand: " +
                 "useBrandProfile: true takes the brand profile of the task network (or the brand website for visit page) — Instagram follow/visit profile (2, 52) always do; " +
                 "if the brand lacks it the API answers BRAND_PROFILE_MISSING (add it with brand_update). A content link (useBrandProfile false, targetUrl) must belong to the brand " +
                 "(website domain, extra link or registered profile/network), otherwise URL_NOT_FROM_BRAND. " +
                 "Example: { entryType: 1, title: \"Visit our site\", entries: 5, useBrandProfile: true }. Returns the saved entry method.")]
    public Task<CallToolResult> EntryCreate(
        [Description("Campaign id (from campaigns_list).")] long campaignId,
        [Description("Entry method fields.")] EntryInput entry,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        if (entry == null)
            throw ViraltApiException.InvalidArgument("entry is required.");
        if (entry.EntryType is null or <= 0)
            throw ViraltApiException.InvalidArgument("entry.entryType is required (see entry_types_catalog).");
        RequireText(entry.Title, "entry.title");
        if (entry.Entries is null)
            throw ViraltApiException.InvalidArgument("entry.entries (points) is required.");

        var defaults = new JsonObject
        {
            ["entryId"] = 0,
            ["campaignId"] = campaignId,
            ["daily"] = false,
            ["mandatory"] = false,
            ["unlockAfterPoints"] = 0,
            ["requireVerification"] = false
        };

        if (entry.SortOrder is null)
        {
            // New tasks go to the end of the list, like in the builder.
            var existing = await ListAsync(campaignId, cancellationToken);
            defaults["sortOrder"] = existing.Count == 0
                ? 0
                : existing.OfType<JsonObject>().Max(e => e["sortOrder"]?.GetValue<int>() ?? 0) + 1;
        }

        var body = ToRequestBody(JsonPatch.Apply(defaults, JsonPatch.ToObject(entry)));
        body["entryId"] = 0;
        body["campaignId"] = campaignId;

        var saved = await Api.PostJsonAsync(ApiRoutes.ENTRY_INSERT, body, cancellationToken);
        return ToolResults.Ok(saved, $"Entry method {saved?["entryId"]} \"{saved?["title"]}\" added to campaign {campaignId}.");
    });

    [McpServerTool(Name = "entry_update", Title = "Update entry method", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Changes an entry method (patch): send only the fields to change; the tool reads the current entry method and saves it whole. " +
                 "useBrandProfile switches between the brand profile and a content link of the brand (errors BRAND_PROFILE_MISSING / URL_NOT_FROM_BRAND, see entry_create). " +
                 "Returns the saved entry method.")]
    public Task<CallToolResult> EntryUpdate(
        [Description("Campaign id the entry method belongs to (from campaigns_list).")] long campaignId,
        [Description("Entry method id (from entries_list or campaign_get).")] long entryId,
        [Description("Fields to change; omitted fields keep their value.")] EntryInput changes,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(campaignId, nameof(campaignId));
        RequirePositive(entryId, nameof(entryId));
        var patch = JsonPatch.ToObject(changes);
        if (patch.Count == 0)
            throw ViraltApiException.InvalidArgument("Inform at least one field in changes.");

        var list = await ListAsync(campaignId, cancellationToken);
        var current = list.OfType<JsonObject>().FirstOrDefault(e => e["entryId"]?.GetValue<long>() == entryId)
            ?? throw ViraltApiException.NotFound("Método de pontuar não encontrado nesta campanha.");

        var body = ToRequestBody(JsonPatch.Apply((JsonObject)current.DeepClone(), patch));
        body["entryId"] = entryId;
        body["campaignId"] = campaignId;

        var saved = await Api.PostJsonAsync(ApiRoutes.ENTRY_UPDATE, body, cancellationToken);
        return ToolResults.Ok(saved, $"Entry method {entryId} updated ({string.Join(", ", patch.Select(p => p.Key))}).");
    });

    [McpServerTool(Name = "entries_reorder", Title = "Reorder entry methods", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Sets the order of the entry methods of a campaign. Example: [{ entryId: 12, sortOrder: 0 }, { entryId: 10, sortOrder: 1 }].")]
    public Task<CallToolResult> EntriesReorder(
        [Description("New positions: entryId (from entries_list) and sortOrder (0 = first).")] EntryOrderInput[] items,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        if (items == null || items.Length == 0)
            throw ViraltApiException.InvalidArgument("items must have at least one { entryId, sortOrder }.");
        foreach (var item in items)
            RequirePositive(item.EntryId, "items[].entryId");

        var body = new JsonArray(items.Select(i => (JsonNode?)new JsonObject
        {
            ["entryId"] = i.EntryId,
            ["sortOrder"] = i.SortOrder
        }).ToArray());

        var result = await Api.PostJsonAsync(ApiRoutes.ENTRY_REORDER, body, cancellationToken);
        return ToolResults.Ok(result, $"{items.Length} entry methods reordered.");
    });

    [McpServerTool(Name = "entry_delete", Title = "Delete entry method", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: deletes an entry method (task) of a campaign. Cannot be undone: confirm with the user first.")]
    public Task<CallToolResult> EntryDelete(
        [Description("Entry method id (from entries_list).")] long entryId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(entryId, nameof(entryId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.ENTRY_DELETE, entryId), cancellationToken);
        return ToolResults.Ok(result, $"Entry method {entryId} deleted.");
    });

    private async Task<JsonArray> ListAsync(long campaignId, CancellationToken cancellationToken) =>
        await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.ENTRY_LIST, campaignId), cancellationToken) as JsonArray ?? new JsonArray();

    /// <summary>REST body of <c>CampaignEntryDefinitionInfo</c>: no <c>stats</c>, dates as UTC wall-clock.</summary>
    internal static JsonObject ToRequestBody(JsonObject entry)
    {
        var body = (JsonObject)entry.DeepClone();
        body.Without("stats").NormalizeDates("eventStartAt", "eventEndAt");
        return body;
    }
}
