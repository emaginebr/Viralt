using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>Issues HS256 JWTs following the dotnet-auth standard.</summary>
public class TokenService : ITokenService
{
    private readonly JwtSettings _settings;
    private readonly TimeProvider _timeProvider;

    public TokenService(IOptions<JwtSettings> settings, TimeProvider timeProvider = null)
    {
        _settings = settings.Value;
        // Fail-fast: never issue a token signed with a missing/short secret.
        _settings.Validate();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public (string Token, DateTime ExpiresAt) Generate(long userId, string email, string name, IEnumerable<string> roles = null)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString(CultureInfo.InvariantCulture)),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Email, email ?? string.Empty),
            new(JwtRegisteredClaimNames.Name, name ?? string.Empty)
        };
        if (roles != null)
            claims.AddRange(roles.Select(role => new Claim("role", role)));

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        // `exp` has one-second granularity: truncating keeps expiresAt == exp.
        var expiresAt = TruncateToSeconds(now.AddDays(_settings.ExpirationDays));

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Secret)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }

    private static DateTime TruncateToSeconds(DateTime value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);
}
