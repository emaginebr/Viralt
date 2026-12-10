using System;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Viralt.API.Extensions;
using Viralt.Domain.Exceptions;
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
        NotFoundException => NotFound(Fail(ex.Message)),
        UnauthorizedException => Unauthorized(Fail(ex.Message)),
        ForbiddenException forbidden => StatusCode(StatusCodes.Status403Forbidden, new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = forbidden.Message,
            Code = forbidden.Code,
            Erros = Array.Empty<string>()
        }),
        ConflictException { Code: not null } conflict => Conflict(new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = conflict.Message,
            Code = conflict.Code,
            Erros = Array.Empty<string>()
        }),
        ConflictException => Conflict(Fail(ex.Message)),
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

    protected static StatusResult Fail(string message) => new()
    {
        Sucesso = false,
        Mensagem = message,
        Erros = Array.Empty<string>()
    };
}
