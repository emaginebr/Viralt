using FluentValidation;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.AccessToken;

namespace Viralt.Domain.Validators;

/// <summary>
/// Input rules of <c>POST api/AccessToken/insert</c> (feature 013, data-model): name 1–60 characters
/// after trim; expiration more than 1 hour and at most 366 days from now. Each failure carries its
/// <see cref="AccessTokenCodes"/> as the error code. The 10-active limit needs the database and lives
/// in <see cref="Services.AccessTokenService"/>.
/// </summary>
public class AccessTokenInsertValidator : AbstractValidator<AccessTokenInsertInfo>
{
    public const string MSG_NAME_REQUIRED = "Informe um nome para o token.";
    public const string MSG_NAME_TOO_LONG = "O nome do token pode ter no máximo 60 caracteres.";
    public const string MSG_EXPIRES_AT_INVALID = "A expiração deve ser entre 1 hora e 366 dias a partir de agora.";

    public AccessTokenInsertValidator(TimeProvider timeProvider = null)
    {
        var clock = timeProvider ?? TimeProvider.System;

        RuleFor(x => x.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name))
            .WithErrorCode(AccessTokenCodes.NAME_REQUIRED)
            .WithMessage(MSG_NAME_REQUIRED)
            .DependentRules(() =>
            {
                RuleFor(x => x.Name)
                    .Must(name => name.Trim().Length <= PersonalAccessToken.NAME_MAX_LENGTH)
                    .WithErrorCode(AccessTokenCodes.NAME_TOO_LONG)
                    .WithMessage(MSG_NAME_TOO_LONG);
            });

        RuleFor(x => x.ExpiresAt)
            .Must(expiresAt => IsValidExpiration(expiresAt, DbClock.UtcNow(clock)))
            .WithErrorCode(AccessTokenCodes.EXPIRES_AT_INVALID)
            .WithMessage(MSG_EXPIRES_AT_INVALID);
    }

    /// <summary>Refuses ≤ now + 1 hour and &gt; now + 366 days (both as UTC wall-clock).</summary>
    public static bool IsValidExpiration(DateTime expiresAt, DateTime now)
    {
        var value = DbClock.ToDb(expiresAt);
        return value > now.Add(PersonalAccessToken.MIN_VALIDITY)
               && value <= now.AddDays(PersonalAccessToken.MAX_DAYS);
    }
}
