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
    private readonly ICampaignService _campaignService;
    private readonly IWinnerService _winnerService;

    public CampaignController(
        ICampaignService campaignService,
        IWinnerService winnerService)
    {
        _campaignService = campaignService;
        _winnerService = winnerService;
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
