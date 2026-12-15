using System;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viralt.API.Auth;
using Viralt.Application;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Settings;
using Viralt.DTO.Testing;

namespace Viralt.API.Controllers;

/// <summary>
/// Shortcut of the E2E test (feature 020, research R4, contracts/api-environment-testing.md): confirms
/// the e-mail of a test organizer (<c>@{Testing:EmailDomain}</c>) without opening the mailbox.
/// <para>
/// Answers <b>404 without body</b> — as if the route did not exist — when the stage is Production,
/// <c>Testing:ApiKey</c> is empty or the header <c>X-Viralt-Test-Key</c> is missing/wrong (constant-time
/// comparison). Intentionally <b>without</b> <c>[ApiController]</c>: its automatic 400 for an invalid body
/// and its ProblemDetails body on 404 would reveal the route before the key is checked. The key is never
/// logged. Not in the MCP (<c>ToolRouteMap.Excluded</c>).
/// </para>
/// </summary>
[Route("api/testing")]
[ApiExplorerSettings(IgnoreApi = true)]
[AllowAnonymous]
public class TestingController : ViraltControllerBase
{
    public const string TEST_KEY_HEADER = "X-Viralt-Test-Key";

    private readonly IAuthService _authService;
    private readonly IOptions<DeploymentSettings> _deployment;
    private readonly IOptions<TestingSettings> _testing;
    private readonly ILogger<TestingController> _logger;

    public TestingController(
        IAuthService authService,
        IOptions<DeploymentSettings> deployment,
        IOptions<TestingSettings> testing,
        ILogger<TestingController> logger = null)
    {
        _authService = authService;
        _deployment = deployment;
        _testing = testing;
        _logger = logger ?? NullLogger<TestingController>.Instance;
    }

    /// <summary>
    /// Confirms the e-mail of a test account. 200 <c>{ sucesso: true, emailConfirmed: true }</c> (idempotent);
    /// 400 <c>TEST_EMAIL_DOMAIN</c> outside the test domain; 404 <c>USER_NOT_FOUND</c>; 404 without body
    /// when the shortcut is off or the key is wrong.
    /// </summary>
    [HttpPost("confirm-email")]
    [AllowUnconfirmedEmail]
    [EmailRateLimit]
    [ProducesResponseType(typeof(TestingConfirmEmailResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConfirmEmail([FromBody] TestingConfirmEmailRequest request)
    {
        if (!IsEnabledFor(Request.Headers[TEST_KEY_HEADER].ToString()))
        {
            _logger.LogWarning("Testing shortcut refused (disabled or invalid key)");
            return NotFound();
        }

        try
        {
            await _authService.ConfirmEmailForTestingAsync(request?.Email);
            return Ok(new TestingConfirmEmailResult { Sucesso = true, EmailConfirmed = true });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Stage not Production, a configured key and the same key in the header (constant time).</summary>
    [NonAction]
    public bool IsEnabledFor(string providedKey)
    {
        var deployment = _deployment?.Value ?? new DeploymentSettings();
        var testing = _testing?.Value ?? new TestingSettings();
        if (deployment.IsProduction || !testing.HasApiKey || string.IsNullOrEmpty(providedKey))
            return false;
        return KeysMatch(testing.ApiKey, providedKey);
    }

    /// <summary>SHA-256 of both sides compared with <see cref="CryptographicOperations.FixedTimeEquals"/> (no length leak).</summary>
    public static bool KeysMatch(string expected, string provided)
    {
        if (expected == null || provided == null)
            return false;
        var a = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var b = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        return CryptographicOperations.FixedTimeEquals(a, b);
    }
}
