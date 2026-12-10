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
public class PrizeController : ViraltControllerBase
{
    private readonly IPrizeService _prizeService;

    public PrizeController(IPrizeService prizeService)
    {
        _prizeService = prizeService;
    }

    /// <summary>
    /// Full prize of the current organizer (the same <see cref="PrizeInfo"/> returned by insert/update,
    /// including <c>couponCode</c>, which the GraphQL schema hides). Used as the base of full updates
    /// (MCP <c>prize_update</c>, feature 013). Prize of another owner or missing → 404.
    /// </summary>
    [HttpGet("get/{id}")]
    public IActionResult Get(long id)
    {
        try
        {
            return Ok(_prizeService.GetById(id, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("insert")]
    public IActionResult Insert([FromBody] PrizeInsertInfo dto)
    {
        try
        {
            if (dto == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Prize is empty" });

            return Ok(_prizeService.Insert(dto, CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    [HttpPost("update")]
    public IActionResult Update([FromBody] PrizeUpdateInfo dto)
    {
        try
        {
            if (dto == null)
                return Ok(new StatusResult { Sucesso = false, Mensagem = "Prize is empty" });

            return Ok(_prizeService.Update(dto, CurrentUserId));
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
            _prizeService.Delete(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = "Prize deleted successfully" });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
