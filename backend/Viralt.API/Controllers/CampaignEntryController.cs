using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class CampaignEntryController : ViraltControllerBase
{
    private readonly ICampaignEntryService _campaignEntryService;

    public CampaignEntryController(ICampaignEntryService campaignEntryService)
    {
        _campaignEntryService = campaignEntryService;
    }

    /// <summary>
    /// Entry definitions of an owned campaign (404 otherwise), including the private
    /// <c>entryValue</c> (secret code) that the admin GraphQL never exposes. Used by the builder.
    /// Feature 011: each item has <c>stats { approved, pending, rejected }</c> (completions by status).
    /// </summary>
    [HttpGet("list/{campaignId}")]
    public IActionResult List(long campaignId)
    {
        try
        {
            return Ok(_campaignEntryService.ListByCampaign(campaignId, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("insert")]
    public IActionResult Insert([FromBody] CampaignEntryDefinitionInfo dto)
    {
        try
        {
            if (dto == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "CampaignEntry is empty" });

            return Ok(_campaignEntryService.Insert(dto, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("update")]
    public IActionResult Update([FromBody] CampaignEntryDefinitionInfo dto)
    {
        try
        {
            if (dto == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "CampaignEntry is empty" });

            return Ok(_campaignEntryService.Update(dto, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("reorder")]
    public IActionResult Reorder([FromBody] List<CampaignEntryReorderInfo> items)
    {
        try
        {
            if (items == null || items.Count == 0)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Reorder list is empty" });

            _campaignEntryService.Reorder(items, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Entries reordered successfully" });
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
            _campaignEntryService.Delete(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "CampaignEntry deleted successfully" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
