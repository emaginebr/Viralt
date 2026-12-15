namespace Viralt.Mcp.Tests;

/// <summary>
/// The 61 tools: the 42 of specs/013-mcp-server/contracts/mcp-tools.md (FR-017), the 5 brand tools of
/// specs/014-brands/contracts/mcp-tools.md, <c>campaign_get_performance</c> of
/// specs/015-campaign-insights/contracts/mcp-tools.md and the 8 team tools of
/// specs/016-teams/contracts/mcp-tools.md and the 3 billing tools of
/// specs/017-asaas-plans/contracts/mcp-tools.md and <c>dashboard_get_overview</c> of
/// specs/018-payment-wizard-dashboard/contracts/api-dashboard.md and <c>campaign_end</c> of
/// specs/020-e2e-full-flow/contracts/api-campaign-end.md, and their kind.
/// </summary>
public static class ContractTools
{
    public static readonly string[] ReadOnly =
    {
        "account_get_profile", "dashboard_get_analytics", "dashboard_get_overview", "brand_list", "brand_get", "campaigns_list", "campaign_get", "campaign_get_analytics", "campaign_get_performance",
        "entry_types_catalog", "entries_list", "prizes_list",
        "participants_list", "participant_get", "participants_leaderboard", "participants_export", "answers_list", "newsletter_export",
        "entry_submissions_list", "entry_submission_get_file", "gallery_submissions_list", "winners_list",
        "team_get", "team_memberships_list",
        "billing_plans_list", "billing_subscription_get", "billing_orders_list"
    };

    /// <summary>Marked <b>D</b> in the contract.</summary>
    public static readonly string[] Destructive =
    {
        "brand_delete", "campaign_delete", "campaign_end", "entry_delete", "field_delete", "prize_delete",
        "participant_disqualify", "participant_delete", "entry_submission_reject",
        "winners_draw", "winner_notify", "winners_notify_all",
        "team_invite_revoke", "team_member_remove", "team_leave"
    };

    public static readonly string[] Write =
    {
        "brand_create", "brand_update",
        "campaign_create", "campaign_update", "campaign_set_published", "campaign_duplicate",
        "entry_create", "entry_update", "entries_reorder",
        "field_create", "field_update",
        "prize_create", "prize_update",
        "image_upload_campaign",
        "entry_submission_approve", "gallery_submission_moderate",
        "team_invite_email", "team_invite_link_create", "team_member_set_permissions"
    };

    public static IEnumerable<string> All => ReadOnly.Concat(Destructive).Concat(Write);
}
