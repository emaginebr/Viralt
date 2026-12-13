using System.ComponentModel;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Team tools (feature 016, specs/016-teams/contracts/mcp-tools.md): the account owns an implicit team;
/// members read every brand of the owner and write only the brands the owner allows. Accepting an invite
/// needs the panel (interactive session), so it has no tool.
/// </summary>
[McpServerToolType]
public sealed class TeamTools : ToolBase
{
    public TeamTools(ViraltApiClient api, ILogger<TeamTools> logger) : base(api, logger)
    {
    }

    [McpServerTool(Name = "team_get", Title = "Get team", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Team owned by the account: members [{ userId, name, email, joinedAt, writeBrandIds }], pending invites " +
                 "[{ inviteId, kind (email|link), email, tokenPrefix, status, expiresAt, maxUses, useCount }], the account brands, " +
                 "count (members), maxMembers (null = unlimited) and teamIncluded (false on the free plan: no invites and the members have no access until " +
                 "the account moves to a paid plan). Members read every brand and campaign of the account; writeBrandIds are the brands each can edit.")]
    public Task<CallToolResult> TeamGet(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var team = await Api.GetJsonAsync(ApiRoutes.TEAM_GET, cancellationToken) as JsonObject ?? new JsonObject();
        var invites = (team["invites"] as JsonArray)?.Count ?? 0;
        var included = team["teamIncluded"]?.GetValue<bool>() != false;
        var max = team["maxMembers"]?.ToString();
        var summary = $"{team["count"]} members{(string.IsNullOrEmpty(max) ? "" : $" of {max}")}, {invites} pending invites.";
        return ToolResults.Ok(team, included ? summary : summary + " The plan of the account does not include a team (members suspended).");
    });

    [McpServerTool(Name = "team_memberships_list", Title = "List team memberships", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Teams of other owners this account belongs to: [{ ownerUserId, ownerName, joinedAt, writeBrandIds, ownerPlan, suspended }]. " +
                 "The account reads every brand/campaign of those owners and edits only the brands in writeBrandIds; a suspended team " +
                 "(owner on the free plan) gives no access until the owner pays again.")]
    public Task<CallToolResult> TeamMembershipsList(CancellationToken cancellationToken = default) => Run(async () =>
    {
        var result = await Api.GetJsonAsync(ApiRoutes.TEAM_MEMBERSHIPS, cancellationToken) as JsonObject ?? new JsonObject();
        var teams = result["teams"]?.DeepClone() ?? new JsonArray();
        return ToolResults.Ok(new JsonObject { ["teams"] = teams }, $"Member of {(teams as JsonArray)?.Count ?? 0} teams.");
    });

    [McpServerTool(Name = "team_invite_email", Title = "Invite to the team by e-mail", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description("Sends an e-mail inviting an address to the account team (link valid for 7 days, only that e-mail can accept, " +
                 "accepted in the Viralt panel). Inviting the same address again replaces the pending invite. Errors: INVALID_EMAIL, " +
                 "CANNOT_INVITE_SELF, ALREADY_MEMBER, TEAM_INVITE_LIMIT (daily limit), PLAN_LIMIT_REACHED (the plan of the account has no team: Basic, Business and Enterprise include an unlimited team). The new member gets read access to every " +
                 "brand; write access per brand is granted by the owner in the panel.")]
    public Task<CallToolResult> TeamInviteEmail(
        [Description("E-mail address to invite, e.g. ana@example.com.")] string email,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequireText(email, nameof(email));
        var result = await Api.PostJsonAsync(ApiRoutes.TEAM_INVITE_EMAIL, new JsonObject { ["email"] = email.Trim() }, cancellationToken);
        var sent = result?["emailSent"]?.GetValue<bool>() == true;
        return ToolResults.Ok(result?["invite"], sent
            ? $"Invite sent to {email.Trim()}."
            : $"Invite created for {email.Trim()}, but the e-mail could not be sent now.");
    });

    [McpServerTool(Name = "team_invite_link_create", Title = "Create team invite link", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = false)]
    [Description("Creates an invite link to the account team that any person with a confirmed Viralt account can accept. " +
                 "The url is returned ONLY now (it cannot be read again; revoke and create another if lost). Errors: INVALID_INVITE_LINK, PLAN_LIMIT_REACHED (the plan of the account has no team).")]
    public Task<CallToolResult> TeamInviteLinkCreate(
        [Description("Validity in days, 1-30 (default 7).")] int? expiresInDays = null,
        [Description("Maximum number of people that can use the link, 1-100 (default unlimited).")] int? maxUses = null,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        var body = new JsonObject { ["expiresInDays"] = expiresInDays, ["maxUses"] = maxUses };
        var result = await Api.PostJsonAsync(ApiRoutes.TEAM_INVITE_LINK, body, cancellationToken) as JsonObject ?? new JsonObject();
        var page = new JsonObject
        {
            ["invite"] = result["invite"]?.DeepClone(),
            ["url"] = result["url"]?.DeepClone()
        };
        return ToolResults.Ok(page, $"Invite link created (shown only now): {result["url"]}");
    });

    [McpServerTool(Name = "team_invite_revoke", Title = "Revoke team invite", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: revokes a pending invite (e-mail or link) of the account team; the link stops working at once. " +
                 "Cannot be undone: confirm with the user first. Unknown invite → INVITE_NOT_FOUND.")]
    public Task<CallToolResult> TeamInviteRevoke(
        [Description("Invite id (from team_get).")] long inviteId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(inviteId, nameof(inviteId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.TEAM_INVITE_REVOKE, inviteId), cancellationToken);
        return ToolResults.Ok(result, $"Invite {inviteId} revoked.");
    });

    [McpServerTool(Name = "team_member_remove", Title = "Remove team member", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: removes a member from the account team together with its write permissions; access ends at once. " +
                 "Cannot be undone (a new invite is needed): confirm with the user first. Not a member → MEMBER_NOT_FOUND.")]
    public Task<CallToolResult> TeamMemberRemove(
        [Description("User id of the member (from team_get).")] long memberUserId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(memberUserId, nameof(memberUserId));
        var result = await Api.DeleteAsync(ApiRoutes.Format(ApiRoutes.TEAM_MEMBER_REMOVE, memberUserId), cancellationToken);
        return ToolResults.Ok(result, $"Member {memberUserId} removed from the team.");
    });

    [McpServerTool(Name = "team_member_set_permissions", Title = "Set team member write permissions", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Replaces the brands of the account a team member can write (edit the brand, create/edit/delete its campaigns, " +
                 "tasks, prizes and fields, and see participants' personal data). An empty list leaves the member read only. " +
                 "Takes effect at once. Errors: MEMBER_NOT_FOUND; BRAND_NOT_FOUND when a brand is not of the account (nothing changes). " +
                 "Get member ids and brand ids from team_get.")]
    public Task<CallToolResult> TeamMemberSetPermissions(
        [Description("User id of the member (from team_get).")] long memberUserId,
        [Description("Brand ids of the account the member can write (from team_get brands); empty = read only.")] long[] writeBrandIds,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(memberUserId, nameof(memberUserId));
        var ids = new JsonArray();
        foreach (var id in (writeBrandIds ?? Array.Empty<long>()).Distinct())
        {
            RequirePositive(id, nameof(writeBrandIds));
            ids.Add(id);
        }
        var result = await Api.PutJsonAsync(ApiRoutes.Format(ApiRoutes.TEAM_MEMBER_PERMISSIONS, memberUserId),
            new JsonObject { ["writeBrandIds"] = ids }, cancellationToken);
        return ToolResults.Ok(result?["member"], $"Write permissions of member {memberUserId} saved.");
    });

    [McpServerTool(Name = "team_leave", Title = "Leave a team", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = false)]
    [Description("DESTRUCTIVE: the account leaves the team of another owner and loses access to its brands and campaigns at once. " +
                 "Cannot be undone (a new invite is needed): confirm with the user first. Not a member → MEMBER_NOT_FOUND.")]
    public Task<CallToolResult> TeamLeave(
        [Description("User id of the team owner (from team_memberships_list).")] long ownerUserId,
        CancellationToken cancellationToken = default) => Run(async () =>
    {
        RequirePositive(ownerUserId, nameof(ownerUserId));
        var result = await Api.PostJsonAsync(ApiRoutes.Format(ApiRoutes.TEAM_LEAVE, ownerUserId), null, cancellationToken);
        return ToolResults.Ok(result, $"Left the team of owner {ownerUserId}.");
    });
}
