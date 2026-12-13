using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.Application;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Domain;
using Viralt.DTO.Team;

namespace Viralt.API.Controllers;

/// <summary>
/// Team of the current user (feature 016, contracts/api-team.md): the owner manages members and
/// invites; a member lists its teams and leaves. Requires a confirmed e-mail (global filter).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TeamController : ViraltControllerBase
{
    public const string MSG_INVITE_REVOKED = "Convite revogado.";
    public const string MSG_MEMBER_REMOVED = "Membro removido do time.";
    public const string MSG_TEAM_LEFT = "Você saiu do time.";

    private readonly ITeamService _teamService;
    private readonly ITeamInviteService _inviteService;

    public TeamController(ITeamService teamService, ITeamInviteService inviteService)
    {
        _teamService = teamService;
        _inviteService = inviteService;
    }

    /// <summary>Members (with the brands each can write), pending invites, brands and limits of the own team.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(TeamInfo), StatusCodes.Status200OK)]
    public IActionResult Get()
    {
        try
        {
            return Ok(_teamService.GetTeam(CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Invites an e-mail (link valid for 7 days). 400 <c>INVALID_EMAIL</c>, <c>CANNOT_INVITE_SELF</c>,
    /// <c>TEAM_INVITE_LIMIT</c>; 403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: team</c>) when the plan of the owner has
    /// no team; 409 <c>ALREADY_MEMBER</c>. A pending invite of the same address is replaced.
    /// </summary>
    [HttpPost("invite-email")]
    [EmailRateLimit]
    [ProducesResponseType(typeof(InviteResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> InviteEmail([FromBody] InviteEmailInput input)
    {
        try
        {
            return Ok(await _inviteService.InviteByEmailAsync(CurrentUserId, input));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Creates an invite link; <c>url</c> exists only in this answer. 400 <c>INVALID_INVITE_LINK</c>; 403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: team</c>).</summary>
    [HttpPost("invite-link")]
    [ProducesResponseType(typeof(InviteLinkResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    public IActionResult InviteLink([FromBody] InviteLinkInput input)
    {
        try
        {
            return Ok(_inviteService.CreateLink(CurrentUserId, input));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Revokes an invite of the own team (idempotent). 404 <c>INVITE_NOT_FOUND</c>.</summary>
    [HttpDelete("invite/{inviteId}")]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    public IActionResult RevokeInvite(long inviteId)
    {
        try
        {
            _inviteService.Revoke(CurrentUserId, inviteId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = MSG_INVITE_REVOKED, Erros = Array.Empty<string>() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Removes a member and its write permissions on the own brands. 404 <c>MEMBER_NOT_FOUND</c>.</summary>
    [HttpDelete("member/{memberUserId}")]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    public IActionResult RemoveMember(long memberUserId)
    {
        try
        {
            _teamService.RemoveMember(CurrentUserId, memberUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = MSG_MEMBER_REMOVED, Erros = Array.Empty<string>() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Replaces the own brands a member can write (<c>writeBrandIds</c>, empty = read only). 404
    /// <c>MEMBER_NOT_FOUND</c>; 404 <c>BRAND_NOT_FOUND</c> when a brand is not of the account.
    /// </summary>
    [HttpPut("member/{memberUserId}/permissions")]
    [ProducesResponseType(typeof(TeamMemberResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    public IActionResult SetPermissions(long memberUserId, [FromBody] SetPermissionsInput input)
    {
        try
        {
            var member = _teamService.SetPermissions(CurrentUserId, memberUserId, input?.WriteBrandIds);
            return Ok(new TeamMemberResult { Member = member });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Teams the current user belongs to.</summary>
    [HttpGet("memberships")]
    [ProducesResponseType(typeof(MembershipListResult), StatusCodes.Status200OK)]
    public IActionResult Memberships()
    {
        try
        {
            return Ok(_teamService.ListMemberships(CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Leaves the team of <paramref name="ownerUserId"/>. 404 <c>MEMBER_NOT_FOUND</c>.</summary>
    [HttpPost("leave/{ownerUserId}")]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    public IActionResult Leave(long ownerUserId)
    {
        try
        {
            _teamService.Leave(CurrentUserId, ownerUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = MSG_TEAM_LEFT, Erros = Array.Empty<string>() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
