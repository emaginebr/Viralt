namespace Viralt.Mcp.Tools;

/// <summary>How a tool reaches the data.</summary>
public enum ToolCallKind
{
    /// <summary>REST endpoint of the API (<see cref="ToolRoute.HttpMethod"/> + route template).</summary>
    Rest,
    /// <summary>Root field of the admin GraphQL schema (<c>POST /graphql</c>).</summary>
    GraphQL,
    /// <summary>Answered by the MCP server itself (no API call).</summary>
    Static
}

/// <summary>
/// One call made by a tool. For REST, <see cref="Target"/> is the route template exactly as the
/// controllers declare it after replacing <c>[controller]</c> (e.g. <c>api/Campaign/delete/{id}</c>); for
/// GraphQL, the root field name (e.g. <c>campaignById</c>).
/// </summary>
public sealed record ToolRoute(ToolCallKind Kind, string? HttpMethod, string Target)
{
    public static ToolRoute Get(string route) => new(ToolCallKind.Rest, "GET", route);
    public static ToolRoute Post(string route) => new(ToolCallKind.Rest, "POST", route);
    public static ToolRoute Put(string route) => new(ToolCallKind.Rest, "PUT", route);
    public static ToolRoute Delete(string route) => new(ToolCallKind.Rest, "DELETE", route);
    public static ToolRoute Query(string field) => new(ToolCallKind.GraphQL, "POST", field);
    public static ToolRoute Static(string what) => new(ToolCallKind.Static, null, what);
}

/// <summary>Organizer route deliberately left out of the MCP (FR-018). <see cref="HttpMethod"/> "*" = any.</summary>
public sealed record ExcludedRoute(string HttpMethod, string RoutePrefix, string Reason);

