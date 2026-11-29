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
public class CampaignFieldController : ViraltControllerBase
{
    private readonly ICampaignFieldService _campaignFieldService;

    public CampaignFieldController(ICampaignFieldService campaignFieldService)
    {
        _campaignFieldService = campaignFieldService;
    }

    [HttpPost("insert")]
    public IActionResult Insert([FromBody] CampaignFieldInfo dto)
    {
        try
        {
            if (dto == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "CampaignField is empty" });

            return Ok(_campaignFieldService.Insert(dto, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("update")]
    public IActionResult Update([FromBody] CampaignFieldInfo dto)
    {
        try
        {
            if (dto == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "CampaignField is empty" });

            return Ok(_campaignFieldService.Update(dto, CurrentUserId));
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
            _campaignFieldService.Delete(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "CampaignField deleted successfully" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
