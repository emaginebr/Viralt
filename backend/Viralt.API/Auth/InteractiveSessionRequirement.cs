using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace Viralt.API.Auth;

/// <summary>
/// Requirement of the <see cref="PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY"/> policy
/// (feature 013, FR-009): the user must be authenticated by the panel session (JWT Bearer), never by
/// a personal access token. A token gets 403 <c>INTERACTIVE_SESSION_REQUIRED</c>
/// (<see cref="ViraltAuthorizationResultHandler"/>); no session at all gets the usual 401.
/// </summary>
public sealed class InteractiveSessionRequirement : IAuthorizationRequirement
{
}

public sealed class InteractiveSessionHandler : AuthorizationHandler<InteractiveSessionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, InteractiveSessionRequirement requirement)
    {
        if (IsInteractiveSession(context.User))
            context.Succeed(requirement);
        return Task.CompletedTask;
    }

    /// <summary>Authenticated and not by a personal access token (no identity of that scheme, no <c>auth_method = pat</c>).</summary>
    public static bool IsInteractiveSession(ClaimsPrincipal user)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return false;
        if (user.Identities.Any(i => string.Equals(i.AuthenticationType, PersonalAccessTokenDefaults.SCHEME, StringComparison.Ordinal)))
            return false;
        return !user.HasClaim(PersonalAccessTokenDefaults.AUTH_METHOD_CLAIM, PersonalAccessTokenDefaults.AUTH_METHOD_PAT);
    }
}

/// <summary>
/// Writes the 403 JSON <c>{ sucesso: false, code: "INTERACTIVE_SESSION_REQUIRED", mensagem }</c> when
/// the failure comes from <see cref="InteractiveSessionRequirement"/>; every other result keeps the
/// default ASP.NET Core behavior.
/// </summary>
public sealed class ViraltAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden
            && authorizeResult.AuthorizationFailure?.FailedRequirements.OfType<InteractiveSessionRequirement>().Any() == true)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new
            {
                sucesso = false,
                code = Viralt.DTO.AccessToken.AccessTokenCodes.INTERACTIVE_SESSION_REQUIRED,
                mensagem = PersonalAccessTokenDefaults.MSG_INTERACTIVE_SESSION_REQUIRED,
                erros = Array.Empty<string>()
            });
            return;
        }

        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
