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
    /// <c>CANNOT_JOIN_OWN_TEAM</c>, <c>TEAM_FULL</c>; 409 <c>ALREADY_MEMBER</c>. A personal access token gets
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
}
