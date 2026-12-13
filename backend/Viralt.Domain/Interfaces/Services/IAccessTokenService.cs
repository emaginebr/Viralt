using Viralt.Domain.Models;
using Viralt.DTO.AccessToken;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Personal access tokens of the organizers (feature 013): create (value shown once), list, revoke,
/// and validate a value presented in <c>Authorization: Bearer vrt_pat_…</c>.
/// </summary>
public interface IAccessTokenService
{
    /// <summary>Tokens of <paramref name="userId"/>, newest first, with the active count.</summary>
    Task<AccessTokenListResult> ListAsync(long userId);

    /// <summary>
    /// Creates a token. Invalid input or 10 active tokens → <c>DomainValidationException</c> with
    /// <c>NAME_REQUIRED</c>, <c>NAME_TOO_LONG</c>, <c>EXPIRES_AT_INVALID</c> or <c>TOO_MANY_TOKENS</c>;
    /// plan without MCP → <c>PlanLimitException</c> (403 <c>PLAN_LIMIT_REACHED</c>, feature 017).
    /// </summary>
    Task<AccessTokenCreatedResult> CreateAsync(long userId, AccessTokenInsertInfo info);

    /// <summary>Revokes (idempotent). Token missing or of another organizer → <c>NotFoundException</c>.</summary>
    Task RevokeAsync(long userId, long patId);

    /// <summary>
    /// Owner of a valid token value: active token (not revoked, not expired) of an existing, active
    /// user. Anything else → null (the caller answers the same way for every case). A valid token of an
    /// account whose plan has no MCP comes back with <see cref="AccessTokenValidation.McpAllowed"/> = false.
    /// </summary>
    Task<AccessTokenValidation> ValidateAsync(string value);

    /// <summary>Writes <c>last_used_at</c> at most once per minute.</summary>
    Task TouchLastUsedAsync(long patId);

    /// <summary>Data of the "How to use" section (<c>GET api/AccessToken/settings</c>).</summary>
    McpSettingsInfo GetSettings();
}

/// <summary>Result of <see cref="IAccessTokenService.ValidateAsync"/>.</summary>
public sealed class AccessTokenValidation
{
    public long PatId { get; init; }
    public User User { get; init; }
    /// <summary>Feature 017: the effective plan of the owner includes the MCP; false → 403 <c>PLAN_LIMIT_REACHED</c>.</summary>
    public bool McpAllowed { get; init; } = true;
}
