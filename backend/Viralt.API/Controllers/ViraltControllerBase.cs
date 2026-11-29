using System;
using Microsoft.AspNetCore.Mvc;
using Viralt.API.Extensions;
using Viralt.Domain.Exceptions;
using Viralt.DTO.Domain;

namespace Viralt.API.Controllers;

/// <summary>
/// Base for the authenticated controllers: exposes the current organizer and maps the domain
/// exceptions to HTTP statuses with the <c>{ sucesso, mensagem, erros }</c> body.
/// </summary>
public abstract class ViraltControllerBase : ControllerBase
{
    protected long CurrentUserId => User.GetUserId();

    protected IActionResult HandleException(Exception ex) => ex switch
    {
        NotFoundException => NotFound(Fail(ex.Message)),
        UnauthorizedException => Unauthorized(Fail(ex.Message)),
        ConflictException => Conflict(Fail(ex.Message)),
        DomainValidationException validation => BadRequest(new StatusResult
        {
            Sucesso = false,
            Mensagem = validation.Message,
            Erros = validation.Errors
        }),
        _ => StatusCode(500, ex.Message)
    };

    protected static StatusResult Fail(string message) => new()
    {
        Sucesso = false,
        Mensagem = message,
        Erros = Array.Empty<string>()
    };
}
