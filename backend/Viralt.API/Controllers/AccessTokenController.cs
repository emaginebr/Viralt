using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.API.Auth;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.AccessToken;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

/// <summary>
/// Personal access tokens of the current organizer (feature 013, contracts/api-access-tokens.md).
/// Panel session only: a call made with a personal access token gets 403
/// <c>INTERACTIVE_SESSION_REQUIRED</c> (a token never creates, lists or revokes tokens).
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY)]
public class AccessTokenController : ViraltControllerBase
{
    public const string MSG_TOKEN_REVOKED = "Token revogado.";

    private readonly IAccessTokenService _accessTokenService;

    public AccessTokenController(IAccessTokenService accessTokenService)
    {
        _accessTokenService = accessTokenService;
    }

    /// <summary>MCP address (<c>Mcp:PublicUrl</c>), token prefix and limits, for the "How to use" section.</summary>
    [HttpGet("settings")]
    [ProducesResponseType(typeof(McpSettingsInfo), StatusCodes.Status200OK)]
    public IActionResult Settings()
    {
        try
        {
            return Ok(_accessTokenService.GetSettings());
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Tokens of the current organizer, newest first (never the value nor the hash).</summary>
    [HttpGet("list")]
    [ProducesResponseType(typeof(AccessTokenListResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> List()
    {
        try
        {
            return Ok(await _accessTokenService.ListAsync(CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Creates a token. <c>value</c> exists only in this answer. 400 with <c>code</c>:
    /// <c>NAME_REQUIRED</c>, <c>NAME_TOO_LONG</c>, <c>EXPIRES_AT_INVALID</c>, <c>TOO_MANY_TOKENS</c>.
    /// </summary>
    [HttpPost("insert")]
    [ProducesResponseType(typeof(AccessTokenCreatedResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Insert([FromBody] AccessTokenInsertInfo info)
    {
        try
        {
            return Ok(await _accessTokenService.CreateAsync(CurrentUserId, info));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Revokes a token of the current organizer (idempotent). Token of another organizer → 404.</summary>
    [HttpPost("revoke/{patId}")]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Revoke(long patId)
    {
        try
        {
            await _accessTokenService.RevokeAsync(CurrentUserId, patId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = MSG_TOKEN_REVOKED, Erros = Array.Empty<string>() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
