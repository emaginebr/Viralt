using System;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Brand;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

/// <summary>
/// Brands of the current organizer (feature 014, contracts/api-brands.md). JWT or personal access
/// token; the owner is always <c>User.GetUserId()</c> and a brand of another organizer answers 404
/// <c>BRAND_NOT_FOUND</c>. Errors use <c>{ sucesso:false, mensagem, erros, code? }</c>.
/// </summary>
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class BrandController : ViraltControllerBase
{
    public const string MSG_BRAND_DELETED = "Marca excluída.";

    private readonly IBrandService _brandService;

    public BrandController(IBrandService brandService)
    {
        _brandService = brandService;
    }

    /// <summary>Brands of the organizer with <c>campaignCount</c>, plus <c>count</c> and <c>max</c> (limit of the plan, <c>null</c> = unlimited).</summary>
    [HttpGet("list")]
    [ProducesResponseType(typeof(BrandListResult), StatusCodes.Status200OK)]
    public IActionResult List()
    {
        try
        {
            return Ok(_brandService.List(CurrentUserId));
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Brand of the organizer. Missing or of another organizer → 404 <c>BRAND_NOT_FOUND</c>.</summary>
    [HttpGet("get/{id}")]
    [ProducesResponseType(typeof(BrandResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    public IActionResult Get(long id)
    {
        try
        {
            return Ok(new BrandResult { Sucesso = true, Brand = _brandService.Get(id, CurrentUserId) });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Creates a brand. 400 validation or <c>INVALID_BRAND_PROFILE</c>; 403 <c>EMAIL_NOT_CONFIRMED</c> or
    /// <c>PLAN_LIMIT_REACHED</c> (<c>limit: brands</c>, feature 017).
    /// </summary>
    [HttpPost("insert")]
    [ProducesResponseType(typeof(BrandResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status403Forbidden)]
    public IActionResult Insert([FromBody] BrandSaveInfo dto)
    {
        try
        {
            return Ok(new BrandResult { Sucesso = true, Brand = _brandService.Insert(dto, CurrentUserId) });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>
    /// Saves the brand (every field, profiles replaced). 400 validation; 404; 409
    /// <c>BRAND_PROFILE_IN_USE</c> with <c>campaigns: [{ campaignId, title }]</c>.
    /// </summary>
    [HttpPost("update")]
    [ProducesResponseType(typeof(BrandResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(BrandProfileInUseResult), StatusCodes.Status409Conflict)]
    public IActionResult Update([FromBody] BrandSaveInfo dto)
    {
        try
        {
            return Ok(new BrandResult { Sucesso = true, Brand = _brandService.Update(dto, CurrentUserId) });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Deletes a brand without campaigns. 404; 409 <c>BRAND_HAS_CAMPAIGNS</c>.</summary>
    [HttpDelete("delete/{id}")]
    [ProducesResponseType(typeof(StatusResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(CodedStatusResult), StatusCodes.Status409Conflict)]
    public IActionResult Delete(long id)
    {
        try
        {
            _brandService.Delete(id, CurrentUserId);
            return Ok(new StatusResult { Sucesso = true, Mensagem = MSG_BRAND_DELETED, Erros = Array.Empty<string>() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }

    /// <summary>Catalog of networks: <c>network</c>, <c>name</c>, <c>domains</c>, <c>entryTypes</c>, <c>contentUrlHasProfile</c>.</summary>
    [HttpGet("networks")]
    [ProducesResponseType(typeof(BrandNetworksResult), StatusCodes.Status200OK)]
    public IActionResult Networks()
    {
        try
        {
            return Ok(new BrandNetworksResult { Sucesso = true, Networks = _brandService.Networks() });
        }
        catch (Exception ex)
        {
            return HandleException(ex);
        }
    }
}
