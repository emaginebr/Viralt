using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AppStartup = Viralt.Application.Startup;
using Viralt.API.Auth;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Domain;
using Viralt.DTO.Team;

namespace Viralt.API.Controllers;

/// <summary>
/// Team invite seen by the invited person (feature 016, contracts/api-team.md): anonymous preview and
/// acceptance (panel session only, confirmed e-mail).
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class TeamInviteController : ViraltControllerBase
{
    private readonly ITeamInviteService _inviteService;

    public TeamInviteController(ITeamInviteService inviteService)
    {
        _inviteService = inviteService;
    }

    /// <summary>
    /// Pending e-mail invites addressed to the current e-mail of the logged user (not expired, excluding teams
    /// the user already belongs to and the own team). JWT or personal access token; confirmed e-mail.
    /// </summary>
    [HttpGet("pending")]
    [Authorize]
    [ProducesResponseType(typeof(PendingInviteListResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Pending()
    {
        try
        {
            return Ok(await _inviteService.ListPendingAsync(CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Owner name, kind, masked e-mail and status (<c>pending</c>, <c>expired</c>, <c>revoked</c>,
    /// <c>accepted</c>) of an invite. Anonymous; unknown token → 404 <c>INVITE_INVALID</c>.
    /// </summary>
    [HttpGet("{token}")]
    [AllowAnonymous]
    [AllowUnconfirmedEmail]
    [EnableRateLimiting(AppStartup.AUTH_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(InvitePreviewInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Preview(string token)
    {
        try
        {
            return Ok(await _inviteService.PreviewAsync(token));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Joins the team of the invite. 400 <c>INVITE_INVALID</c>, <c>INVITE_EMAIL_MISMATCH</c>,
    /// <c>CANNOT_JOIN_OWN_TEAM</c>; 403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: team</c>, plan of the owner without team);
    /// 409 <c>ALREADY_MEMBER</c>. A personal access token gets
    /// 403 <c>INTERACTIVE_SESSION_REQUIRED</c>; an unconfirmed account 403 <c>EMAIL_NOT_CONFIRMED</c>.
    /// </summary>
    [HttpPost("accept")]
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [ProducesResponseType(typeof(AcceptInviteResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Accept([FromBody] AcceptInviteInput input)
    {
        try
        {
            return Ok(await _inviteService.AcceptAsync(CurrentUserId, input));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Joins the team of a pending e-mail invite listed by <c>GET api/TeamInvite/pending</c>, same rules as
    /// <c>accept</c>. 404 <c>INVITE_INVALID</c> when the invite does not exist or is not addressed to the
    /// user's e-mail; 400 <c>INVITE_INVALID</c> (expired/revoked), <c>CANNOT_JOIN_OWN_TEAM</c>;
    /// 403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: team</c>); 409 <c>ALREADY_MEMBER</c>. Interactive session only; confirmed e-mail.
    /// </summary>
    [HttpPost("accept-pending/{inviteId:long}")]
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [ProducesResponseType(typeof(AcceptInviteResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AcceptPending(long inviteId)
    {
        try
        {
            return Ok(await _inviteService.AcceptPendingAsync(CurrentUserId, inviteId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
