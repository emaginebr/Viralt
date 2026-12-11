using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AppStartup = Viralt.Application.Startup;
using Viralt.API.Auth;
using Viralt.Application;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Auth;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;
using Viralt.DTO.Email;
using Viralt.DTO.Users;

namespace Viralt.API.Controllers;

/// <summary>Organizer authentication (contracts/auth-api.md).</summary>
[ApiController]
[Route("api/auth")]
[Authorize]
public class AuthController : ViraltControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Creates an organizer account and returns a session.</summary>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AppStartup.AUTH_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(AuthResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register([FromBody] RegisterInfo info)
    {
        try
        {
            return Ok(await _authService.RegisterAsync(info));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Signs in; any failure answers 401 with the same generic message.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AppStartup.AUTH_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(AuthResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginInfo info)
    {
        try
        {
            return Ok(await _authService.LoginAsync(info));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Current organizer.</summary>
    [HttpGet("me")]
    [AllowUnconfirmedEmail]
    [ProducesResponseType(typeof(UserProfileInfo), StatusCodes.Status200OK)]
    public async Task<IActionResult> Me()
    {
        try
        {
            return Ok(await _authService.GetMeAsync(CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Updates name and e-mail of the current organizer.</summary>
    [HttpPut("me")]
    [AllowUnconfirmedEmail]
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [ProducesResponseType(typeof(UserInfo), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateMe([FromBody] UpdateProfileInfo info)
    {
        try
        {
            return Ok(await _authService.UpdateProfileAsync(CurrentUserId, info));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Changes the password; requires the current one.</summary>
    [HttpPost("change-password")]
    [AllowUnconfirmedEmail]
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordInfo info)
    {
        try
        {
            await _authService.ChangePasswordAsync(CurrentUserId, info);
            return NoContent();
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Sends the reset link; the answer is always the same, whether the e-mail exists or not.</summary>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(AppStartup.AUTH_RATE_LIMIT_POLICY)]
    [EmailRateLimit]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordInfo info)
    {
        try
        {
            await _authService.ForgotPasswordAsync(info);
            return Ok(new StatusResult { Sucesso = true, Mensagem = AuthService.FORGOT_PASSWORD_MESSAGE, Erros = Array.Empty<string>() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Sets a new password using the single-use link token.</summary>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(AppStartup.AUTH_RATE_LIMIT_POLICY)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordInfo info)
    {
        try
        {
            await _authService.ResetPasswordAsync(info);
            return NoContent();
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Confirms the account e-mail with the code of the link (feature 010). Anonymous: the link may be
    /// opened on another device. 400 with <c>code</c> <c>INVALID_CONFIRMATION_LINK</c>,
    /// <c>CONFIRMATION_LINK_EXPIRED</c> or <c>CONFIRMATION_LINK_USED</c>.
    /// </summary>
    [HttpPost("confirm-email")]
    [AllowUnconfirmedEmail]
    [AllowAnonymous]
    [EnableRateLimiting(AppStartup.AUTH_RATE_LIMIT_POLICY)]
    [ProducesResponseType(typeof(ConfirmEmailResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ConfirmEmailResult), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailRequest request)
    {
        try
        {
            var result = await _authService.ConfirmEmailAsync(request?.Code);
            return result.Sucesso ? Ok(result) : BadRequest(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Sends a new confirmation link to the current organizer (feature 010): 1 per minute and 5 per
    /// hour per account (429 with <c>CONFIRMATION_RATE_LIMITED</c> and <c>retryAfterSeconds</c>), plus
    /// the <c>email</c> limit per IP. Already confirmed → 400 <c>EMAIL_ALREADY_CONFIRMED</c>; provider
    /// failure → 502 <c>SEND_FAILED</c>.
    /// </summary>
    [HttpPost("resend-confirmation")]
    [AllowUnconfirmedEmail]
    [Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
    [EmailRateLimit]
    [ProducesResponseType(typeof(EmailSendResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(EmailSendResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(EmailSendResult), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(EmailSendResult), StatusCodes.Status502BadGateway)]
    public async Task<IActionResult> ResendConfirmation()
    {
        try
        {
            var result = await _authService.ResendConfirmationAsync(CurrentUserId);
            return result.Code switch
            {
                null when result.Sucesso => Ok(result),
                EntryCompletionCodes.CONFIRMATION_RATE_LIMITED => StatusCode(StatusCodes.Status429TooManyRequests, result),
                EntryCompletionCodes.SEND_FAILED => StatusCode(StatusCodes.Status502BadGateway, result),
                _ => BadRequest(result)
            };
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
