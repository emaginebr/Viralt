using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AppStartup = Viralt.Application.Startup;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Auth;
using Viralt.DTO.Domain;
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
}
