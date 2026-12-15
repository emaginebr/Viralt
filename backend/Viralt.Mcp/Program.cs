using System.Reflection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using Viralt.Mcp.Api;
using Viralt.Mcp.Auth;
using Viralt.Mcp.Limits;
using Viralt.Mcp.Logging;

// Viralt MCP server (feature 013, research R1/R2): Streamable HTTP, stateless, at /mcp. Every tool
// calls the Viralt API with the personal access token of the request; the server has no database
// and no secret besides the API address (ViraltApi:BaseUrl).
var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ViraltApiOptions>(builder.Configuration.GetSection(ViraltApiOptions.SECTION));

// Behind the ingress: trust X-Forwarded-For/Proto from any proxy, like the API (the client IP feeds
// the blocking by address).
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<AuthFailureTracker>();
builder.Services.AddScoped<ICurrentToken, CurrentToken>();
builder.Services.AddMcpRateLimiter();

// Typed client of the API. The default request/response loggers of IHttpClientFactory are removed:
// the Authorization header carries the personal token (research R10).
builder.Services
    .AddHttpClient<ViraltApiClient>((services, http) =>
        ViraltApiClient.Configure(http, services.GetRequiredService<IOptions<ViraltApiOptions>>().Value))
    .RemoveAllLoggers();

builder.Services
    .AddMcpServer(options =>
    {
        options.ServerInfo = new Implementation
        {
            Name = "viralt",
            Title = "Viralt",
            Version = McpServerVersion.Value
        };
        options.ServerInstructions = McpServerVersion.INSTRUCTIONS;
    })
    .WithHttpTransport(options => options.Stateless = true)
    .WithRequestFilters(filters => filters.AddCallToolFilter(ToolCallLogger.Filter))
    .WithToolsFromAssembly();

var app = builder.Build();

app.UseForwardedHeaders();

// Health check of the container: never calls the API (the MCP being up does not depend on it).
app.MapGet(McpPaths.HEALTH, () => Results.Ok(new { status = "ok", service = "viralt-mcp", version = McpServerVersion.Value }));

// /mcp: IP block (429) → token required (401) → 60 calls/min per token (429) → MCP endpoint.
app.UseWhen(context => context.Request.Path.StartsWithSegments(McpPaths.MCP), mcp =>
{
    mcp.UseMiddleware<IpBlockMiddleware>();
    mcp.UseMiddleware<BearerPassthrough>();
});
app.UseRateLimiter();

app.MapMcp(McpPaths.MCP);

app.Run();

/// <summary>Version and instructions advertised in <c>serverInfo</c> (contracts/mcp-tools.md).</summary>
public static class McpServerVersion
{
    /// <summary>Informational version of the assembly (set by GitVersion on the build), without the commit suffix.</summary>
    public static readonly string Value = ReadVersion();

    public const string INSTRUCTIONS =
        "Viralt MCP server: manage viral campaigns (giveaways, contests) of the account that owns the access token. " +
        "You read the brands and campaigns of the account and of the teams it belongs to (feature teams): brands and campaigns carry " +
        "owner { userId, name } and access { role: owner|writer|reader, canWrite, canViewPersonalData }. A reader (team member without " +
        "write permission on the brand) cannot change anything nor see participants' personal data (403 ACCESS_WRITE_REQUIRED); creating or " +
        "deleting brands and managing the team are for the owner only (403 ACCESS_OWNER_REQUIRED). Campaigns created in a team brand belong to " +
        "the brand owner. The team of the account is managed with team_get, team_invite_email, team_invite_link_create, team_member_set_permissions. " +
        "Every campaign belongs to one brand of the account (name, logo, website, contact e-mail and social profiles shown on the page): " +
        "get the brandId with brand_list or create a brand with brand_create before campaign_create. " +
        "The plan of the account owner sets the limits (billing_plans_list shows the plans): campaigns and brands per account (brand_list returns count and max, " +
        "null = unlimited), team (not on the free plan), MCP (Business and Enterprise only) and the Instagram actions above \"visit profile\" (follow, like, " +
        "comment, tag friends, share, publish; not on the free plan; entry_types_catalog marks them requiresPaidPlan). Above a limit the API answers " +
        "403 PLAN_LIMIT_REACHED with limit, current, max and requiredPlan: tell the user to upgrade the plan in the Viralt panel. Tasks that point to the company's profiles use the brand profile (useBrandProfile) and " +
        "content links must belong to the brand. " +
        "Never guess ids: get brandId, campaignId, entryId, prizeId, fieldId, clientId, clientEntryId, submissionId and winnerId from the list/get tools " +
        "(brand_list, campaigns_list, campaign_get, entries_list, prizes_list, participants_list, entry_submissions_list, gallery_submissions_list, winners_list). " +
        "Tools marked destructive (deletes, end campaign, disqualify, reject, draw winners, notify winners by e-mail) cannot be undone: ask the user to confirm before calling them. " +
        "Dates are ISO 8601 in UTC (e.g. 2026-12-31T23:59:00Z). " +
        "Lists are paged with skip/take (default 50, max 200) and return hasMore/nextSkip. " +
        "Update tools are patches: send only the fields to change. " +
        "Before creating entry methods (tasks), call entry_types_catalog to see the enabled types and the fields each one requires. " +
        "Images are uploaded with image_upload_campaign (base64) and referenced by the returned key.";

    private static string ReadVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(informational))
        {
            var plus = informational.IndexOf('+');
            return plus > 0 ? informational[..plus] : informational;
        }
        return assembly.GetName().Version?.ToString(3) ?? "0.0.0";
    }
}

/// <summary>Entry point marker for WebApplicationFactory in the tests.</summary>
public partial class Program;
