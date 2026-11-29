using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class WinnerController : ViraltControllerBase
{
    private readonly IWinnerService _winnerService;

    public WinnerController(IWinnerService winnerService)
    {
        _winnerService = winnerService;
    }

    [HttpPost("notify/{winnerId}")]
    public IActionResult NotifyWinner(long winnerId)
    {
        try
        {
            _winnerService.NotifyWinner(winnerId, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Winner notified successfully" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("notifyall/{campaignId}")]
    [ProducesResponseType(typeof(NotifyAllResult), 200)]
    public IActionResult NotifyAll(long campaignId)
    {
        try
        {
            return Ok(_winnerService.NotifyAll(campaignId, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
