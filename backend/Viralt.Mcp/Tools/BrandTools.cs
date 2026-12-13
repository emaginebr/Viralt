using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Brand tools (feature 014, specs/014-brands/contracts/mcp-tools.md): list, get, create, update (patch),
/// delete. Every campaign belongs to a brand and the account has the brand limit of its plan (feature 017).
/// The network catalog (<c>GET api/Brand/networks</c>) is static and described in <see cref="NETWORKS"/>.
/// </summary>
[McpServerToolType]
public sealed class BrandTools : ToolBase
{
    /// <summary>Networks of <c>BrandNetworks</c> (Viralt.DTO), as text for the tool descriptions.</summary>
    public const string NETWORKS =
        "Networks: 1 Instagram, 2 Facebook, 3 X, 4 TikTok, 5 YouTube, 6 LinkedIn, 7 Threads, 8 Pinterest, 9 Twitch, " +
        "10 Telegram, 11 Discord, 12 Spotify, 13 SoundCloud, 14 Bluesky, 15 Kick, 16 Reddit, 17 Snapchat, 18 Tumblr, " +
        "19 Medium, 20 Substack, 21 Patreon, 22 Vimeo, 23 Bandcamp, 24 Steam, 25 Etsy, 26 eBay, 27 Goodreads; " +
        "99 = extra link with label (app store, review page, event page...), up to 10. One profile per network; " +
        "the URL must be on the network domain.";

    /// <summary>Read-only keys of <c>BrandInfo</c> that <c>api/Brand/update</c> does not take.</summary>
    private static readonly string[] READ_ONLY_KEYS = { "slug", "logoImageUrl", "campaignCount", "createdAt", "updatedAt" };

