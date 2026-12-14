using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Dashboard;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

/// <summary>Account overview of the panel (feature 018).</summary>
[Authorize]
[ApiController]
[Route("api/[controller]")]
public class DashboardController : ViraltControllerBase
{
    private readonly IDashboardOverviewService _overviewService;

    public DashboardController(IDashboardOverviewService overviewService)
    {
        _overviewService = overviewService;
    }

    /// <summary>
    /// Totals, new participants per day, return per entry type and top campaigns of the campaigns the
    /// session can read (own and teams) in the last <paramref name="days"/> days (7, 30 or 90; default 30).
    /// An invalid <paramref name="tz"/> uses the default time zone. Disqualified participants and
    /// pending/rejected submissions are not counted; no personal data. Another period → 400 <c>INVALID_PERIOD</c>.
    /// </summary>
    [HttpGet("overview")]
    [ProducesResponseType(typeof(DashboardOverviewInfo), 200)]
    [ProducesResponseType(typeof(StatusResult), 400)]
    public IActionResult Overview([FromQuery] int days = 30, [FromQuery] string tz = null)
    {
        try
        {
            return Ok(_overviewService.GetOverview(CurrentUserId, days, tz));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
