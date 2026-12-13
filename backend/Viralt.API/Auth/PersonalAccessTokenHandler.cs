using System;
using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.AccessToken;

namespace Viralt.API.Auth;

/// <summary>
/// Scheme <see cref="PersonalAccessTokenDefaults.SCHEME"/> (feature 013, research R4): validates
/// <c>Authorization: Bearer vrt_pat_…</c> by the SHA-256 of the value and builds the same claims as the
/// JWT (<c>sub</c>, <c>email</c>, <c>name</c>) plus <c>auth_method = pat</c> and <c>pat_id</c>, so
/// <c>User.GetUserId()</c>, <c>[Authorize]</c>, the GraphQL and the owner scoping work unchanged.
/// Invalid, expired, revoked token or missing/inactive user → one single 401 <c>TOKEN_INVALID</c>.
/// The token value is never logged (only <c>pat_id</c>).
/// </summary>
public class PersonalAccessTokenHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    private const string FAILURE = "Personal access token refused.";
    private const string PLAN_FAILURE = "Personal access token refused by the plan.";

    /// <summary>
    /// <c>HttpContext.Items</c> key set when a valid token was refused because the plan of the account has
    /// no MCP (feature 017): the challenge and the reject middleware answer 403 <c>PLAN_LIMIT_REACHED</c>.
    /// </summary>
    public const string PLAN_REFUSED_ITEM = "viralt:pat-plan-refused";

    public PersonalAccessTokenHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var value = PersonalAccessTokenDefaults.GetPersonalAccessToken(Request);
        if (value == null)
            return AuthenticateResult.NoResult();

        var service = Context.RequestServices.GetRequiredService<IAccessTokenService>();
        var validation = await service.ValidateAsync(value);
        if (validation == null)
        {
            Logger.LogInformation("Token de acesso pessoal recusado (inválido, expirado, revogado ou usuário inativo).");
            return AuthenticateResult.Fail(FAILURE);
        }

        if (!validation.McpAllowed)
        {
            Logger.LogInformation("Token de acesso {PatId} recusado: o plano da conta não inclui MCP.", validation.PatId);
            Context.Items[PLAN_REFUSED_ITEM] = true;
            return AuthenticateResult.Fail(PLAN_FAILURE);
        }

        try
        {
            await service.TouchLastUsedAsync(validation.PatId);
        }
        catch (Exception ex)
        {
            // Never blocks the request: the last-use date is informative only.
            Logger.LogWarning(ex, "Falha ao registrar o último uso do token de acesso {PatId}.", validation.PatId);
        }

        var user = validation.User;
        var claims = new[]
        {
            new Claim(PersonalAccessTokenDefaults.USER_ID_CLAIM, user.UserId.ToString(CultureInfo.InvariantCulture)),
            new Claim(PersonalAccessTokenDefaults.EMAIL_CLAIM, user.Email ?? string.Empty),
            new Claim(PersonalAccessTokenDefaults.NAME_CLAIM, user.Name ?? string.Empty),
            new Claim(PersonalAccessTokenDefaults.AUTH_METHOD_CLAIM, PersonalAccessTokenDefaults.AUTH_METHOD_PAT),
            new Claim(PersonalAccessTokenDefaults.PAT_ID_CLAIM, validation.PatId.ToString(CultureInfo.InvariantCulture))
        };
        var identity = new ClaimsIdentity(claims, Scheme.Name, PersonalAccessTokenDefaults.NAME_CLAIM, "role");
        Logger.LogDebug("Requisição autenticada pelo token de acesso {PatId}.", validation.PatId);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name));
    }

    /// <summary>
    /// 401 with <c>WWW-Authenticate: Bearer error="invalid_token"</c> and the contract body; a token refused
    /// by the plan gets the 403 <c>PLAN_LIMIT_REACHED</c> (feature 017).
    /// </summary>
    protected override Task HandleChallengeAsync(AuthenticationProperties properties) =>
        IsPlanRefused(Context) ? WritePlanLimitAsync(Response) : WriteTokenInvalidAsync(Response);

    /// <summary>True when the token of this request was valid but refused by the plan (no MCP).</summary>
    public static bool IsPlanRefused(HttpContext context) =>
        context.Items.TryGetValue(PLAN_REFUSED_ITEM, out var value) && value is true;

    /// <summary>403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: mcp</c>) with the same body as the controllers.</summary>
    public static async Task WritePlanLimitAsync(HttpResponse response)
    {
        if (response.HasStarted)
            return;
        response.StatusCode = StatusCodes.Status403Forbidden;
        await response.WriteAsJsonAsync(ViraltControllerBase.PlanLimitResult(PlanLimitService.McpException()));
    }

    public static async Task WriteTokenInvalidAsync(HttpResponse response)
    {
        if (response.HasStarted)
            return;
        response.StatusCode = StatusCodes.Status401Unauthorized;
        response.Headers[HeaderNames.WWWAuthenticate] = "Bearer error=\"invalid_token\"";
        await response.WriteAsJsonAsync(new
        {
            sucesso = false,
            code = AccessTokenCodes.TOKEN_INVALID,
            mensagem = PersonalAccessTokenDefaults.MSG_TOKEN_INVALID,
            erros = Array.Empty<string>()
        });
    }
}