/// <summary>
/// Single map tool → calls to the API (contracts/mcp-tools.md, FR-017/FR-026). Used by the route
/// coverage test (T042): every <c>[Authorize]</c> route of the API must be in <see cref="Tools"/> or in
/// <see cref="Excluded"/>. The REST templates are the same constants the tools call
/// (<see cref="Api.ApiRoutes"/>). Patch tools also list the read they do before saving.
/// </summary>
public static class ToolRouteMap
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<ToolRoute>> Tools =
        new Dictionary<string, IReadOnlyList<ToolRoute>>(StringComparer.Ordinal)
        {
            // Account and analytics
            ["account_get_profile"] = new[] { ToolRoute.Get(Api.ApiRoutes.AUTH_ME) },
            ["dashboard_get_analytics"] = new[] { ToolRoute.Query("dashboardAnalytics") },
            ["campaign_get_analytics"] = new[] { ToolRoute.Query("campaignAnalytics"), ToolRoute.Query("campaignById") },
            ["dashboard_get_overview"] = new[] { ToolRoute.Get(Api.ApiRoutes.DASHBOARD_OVERVIEW) },
            ["campaign_get_performance"] = new[] { ToolRoute.Get(Api.ApiRoutes.CAMPAIGN_PERFORMANCE) },

            // Brands (feature 014)
            ["brand_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.BRAND_LIST) },
            ["brand_get"] = new[] { ToolRoute.Get(Api.ApiRoutes.BRAND_GET) },
            ["brand_create"] = new[] { ToolRoute.Post(Api.ApiRoutes.BRAND_INSERT) },
            ["brand_update"] = new[] { ToolRoute.Post(Api.ApiRoutes.BRAND_UPDATE), ToolRoute.Get(Api.ApiRoutes.BRAND_GET) },
            ["brand_delete"] = new[] { ToolRoute.Delete(Api.ApiRoutes.BRAND_DELETE) },

            // Campaigns
            ["campaigns_list"] = new[] { ToolRoute.Query("campaigns") },
            ["campaign_get"] = new[] { ToolRoute.Query("campaignById"), ToolRoute.Query("campaignBySlug") },
            ["campaign_create"] = new[] { ToolRoute.Post(Api.ApiRoutes.CAMPAIGN_INSERT) },
            ["campaign_update"] = new[] { ToolRoute.Post(Api.ApiRoutes.CAMPAIGN_UPDATE), ToolRoute.Get(Api.ApiRoutes.CAMPAIGN_GET) },
            ["campaign_set_published"] = new[] { ToolRoute.Post(Api.ApiRoutes.CAMPAIGN_UPDATE), ToolRoute.Get(Api.ApiRoutes.CAMPAIGN_GET) },
            ["campaign_duplicate"] = new[] { ToolRoute.Post(Api.ApiRoutes.CAMPAIGN_DUPLICATE) },
            ["campaign_delete"] = new[] { ToolRoute.Delete(Api.ApiRoutes.CAMPAIGN_DELETE) },
            ["campaign_end"] = new[] { ToolRoute.Post(Api.ApiRoutes.CAMPAIGN_END) },

            // Entry methods
            ["entry_types_catalog"] = new[] { ToolRoute.Static("EntryActionTypes.Enabled (Viralt.DTO)") },
            ["entries_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.ENTRY_LIST) },
            ["entry_create"] = new[] { ToolRoute.Post(Api.ApiRoutes.ENTRY_INSERT), ToolRoute.Get(Api.ApiRoutes.ENTRY_LIST) },
            ["entry_update"] = new[] { ToolRoute.Post(Api.ApiRoutes.ENTRY_UPDATE), ToolRoute.Get(Api.ApiRoutes.ENTRY_LIST) },
            ["entries_reorder"] = new[] { ToolRoute.Post(Api.ApiRoutes.ENTRY_REORDER) },
            ["entry_delete"] = new[] { ToolRoute.Delete(Api.ApiRoutes.ENTRY_DELETE) },

            // Registration fields
            ["field_create"] = new[] { ToolRoute.Post(Api.ApiRoutes.FIELD_INSERT) },
            ["field_update"] = new[] { ToolRoute.Post(Api.ApiRoutes.FIELD_UPDATE), ToolRoute.Query("campaignById") },
            ["field_delete"] = new[] { ToolRoute.Delete(Api.ApiRoutes.FIELD_DELETE) },

            // Prizes
            ["prizes_list"] = new[] { ToolRoute.Query("prizesByCampaign"), ToolRoute.Query("campaignById") },
            ["prize_create"] = new[] { ToolRoute.Post(Api.ApiRoutes.PRIZE_INSERT) },
            ["prize_update"] = new[] { ToolRoute.Post(Api.ApiRoutes.PRIZE_UPDATE), ToolRoute.Get(Api.ApiRoutes.PRIZE_GET) },
            ["prize_delete"] = new[] { ToolRoute.Delete(Api.ApiRoutes.PRIZE_DELETE) },

            // Images
            ["image_upload_campaign"] = new[] { ToolRoute.Post(Api.ApiRoutes.IMAGE_CAMPAIGN) },

            // Participants
            ["participants_list"] = new[] { ToolRoute.Query("clientsByCampaign"), ToolRoute.Query("campaignById") },
            ["participant_get"] = new[] { ToolRoute.Query("clientById") },
            ["participants_leaderboard"] = new[] { ToolRoute.Query("clientsByCampaign"), ToolRoute.Query("campaignById") },
            ["participants_export"] = new[] { ToolRoute.Get(Api.ApiRoutes.CLIENT_EXPORT) },
            ["participant_disqualify"] = new[] { ToolRoute.Post(Api.ApiRoutes.CLIENT_DISQUALIFY) },
            ["participant_delete"] = new[] { ToolRoute.Delete(Api.ApiRoutes.CLIENT_DELETE) },
            ["answers_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.CLIENT_ANSWERS) },
            ["newsletter_export"] = new[] { ToolRoute.Get(Api.ApiRoutes.CLIENT_NEWSLETTER) },

            // Moderation
            ["entry_submissions_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.CLIENT_SUBMISSIONS) },
            ["entry_submission_get_file"] = new[] { ToolRoute.Get(Api.ApiRoutes.CLIENT_SUBMISSION_FILE) },
            ["entry_submission_approve"] = new[] { ToolRoute.Post(Api.ApiRoutes.CLIENT_SUBMISSION_APPROVE) },
            ["entry_submission_reject"] = new[] { ToolRoute.Post(Api.ApiRoutes.CLIENT_SUBMISSION_REJECT) },
            ["gallery_submissions_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.SUBMISSION_LIST) },
            ["gallery_submission_moderate"] = new[] { ToolRoute.Post(Api.ApiRoutes.SUBMISSION_MODERATE) },

            // Winners
            ["winners_list"] = new[] { ToolRoute.Query("winnersByCampaign"), ToolRoute.Query("campaignById") },
            ["winners_draw"] = new[] { ToolRoute.Post(Api.ApiRoutes.CAMPAIGN_DRAW) },
            ["winner_notify"] = new[] { ToolRoute.Post(Api.ApiRoutes.WINNER_NOTIFY) },
            ["winners_notify_all"] = new[] { ToolRoute.Post(Api.ApiRoutes.WINNER_NOTIFY_ALL) },

            // Teams (feature 016)
            ["team_get"] = new[] { ToolRoute.Get(Api.ApiRoutes.TEAM_GET) },
            ["team_memberships_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.TEAM_MEMBERSHIPS) },
            ["team_invite_email"] = new[] { ToolRoute.Post(Api.ApiRoutes.TEAM_INVITE_EMAIL) },
            ["team_invite_link_create"] = new[] { ToolRoute.Post(Api.ApiRoutes.TEAM_INVITE_LINK) },
            ["team_invite_revoke"] = new[] { ToolRoute.Delete(Api.ApiRoutes.TEAM_INVITE_REVOKE) },
            ["team_member_remove"] = new[] { ToolRoute.Delete(Api.ApiRoutes.TEAM_MEMBER_REMOVE) },
            ["team_member_set_permissions"] = new[] { ToolRoute.Put(Api.ApiRoutes.TEAM_MEMBER_PERMISSIONS) },
            ["team_leave"] = new[] { ToolRoute.Post(Api.ApiRoutes.TEAM_LEAVE) },

            // Plans and payments (feature 017)
            ["billing_plans_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.BILLING_PLANS) },
            ["billing_subscription_get"] = new[] { ToolRoute.Get(Api.ApiRoutes.BILLING_SUBSCRIPTION) },
            ["billing_orders_list"] = new[] { ToolRoute.Get(Api.ApiRoutes.BILLING_ORDERS) }
        };

    /// <summary>Organizer routes out of the MCP (contracts/mcp-tools.md, FR-018).</summary>
    public static readonly IReadOnlyList<ExcludedRoute> Excluded = new[]
    {
        new ExcludedRoute("POST", "api/auth/register", "account creation"),
        new ExcludedRoute("POST", "api/auth/login", "login"),
        new ExcludedRoute("PUT", "api/auth/me", "profile change (interactive session only)"),
        new ExcludedRoute("POST", "api/auth/change-password", "password change"),
        new ExcludedRoute("POST", "api/auth/forgot-password", "password recovery"),
        new ExcludedRoute("POST", "api/auth/reset-password", "password recovery"),
        new ExcludedRoute("POST", "api/auth/confirm-email", "e-mail confirmation"),
        new ExcludedRoute("POST", "api/auth/resend-confirmation", "e-mail confirmation"),
        new ExcludedRoute("*", "api/AccessToken", "token management (interactive session only)"),
        new ExcludedRoute("POST", "api/TeamInvite/accept", "accepting a team invite (interactive session only, feature 016)"),
        new ExcludedRoute("GET", "api/TeamInvite/pending", "pending invites of the invited person (invitee side, accepted only in an interactive session, feature 016)"),
        new ExcludedRoute("POST", "api/TeamInvite/accept-pending", "accepting a team invite (interactive session only, feature 016)"),
        new ExcludedRoute("*", "api/Public", "participant actions"),
        new ExcludedRoute("*", "api/External", "external verification by key"),
        new ExcludedRoute("*", "api/dev", "development routes"),
        new ExcludedRoute("*", "api/Original", "legacy controller (not compiled)"),
        new ExcludedRoute("POST", "api/Image/uploadImageUser", "user image utility"),
        // Plans and payments (feature 017): paying, changing/cancelling the plan and payer/card data happen only
        // in the Viralt panel (interactive session; card and CPF/CNPJ never go through the MCP).
        new ExcludedRoute("GET", "api/Billing/plan/preview", "plan change quote (payment only in the panel, feature 017)"),
        new ExcludedRoute("POST", "api/Billing/subscription", "payment of a subscription/upgrade (interactive session only, feature 017)"),
        new ExcludedRoute("DELETE", "api/Billing/subscription", "subscription cancellation (interactive session only, feature 017)"),
        new ExcludedRoute("PUT", "api/Billing/plan", "plan change (interactive session only, feature 017)"),
        new ExcludedRoute("PUT", "api/Billing/subscription/card", "card data (interactive session only, feature 017)"),
        new ExcludedRoute("*", "api/Billing/profile", "payer data CPF/CNPJ (interactive session only, feature 017)"),
        new ExcludedRoute("*", "api/Billing/saved-card", "saved card (interactive session only, feature 017)"),
        new ExcludedRoute("GET", "api/Billing/orders/{orderId}/payment", "checkout polling of the panel (feature 017)"),
        new ExcludedRoute("GET", "api/Billing/orders/{orderId}/boleto.pdf", "boleto PDF download (panel only, feature 017)"),
        new ExcludedRoute("POST", "api/Billing/orders/{orderId}/cancel", "pending payment cancellation (interactive session only, feature 017)"),
        new ExcludedRoute("POST", "api/webhooks/payments", "payment provider webhook (anonymous, shared token, feature 017)"),
        // Feature 020: environment of the instance and the E2E shortcut (anonymous, test key; never via MCP).
        new ExcludedRoute("GET", "api/environment", "deployment stage and payment mode (anonymous, feature 020)"),
        new ExcludedRoute("POST", "api/testing/confirm-email", "E2E testing shortcut (test key, outside production only, feature 020)"),
        new ExcludedRoute("GET", Api.ApiRoutes.BRAND_NETWORKS,
            "static catalog of networks (feature 014): included in the descriptions of the brand and entry tools")
    };

    /// <summary>Every REST (method, route) pair called by some tool.</summary>
    public static IEnumerable<(string HttpMethod, string Route)> RestRoutes =>
        Tools.Values.SelectMany(routes => routes)
            .Where(r => r.Kind == ToolCallKind.Rest)
            .Select(r => (r.HttpMethod!, r.Target))
            .Distinct();

    /// <summary>Every GraphQL root field read by some tool.</summary>
    public static IEnumerable<string> GraphQLFields =>
        Tools.Values.SelectMany(routes => routes)
            .Where(r => r.Kind == ToolCallKind.GraphQL)
            .Select(r => r.Target)
            .Distinct(StringComparer.Ordinal);

    /// <summary>True when (method, route) is called by a tool (case-insensitive, leading slash ignored).</summary>
    public static bool IsCovered(string httpMethod, string route) =>
        RestRoutes.Any(r => string.Equals(r.HttpMethod, httpMethod, StringComparison.OrdinalIgnoreCase)
                            && string.Equals(Normalize(r.Route), Normalize(route), StringComparison.OrdinalIgnoreCase));

    /// <summary>True when (method, route) is in <see cref="Excluded"/> (exact route or below a prefix).</summary>
    public static bool IsExcluded(string httpMethod, string route)
    {
        var normalized = Normalize(route);
        return Excluded.Any(e =>
            (e.HttpMethod == "*" || string.Equals(e.HttpMethod, httpMethod, StringComparison.OrdinalIgnoreCase))
            && (string.Equals(normalized, e.RoutePrefix, StringComparison.OrdinalIgnoreCase)
                || normalized.StartsWith(e.RoutePrefix + "/", StringComparison.OrdinalIgnoreCase)));
    }

    private static string Normalize(string route) => route.Trim().Trim('/');
}
