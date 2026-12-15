using System.Globalization;
using System.Text.RegularExpressions;

namespace Viralt.Mcp.Api;

/// <summary>
/// REST routes of the Viralt API called by the tools. Templates use the same placeholders as the
/// controller attributes (<c>api/[controller]/delete/{id}</c> → <c>api/Campaign/delete/{id}</c>), so the
/// route coverage test (FR-026) can compare them with the controllers by reflection.
/// </summary>
public static partial class ApiRoutes
{
    public const string GRAPHQL = "graphql";

    public const string AUTH_ME = "api/auth/me";

    public const string BRAND_LIST = "api/Brand/list";
    public const string BRAND_GET = "api/Brand/get/{id}";
    public const string BRAND_INSERT = "api/Brand/insert";
    public const string BRAND_UPDATE = "api/Brand/update";
    public const string BRAND_DELETE = "api/Brand/delete/{id}";
    /// <summary>Static catalog of networks: not called by a tool (in <c>ToolRouteMap.Excluded</c>).</summary>
    public const string BRAND_NETWORKS = "api/Brand/networks";

    public const string CAMPAIGN_GET = "api/Campaign/get/{id}";
    public const string CAMPAIGN_INSERT = "api/Campaign/insert";
    public const string CAMPAIGN_UPDATE = "api/Campaign/update";
    public const string CAMPAIGN_DUPLICATE = "api/Campaign/duplicate/{id}";
    public const string CAMPAIGN_DELETE = "api/Campaign/delete/{id}";
    public const string CAMPAIGN_END = "api/Campaign/end/{id}";
    public const string CAMPAIGN_DRAW = "api/Campaign/draw/{id}";
    public const string DASHBOARD_OVERVIEW = "api/Dashboard/overview";
    public const string CAMPAIGN_PERFORMANCE = "api/Campaign/performance/{campaignId}";

    public const string ENTRY_LIST = "api/CampaignEntry/list/{campaignId}";
    public const string ENTRY_INSERT = "api/CampaignEntry/insert";
    public const string ENTRY_UPDATE = "api/CampaignEntry/update";
    public const string ENTRY_REORDER = "api/CampaignEntry/reorder";
    public const string ENTRY_DELETE = "api/CampaignEntry/delete/{id}";

    public const string FIELD_INSERT = "api/CampaignField/insert";
    public const string FIELD_UPDATE = "api/CampaignField/update";
    public const string FIELD_DELETE = "api/CampaignField/delete/{id}";

    public const string PRIZE_GET = "api/Prize/get/{id}";
    public const string PRIZE_INSERT = "api/Prize/insert";
    public const string PRIZE_UPDATE = "api/Prize/update";
    public const string PRIZE_DELETE = "api/Prize/delete/{id}";

    public const string IMAGE_CAMPAIGN = "api/Image/campaign";

    public const string CLIENT_EXPORT = "api/Client/export/{campaignId}";
    public const string CLIENT_DISQUALIFY = "api/Client/disqualify/{id}";
    public const string CLIENT_DELETE = "api/Client/delete/{id}";
    public const string CLIENT_ANSWERS = "api/Client/answers/{campaignId}";
    public const string CLIENT_NEWSLETTER = "api/Client/newsletter/{campaignId}";
    public const string CLIENT_SUBMISSIONS = "api/Client/submissions/{campaignId}";
    public const string CLIENT_SUBMISSION_FILE = "api/Client/submission-file/{clientEntryId}";
    public const string CLIENT_SUBMISSION_APPROVE = "api/Client/submissions/{clientEntryId}/approve";
    public const string CLIENT_SUBMISSION_REJECT = "api/Client/submissions/{clientEntryId}/reject";

    public const string SUBMISSION_LIST = "api/Submission/listbycampaign/{campaignId}";
    public const string SUBMISSION_MODERATE = "api/Submission/moderate";

    public const string WINNER_NOTIFY = "api/Winner/notify/{winnerId}";
    public const string WINNER_NOTIFY_ALL = "api/Winner/notifyall/{campaignId}";

    // Teams (feature 016)
    public const string TEAM_GET = "api/Team";
    public const string TEAM_MEMBERSHIPS = "api/Team/memberships";
    public const string TEAM_INVITE_EMAIL = "api/Team/invite-email";
    public const string TEAM_INVITE_LINK = "api/Team/invite-link";
    public const string TEAM_INVITE_REVOKE = "api/Team/invite/{inviteId}";
    public const string TEAM_MEMBER_REMOVE = "api/Team/member/{memberUserId}";
    public const string TEAM_MEMBER_PERMISSIONS = "api/Team/member/{memberUserId}/permissions";
    public const string TEAM_LEAVE = "api/Team/leave/{ownerUserId}";

    // Billing (feature 017)
    public const string BILLING_PLANS = "api/Billing/plans";
    public const string BILLING_SUBSCRIPTION = "api/Billing/subscription";
    public const string BILLING_ORDERS = "api/Billing/orders";

    /// <summary>Fills the placeholders of <paramref name="template"/> in order (invariant numbers).</summary>
    public static string Format(string template, params object[] values)
    {
        var index = 0;
        var path = PlaceholderRegex().Replace(template, _ =>
        {
            if (index >= values.Length)
                throw new ArgumentException($"Missing value for route '{template}'.");
            return Uri.EscapeDataString(Convert.ToString(values[index++], CultureInfo.InvariantCulture) ?? string.Empty);
        });
        if (index != values.Length)
            throw new ArgumentException($"Too many values for route '{template}'.");
        return path;
    }

    [GeneratedRegex(@"\{[A-Za-z]+\}")]
    private static partial Regex PlaceholderRegex();
}
