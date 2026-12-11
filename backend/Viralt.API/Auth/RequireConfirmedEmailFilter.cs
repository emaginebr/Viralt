using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using Viralt.API.Extensions;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Access;
using Viralt.DTO.Domain;

namespace Viralt.API.Auth;

/// <summary>
/// Global MVC filter of feature 016 (FR-015, research R6): an authenticated action of the panel API
/// (JWT or personal access token, so the MCP too) answers 403 <c>EMAIL_NOT_CONFIRMED</c> while the account
/// e-mail is not confirmed. Anonymous actions, actions without <c>[Authorize]</c> and actions marked
/// <see cref="AllowUnconfirmedEmailAttribute"/> pass. The check reads the database through
/// <see cref="IAccessService.IsEmailConfirmedAsync"/> (30 s cache per user, invalidated on confirmation).
/// </summary>
public sealed class RequireConfirmedEmailFilter : IAsyncAuthorizationFilter
{
    public const string MSG_EMAIL_NOT_CONFIRMED = AccessService.MSG_EMAIL_NOT_CONFIRMED;

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (!metadata.OfType<IAuthorizeData>().Any()
            || metadata.OfType<IAllowAnonymous>().Any()
            || metadata.OfType<AllowUnconfirmedEmailAttribute>().Any())
            return;

        var user = context.HttpContext.User;
        if (user?.Identity?.IsAuthenticated != true)
            return; // the authorization middleware already answers 401

        long userId;
        try
        {
            userId = user.GetUserId();
        }
        catch (UnauthorizedException)
        {
            return;
        }

        var access = context.HttpContext.RequestServices.GetRequiredService<IAccessService>();
        if (await access.IsEmailConfirmedAsync(userId))
            return;

        context.Result = new ObjectResult(new CodedStatusResult
        {
            Sucesso = false,
            Mensagem = MSG_EMAIL_NOT_CONFIRMED,
            Code = AccessCodes.EMAIL_NOT_CONFIRMED,
            Erros = Array.Empty<string>()
        })
        {
            StatusCode = StatusCodes.Status403Forbidden
        };
    }
}
