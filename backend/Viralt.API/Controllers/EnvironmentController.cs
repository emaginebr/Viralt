using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Viralt.DTO.Environment;
using Viralt.DTO.Settings;

namespace Viralt.API.Controllers;

/// <summary>
/// Where this instance runs (feature 020, contracts/api-environment-testing.md): anonymous, read by the
/// E2E test before the payment step. Exposes only the stage and the payment mode, never a secret.
/// Not in the MCP (<c>ToolRouteMap.Excluded</c>).
/// </summary>
[ApiController]
[Route("api/environment")]
[AllowAnonymous]
public class EnvironmentController : ControllerBase
{
    private readonly IOptions<DeploymentSettings> _deployment;
    private readonly IOptions<AsaasSettings> _asaas;

    public EnvironmentController(IOptions<DeploymentSettings> deployment, IOptions<AsaasSettings> asaas)
    {
        _deployment = deployment;
        _asaas = asaas;
    }

    /// <summary>
    /// <c>{ "stage": "development|homologation|production", "payments": "disabled|sandbox|production" }</c>.
    /// Missing/invalid <c>Deployment:Stage</c> → production; no <c>Asaas:ApiKey</c> → disabled.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(EnvironmentInfo), StatusCodes.Status200OK)]
    public IActionResult Get() => Ok(EnvironmentInfo.Create(_deployment?.Value, _asaas?.Value));
}
