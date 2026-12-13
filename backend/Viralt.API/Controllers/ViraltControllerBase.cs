using System;
using System.Linq;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.API.Extensions;
using Viralt.Domain.Exceptions;
using Viralt.DTO.Billing;
using Viralt.DTO.Brand;
using Viralt.DTO.Domain;
using Viralt.DTO.Storage;

namespace Viralt.API.Controllers;

/// <summary>
/// Base for the authenticated controllers: exposes the current organizer and maps the domain
/// exceptions to HTTP statuses with the <c>{ sucesso, mensagem, erros }</c> body.
/// </summary>
public abstract class ViraltControllerBase : ControllerBase
{
    /// <summary>Generic 502 message for storage failures: never exposes the key, bucket or credentials.</summary>
    public const string STORAGE_UNAVAILABLE = "Não foi possível salvar a imagem agora. Tente novamente em instantes.";

    protected long CurrentUserId => User.GetUserId();

    protected IActionResult HandleException(Exception ex) => ex switch
    {
        NotFoundException { Code: not null } notFound => NotFound(new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = notFound.Message,
            Code = notFound.Code,
            Erros = Array.Empty<string>()
        }),
        NotFoundException => NotFound(Fail(ex.Message)),
        UnauthorizedException => Unauthorized(Fail(ex.Message)),
        // Feature 017: 403 PLAN_LIMIT_REACHED with the limit, the usage and the plan that unlocks it.
        PlanLimitException planLimit => StatusCode(StatusCodes.Status403Forbidden, PlanLimitResult(planLimit)),
        ForbiddenException forbidden => StatusCode(StatusCodes.Status403Forbidden, new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = forbidden.Message,
            Code = forbidden.Code,
            Erros = Array.Empty<string>()
        }),
        // Feature 014: 409 BRAND_PROFILE_IN_USE lists the campaigns whose entries use the profile.
        BrandProfileInUseException inUse => Conflict(new BrandProfileInUseResult
        {
            Sucesso = false,
            Mensagem = inUse.Message,
            Code = inUse.Code,
            // Also as text, so clients that only read "erros" (MCP) can name the campaigns.
            Erros = inUse.Campaigns.Select(c => $"{c.CampaignId}: {c.Title}").ToList(),
            Campaigns = inUse.Campaigns.ToList()
        }),
        ConflictException { Code: not null } conflict => Conflict(new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = conflict.Message,
            Code = conflict.Code,
            Erros = Array.Empty<string>()
        }),
        ConflictException => Conflict(Fail(ex.Message)),
        // Feature 014: 400 BRAND_PROFILE_MISSING tells which network the brand lacks.
        BrandProfileMissingException missing => BadRequest(new BrandProfileMissingResult
        {
            Sucesso = false,
            Mensagem = missing.Message,
            Code = missing.Code,
            Erros = missing.Errors,
            Network = missing.Network
        }),
        DomainValidationException { Code: not null } coded => BadRequest(new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = coded.Message,
            Code = coded.Code,
            Erros = coded.Errors
        }),
        DomainValidationException validation => BadRequest(new StatusResult
        {
            Sucesso = false,
            Mensagem = validation.Message,
            Erros = validation.Errors
        }),
        InvalidImageException => BadRequest(Fail(ex.Message)),
        S3StorageException => StatusCode(StatusCodes.Status502BadGateway, Fail(STORAGE_UNAVAILABLE)),
        _ => StatusCode(500, ex.Message)
    };

    /// <summary>Body of the 403 <c>PLAN_LIMIT_REACHED</c> (feature 017, contracts/api-billing.md).</summary>
    public static PlanLimitResult PlanLimitResult(PlanLimitException ex) => new()
    {
        Sucesso = false,
        Mensagem = ex.Message,
        Code = ex.Code,
        // Also as text, so clients that only read "erros" (MCP) see the reason.
        Erros = new[] { ex.Message },
        Limit = ex.Limit,
        Current = ex.Current,
        Max = ex.Max,
        RequiredPlan = ex.RequiredPlan
    };

    protected static StatusResult Fail(string message) => new()
    {
        Sucesso = false,
        Mensagem = message,
        Erros = Array.Empty<string>()
    };
}
