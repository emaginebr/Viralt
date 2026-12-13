using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Viralt.API.Auth;

/// <summary>Wiring of the personal access token authentication (feature 013, research R4).</summary>
public static class PersonalAccessTokenExtensions
{
    /// <summary>
    /// Must run after <c>AddViraltAuthentication</c> (JWT Bearer). Adds the
    /// <see cref="PersonalAccessTokenDefaults.SCHEME"/> scheme, makes the
    /// <see cref="PersonalAccessTokenDefaults.SMART_SCHEME"/> policy scheme the default (header
    /// <c>Bearer vrt_pat_…</c> → token; anything else → the existing JWT Bearer, unchanged) and
    /// registers the <see cref="PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY"/> policy.
    /// </summary>
    public static IServiceCollection AddPersonalAccessTokenAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(options =>
            {
                options.DefaultScheme = PersonalAccessTokenDefaults.SMART_SCHEME;
                options.DefaultAuthenticateScheme = PersonalAccessTokenDefaults.SMART_SCHEME;
                options.DefaultChallengeScheme = PersonalAccessTokenDefaults.SMART_SCHEME;
                options.DefaultForbidScheme = PersonalAccessTokenDefaults.SMART_SCHEME;
            })
            .AddPolicyScheme(PersonalAccessTokenDefaults.SMART_SCHEME, PersonalAccessTokenDefaults.SMART_SCHEME, options =>
            {
                options.ForwardDefaultSelector = context => PersonalAccessTokenDefaults.HasPersonalAccessToken(context.Request)
                    ? PersonalAccessTokenDefaults.SCHEME
                    : JwtBearerDefaults.AuthenticationScheme;
            })
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, PersonalAccessTokenHandler>(
                PersonalAccessTokenDefaults.SCHEME, null);

        services.AddAuthorization(options =>
        {
            options.AddPolicy(PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new InteractiveSessionRequirement()));
        });
        services.AddSingleton<IAuthorizationHandler, InteractiveSessionHandler>();
        services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationMiddlewareResultHandler, ViraltAuthorizationResultHandler>();
        return services;
    }

    /// <summary>
    /// After <c>UseAuthentication</c>: a request that presents <c>Bearer vrt_pat_…</c> and was not
    /// authenticated by it gets the 401 <c>TOKEN_INVALID</c> right away, on any route — including
    /// <c>/graphql</c>, where HotChocolate would otherwise answer 200 with an auth error.
    /// </summary>
    public static IApplicationBuilder UseRejectInvalidPersonalAccessToken(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (context.User?.Identity?.IsAuthenticated != true
                && PersonalAccessTokenDefaults.HasPersonalAccessToken(context.Request))
            {
                // Feature 017: valid token, but the plan of the account has no MCP → 403 PLAN_LIMIT_REACHED.
                if (PersonalAccessTokenHandler.IsPlanRefused(context))
                    await PersonalAccessTokenHandler.WritePlanLimitAsync(context.Response);
                else
                    await PersonalAccessTokenHandler.WriteTokenInvalidAsync(context.Response);
                return;
            }
            await next();
        });
}