    public BrandTools(ViraltApiClient api, ILogger<BrandTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "brand_list", Title = "List brands", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the brands of the account and of the teams it belongs to (brandId, name, logo, websiteUrl, contactEmail, profiles, campaignCount, " +
                 "owner { userId, name }, access { role, canWrite, canViewPersonalData }) plus count and max (brand limit of the plan, null = unlimited; only the own brands count). Every campaign belongs to one brand: use the brandId when creating campaigns. " +
                 NETWORKS)]
    public Task<CallToolResult> BrandList(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var result = await Api.GetJsonAsync(ApiRoutes.BRAND_LIST, cancellationToken) as JsonObject ?? new JsonObject();
        var page = new JsonObject
        {
            ["brands"] = result["brands"]?.DeepClone() ?? new JsonArray(),
            ["count"] = result["count"]?.DeepClone(),
            ["max"] = result["max"]?.DeepClone()
        };
        var max = result["max"];
        return ToolResults.Ok(page, max == null
            ? $"{result["count"]} brands (unlimited on this plan)."
            : $"{result["count"]} of {max} brands used.");
    });

    [McpServerTool(Name = "brand_get", Title = "Get brand", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Full brand of the account or of a team it belongs to: name, logo key and URL, websiteUrl, contactEmail, showContactEmail, " +
                 "profiles [{ network, url, label }], campaignCount, owner and access.")]
    public Task<CallToolResult> BrandGet(
        [Description("Brand id (from brand_list).")] long brandId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(brandId, nameof(brandId));
        var brand = await GetAsync(brandId, cancellationToken);
        return ToolResults.Ok(brand, $"Brand {brandId} \"{brand["name"]}\".");
    });

    [McpServerTool(Name = "brand_create", Title = "Create brand", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates a brand (company/product) of the account itself (team members cannot create brands for a team). Requires a confirmed account e-mail (EMAIL_NOT_CONFIRMED) and is refused " +
                 "above the brand limit of the plan (403 PLAN_LIMIT_REACHED with limit=brands and requiredPlan; see count and max in brand_list, max null = unlimited). For a logo, upload it first with image_upload_campaign " +
                 "and pass the returned key. Invalid profiles → INVALID_BRAND_PROFILE. " + NETWORKS)]
    public Task<CallToolResult> BrandCreate(
        [Description("Brand name, 1-120 characters, e.g. \"Pontua\".")] string name,
        [Description("Logo key returned by image_upload_campaign (optional).")] string? logoImage = null,
        [Description("Brand website, http(s), e.g. https://pontua.app (optional).")] string? websiteUrl = null,
        [Description("Contact e-mail of the brand (optional; used as reply-to of the participant e-mails).")] string? contactEmail = null,
        [Description("Show the contact e-mail on the public campaign pages (default false).")] bool showContactEmail = false,
        [Description("Profiles and extra links [{ network, url, label }] (optional).")] BrandProfileInput[]? profiles = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequireText(name, nameof(name));

        var body = new JsonObject
        {
            ["name"] = name.Trim(),
            ["logoImage"] = logoImage,
            ["websiteUrl"] = websiteUrl,
            ["contactEmail"] = contactEmail,
            ["showContactEmail"] = showContactEmail,
            ["profiles"] = ProfilesNode(profiles) ?? new JsonArray()
        };
        var result = await Api.PostJsonAsync(ApiRoutes.BRAND_INSERT, body, cancellationToken);
        var brand = result?["brand"];
        return ToolResults.Ok(brand, $"Brand {brand?["brandId"]} \"{brand?["name"]}\" created.");
    });

    [McpServerTool(Name = "brand_update", Title = "Update brand", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Changes a brand (patch): send only what changes; the tool reads the current brand and saves it whole. " +
                 "profiles, when sent, replaces the whole list (include the ones to keep). Changes apply to every campaign of the brand. " +
                 "Removing a profile, link or website still used by tasks is refused with BRAND_PROFILE_IN_USE (the campaigns are listed)." +
                 " Needs write access on the brand (owner or team member with permission): a reader gets ACCESS_WRITE_REQUIRED." + " " + NETWORKS)]
    public Task<CallToolResult> BrandUpdate(
        [Description("Brand id (from brand_list).")] long brandId,
        [Description("New name (optional).")] string? name = null,
        [Description("New logo key from image_upload_campaign (optional; empty string removes the logo).")] string? logoImage = null,
        [Description("New website (optional; empty string clears it).")] string? websiteUrl = null,
        [Description("New contact e-mail (optional; empty string clears it).")] string? contactEmail = null,
        [Description("Show the contact e-mail on the public pages (optional).")] bool? showContactEmail = null,
        [Description("Complete new list of profiles and extra links [{ network, url, label }] (optional; replaces the list).")] BrandProfileInput[]? profiles = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(brandId, nameof(brandId));

        var patch = new JsonObject();
        if (name != null) patch["name"] = name.Trim();
        if (logoImage != null) patch["logoImage"] = logoImage;
        if (websiteUrl != null) patch["websiteUrl"] = websiteUrl;
        if (contactEmail != null) patch["contactEmail"] = contactEmail;
        if (showContactEmail.HasValue) patch["showContactEmail"] = showContactEmail.Value;
        if (profiles != null) patch["profiles"] = ProfilesNode(profiles);
        if (patch.Count == 0)
            throw ViraltApiException.InvalidArgument("Inform at least one field to change.");

        var current = await GetAsync(brandId, cancellationToken);
        var body = JsonPatch.Apply(current, patch).Without(READ_ONLY_KEYS);
        body["brandId"] = brandId;
        var result = await Api.PostJsonAsync(ApiRoutes.BRAND_UPDATE, body, cancellationToken);
        return ToolResults.Ok(result?["brand"], $"Brand {brandId} updated ({string.Join(", ", patch.Select(p => p.Key))}).");
    });

    [McpServerTool(Name = "brand_delete", Title = "Delete brand", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: deletes a brand without campaigns (and its logo), freeing a slot of the brand limit. " +
                 "A brand with any campaign is refused with BRAND_HAS_CAMPAIGNS. Only the brand owner can delete it (team member → ACCESS_OWNER_REQUIRED). " +
                 "Cannot be undone: confirm with the user first.")]
    public Task<CallToolResult> BrandDelete(
        [Description("Brand id (from brand_list).")] long brandId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(brandId, nameof(brandId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.BRAND_DELETE, brandId), cancellationToken);
        return ToolResults.Ok(result, $"Brand {brandId} deleted.");
    });

    /// <summary>Brand of the owner (NOT_FOUND when missing or of another account).</summary>
    private async Task<JsonObject> GetAsync(long brandId, CancellationToken cancellationToken)
    {
        var result = await Api.GetJsonAsync(ApiRoutes.Format(ApiRoutes.BRAND_GET, brandId), cancellationToken);
        return result?["brand"] as JsonObject
            ?? throw ViraltApiException.NotFound("Marca não encontrada (ou não pertence a esta conta).");
    }

    private static JsonArray? ProfilesNode(BrandProfileInput[]? profiles) =>
        profiles == null
            ? null
            : JsonSerializer.SerializeToNode(profiles, JsonPatch.InputOptions) as JsonArray ?? new JsonArray();
}
