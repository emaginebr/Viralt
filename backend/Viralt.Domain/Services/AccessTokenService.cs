using FluentValidation;
using Microsoft.Extensions.Options;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.AccessToken;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IAccessTokenService"/>
public class AccessTokenService : IAccessTokenService
{
    public const string MSG_INVALID_TOKEN_DATA = "Dados do token inválidos.";
    public const string MSG_TOO_MANY_TOKENS = "Você já tem 10 tokens ativos. Revogue um antes de criar outro.";
    public const string MSG_TOKEN_NOT_FOUND = "Token não encontrado.";
    public const string MSG_TOKEN_CREATED = "Token criado. Copie agora: ele não será mostrado de novo.";

    private readonly IPersonalAccessTokenRepository<PersonalAccessToken> _tokenRepository;
    private readonly IUserRepository<User> _userRepository;
    private readonly IValidator<AccessTokenInsertInfo> _validator;
    private readonly IPlanLimitService _planLimits;
    private readonly McpSettings _mcpSettings;
    private readonly TimeProvider _timeProvider;

    public AccessTokenService(
        IPersonalAccessTokenRepository<PersonalAccessToken> tokenRepository,
        IUserRepository<User> userRepository,
        IValidator<AccessTokenInsertInfo> validator,
        IPlanLimitService planLimits,
        IOptions<McpSettings> mcpSettings = null,
        TimeProvider timeProvider = null)
    {
        _tokenRepository = tokenRepository;
        _userRepository = userRepository;
        _validator = validator;
        _planLimits = planLimits ?? throw new ArgumentNullException(nameof(planLimits));
        _mcpSettings = mcpSettings?.Value ?? new McpSettings();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<AccessTokenListResult> ListAsync(long userId)
    {
        var now = Now();
        var tokens = await _tokenRepository.ListByUserAsync(userId);
        return new AccessTokenListResult
        {
            Sucesso = true,
            Tokens = tokens.Select(t => MapToDto(t, now)).ToList(),
            ActiveCount = tokens.Count(t => t.IsActive(now)),
            MaxActive = PersonalAccessToken.MAX_ACTIVE_PER_USER
        };
    }

    public async Task<AccessTokenCreatedResult> CreateAsync(long userId, AccessTokenInsertInfo info)
    {
        // Feature 017: tokens exist only for the MCP → plans with MCP only (403 PLAN_LIMIT_REACHED, limit: mcp).
        _planLimits.EnsureMcpAllowed(userId);

        if (info == null)
            throw new DomainValidationException(MSG_INVALID_TOKEN_DATA, new[] { AccessTokenInsertValidator.MSG_NAME_REQUIRED },
                AccessTokenCodes.NAME_REQUIRED);

        var validation = _validator.Validate(info);
        if (!validation.IsValid)
        {
            var first = validation.Errors[0];
            throw new DomainValidationException(first.ErrorMessage,
                validation.Errors.Select(e => e.ErrorMessage).Distinct(), first.ErrorCode);
        }

        var now = Now();
        if (await _tokenRepository.CountActiveByUserAsync(userId, now) >= PersonalAccessToken.MAX_ACTIVE_PER_USER)
            throw new DomainValidationException(MSG_TOO_MANY_TOKENS, new[] { MSG_TOO_MANY_TOKENS }, AccessTokenCodes.TOO_MANY_TOKENS);

        var (token, value) = PersonalAccessToken.Create(userId, info.Name.Trim(), DbClock.ToDb(info.ExpiresAt), now);
        token = await _tokenRepository.InsertAsync(token);

        return new AccessTokenCreatedResult
        {
            Sucesso = true,
            Mensagem = MSG_TOKEN_CREATED,
            Token = MapToDto(token, now),
            Value = value
        };
    }

    public async Task RevokeAsync(long userId, long patId)
    {
        if (!await _tokenRepository.RevokeAsync(patId, userId, Now()))
            throw new NotFoundException(MSG_TOKEN_NOT_FOUND);
    }

    public async Task<AccessTokenValidation> ValidateAsync(string value)
    {
        if (!PersonalAccessToken.HasValidShape(value))
            return null;

        var token = await _tokenRepository.GetByHashAsync(PersonalAccessToken.HashValue(value));
        if (token == null || !token.IsActive(Now()))
            return null;

        // Removed or deactivated account: refused. The password lockout does not block tokens.
        var user = await _userRepository.GetByIdAsync(token.UserId);
        if (user == null || !user.IsActive)
            return null;

        // Feature 017: a valid token of an account whose effective plan has no MCP is refused with
        // 403 PLAN_LIMIT_REACHED (not 401): the token is kept and works again after an upgrade.
        var mcpAllowed = await _planLimits.IsMcpAllowedAsync(user.UserId);
        return new AccessTokenValidation { PatId = token.PatId, User = user, McpAllowed = mcpAllowed };
    }

    public Task TouchLastUsedAsync(long patId) =>
        _tokenRepository.TouchLastUsedAsync(patId, Now(), PersonalAccessToken.LAST_USED_RESOLUTION);

    public McpSettingsInfo GetSettings() => new()
    {
        Sucesso = true,
        McpUrl = (_mcpSettings.PublicUrl ?? string.Empty).Trim(),
        TokenPrefix = PersonalAccessToken.VALUE_PREFIX,
        MaxActive = PersonalAccessToken.MAX_ACTIVE_PER_USER,
        MaxDays = PersonalAccessToken.MAX_DAYS
    };

    public static AccessTokenInfo MapToDto(PersonalAccessToken model, DateTime now) => new()
    {
        PatId = model.PatId,
        Name = model.Name,
        TokenPrefix = model.TokenPrefix,
        CreatedAt = model.CreatedAt,
        ExpiresAt = model.ExpiresAt,
        LastUsedAt = model.LastUsedAt,
        RevokedAt = model.RevokedAt,
        Status = model.GetStatus(now)
    };

    private DateTime Now() => DbClock.UtcNow(_timeProvider);
}
