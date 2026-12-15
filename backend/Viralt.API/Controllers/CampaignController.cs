using System;
using System.Linq;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class CampaignController : ViraltControllerBase
{
    public const string MSG_CAMPAIGN_NOT_FOUND = "Campanha não encontrada.";

    private readonly ICampaignService _campaignService;
    private readonly IWinnerService _winnerService;
    private readonly ICampaignPerformanceService _performanceService;

    public CampaignController(
        ICampaignService campaignService,
        IWinnerService winnerService,
        ICampaignPerformanceService performanceService)
    {
        _campaignService = campaignService;
        _winnerService = winnerService;
        _performanceService = performanceService;
    }

    /// <summary>
    /// Full campaign of the current organizer (the same <see cref="CampaignInfo"/> returned by insert/update,
    /// including the fields the GraphQL schema hides: password, geoCountries, welcome e-mail texts).
    /// Used as the base of full updates (MCP patch tools, feature 013). Other owner or missing → 404.
    /// </summary>
    [HttpGet("get/{id}")]
    public IActionResult Get(long id)
    {
        try
        {
            return Ok(_campaignService.GetById(id, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Performance of a campaign of the current organizer (feature 015): new participants per day in the
    /// campaign time zone (zero days included) and, for every entry method, approved completions, points
    /// and distinct participants, best first. Disqualified participants and pending/rejected submissions
    /// are not counted. Other owner or missing → 404.
    /// </summary>
    [HttpGet("performance/{campaignId}")]
    [ProducesResponseType(typeof(CampaignPerformanceInfo), 200)]
    [ProducesResponseType(typeof(StatusResult), 404)]
    public IActionResult Performance(long campaignId)
    {
        try
        {
            var result = _performanceService.Get(campaignId, CurrentUserId);
            if (result == null)
                return NotFound(new StatusResult { Sucesso = false, Mensagem = MSG_CAMPAIGN_NOT_FOUND });
            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("insert")]
    public IActionResult Insert([FromBody] CampaignInfo campaign)
    {
        try
        {
            if (campaign == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Campaign is empty" });

            // The owner always comes from the token (claim sub), never from the body.
            var result = _campaignService.Insert(campaign, CurrentUserId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("update")]
    public IActionResult Update([FromBody] CampaignInfo campaign)
    {
        try
        {
            if (campaign == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Campaign is empty" });

            var result = _campaignService.Update(campaign, CurrentUserId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpDelete("delete/{id}")]
    public IActionResult Delete(long id)
    {
        try
        {
            _campaignService.Delete(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Campaign deleted successfully" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Ends the campaign (feature 020, contracts/api-campaign-end.md): status 3 Ended, idempotent; the
    /// public page stops accepting participants. Write access: no access → 404, team reader → 403
    /// <c>ACCESS_WRITE_REQUIRED</c>, archived → 409 <c>CAMPAIGN_ARCHIVED</c>. Returns the updated campaign.
    /// </summary>
    [HttpPost("end/{id}")]
    [ProducesResponseType(typeof(CampaignInfo), 200)]
    public IActionResult End(long id)
    {
        try
        {
            return Ok(_campaignService.End(id, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("duplicate/{id}")]
    public IActionResult Duplicate(long id)
    {
        try
        {
            var result = _campaignService.Duplicate(id, CurrentUserId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("draw/{id}")]
    public IActionResult Draw(long id, [FromBody] DrawRequest request)
    {
        try
        {
            if (request == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Draw request is empty" });

            var winners = _winnerService.DrawWinners(id, request.WinnerCount, request.SelectionMethod, CurrentUserId);
            return Ok(new WinnerListResult
            {
                Sucesso = true,
                Mensagem = "Winners drawn successfully",
                Winners = winners.ToList()
            });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
