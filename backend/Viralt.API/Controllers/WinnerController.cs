using System;
using System.Threading.Tasks;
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
    public async Task<IActionResult> NotifyWinner(long winnerId)
    {
        try
        {
            await _winnerService.NotifyWinnerAsync(winnerId, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Winner notified successfully" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("notifyall/{campaignId}")]
    [ProducesResponseType(typeof(NotifyAllResult), 200)]
    public async Task<IActionResult> NotifyAll(long campaignId)
    {
        try
        {
            return Ok(await _winnerService.NotifyAllAsync(campaignId, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
