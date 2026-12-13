using Viralt.DTO.Team;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Team invites by e-mail or link (feature 016, research R7, contracts/api-team.md).</summary>
public interface ITeamInviteService
{
    /// <summary>
    /// Invites an address: <c>INVALID_EMAIL</c>, <c>CANNOT_INVITE_SELF</c>, <c>ALREADY_MEMBER</c>,
    /// <c>TEAM_INVITE_LIMIT</c>; <c>PlanLimitException</c> (<c>limit: team</c>) when the plan of the owner has no team. A pending invite of the same address is revoked and
    /// replaced. A send failure does not undo the invite (<c>emailSent = false</c>).
    /// </summary>
    Task<InviteResult> InviteByEmailAsync(long ownerUserId, InviteEmailInput input);

    /// <summary>Creates an invite link (URL only in the answer): <c>INVALID_INVITE_LINK</c>; <c>PlanLimitException</c> (<c>limit: team</c>).</summary>
    InviteLinkResult CreateLink(long ownerUserId, InviteLinkInput input);

    /// <summary>Revokes an invite of the owner (idempotent); missing or of another owner → <c>INVITE_NOT_FOUND</c>.</summary>
    void Revoke(long ownerUserId, long inviteId);

    /// <summary>Anonymous preview; unknown token → <c>NotFoundException(INVITE_INVALID)</c>.</summary>
    Task<InvitePreviewInfo> PreviewAsync(string token);

    /// <summary>
    /// Joins the team: <c>INVITE_INVALID</c>, <c>INVITE_EMAIL_MISMATCH</c>, <c>CANNOT_JOIN_OWN_TEAM</c>,
    /// <c>ALREADY_MEMBER</c>; <c>PlanLimitException</c> (<c>limit: team</c>) when the plan of the owner has no team.
    /// </summary>
    Task<AcceptInviteResult> AcceptAsync(long userId, AcceptInviteInput input);

    /// <summary>
    /// Pending, not expired e-mail invites addressed to the current e-mail of the user, excluding teams the
    /// user already belongs to and the user's own team.
    /// </summary>
    Task<PendingInviteListResult> ListPendingAsync(long userId);

    /// <summary>
    /// Joins the team of a pending e-mail invite by id, with the same rules as <see cref="AcceptAsync"/>.
    /// Missing, link invite or addressed to another e-mail → <c>NotFoundException(INVITE_INVALID)</c>
    /// (does not reveal invites of others); expired/revoked → <c>INVITE_INVALID</c>.
    /// </summary>
    Task<AcceptInviteResult> AcceptPendingAsync(long userId, long inviteId);
}
