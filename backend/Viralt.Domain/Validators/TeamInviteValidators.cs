using FluentValidation;
using Microsoft.Extensions.Options;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Settings;
using Viralt.DTO.Team;

namespace Viralt.Domain.Validators;

/// <summary>
/// <c>POST api/Team/invite-email</c> (feature 016): valid address up to 180 characters after trim
/// (<see cref="TeamCodes.INVALID_EMAIL"/>). Self invite, membership and limits need the database and live
/// in <see cref="Services.TeamInviteService"/>.
/// </summary>
public class InviteEmailInputValidator : AbstractValidator<InviteEmailInput>
{
    public const string MSG_INVALID_EMAIL = "Informe um e-mail válido.";

    public InviteEmailInputValidator()
    {
        RuleFor(x => x.Email)
            .Must(IsValid)
            .WithErrorCode(TeamCodes.INVALID_EMAIL)
            .WithMessage(MSG_INVALID_EMAIL);
    }

    public static bool IsValid(string email)
    {
        var normalized = User.NormalizeEmail(email);
        return normalized.Length > 0 && normalized.Length <= TeamInvite.EMAIL_MAX_LENGTH && EmailValidator.IsValidEmail(normalized);
    }
}

/// <summary>
/// <c>POST api/Team/invite-link</c> (feature 016): validity 1–<c>Teams:LinkInviteMaxDays</c> days (null =
/// default), uses 1–100 or null (unlimited); failures carry <see cref="TeamCodes.INVALID_INVITE_LINK"/>.
/// </summary>
public class InviteLinkInputValidator : AbstractValidator<InviteLinkInput>
{
    public const int MAX_USES = 100;
    public const string MSG_EXPIRES = "A validade do link deve ser de 1 a {0} dias.";
    public const string MSG_MAX_USES = "O limite de usos deve ser de 1 a 100 (ou vazio para ilimitado).";

    public InviteLinkInputValidator(IOptions<TeamSettings> settings = null)
    {
        var maxDays = (settings?.Value ?? new TeamSettings()).EffectiveLinkInviteMaxDays;

        RuleFor(x => x.ExpiresInDays)
            .Must(days => days == null || (days >= 1 && days <= maxDays))
            .WithErrorCode(TeamCodes.INVALID_INVITE_LINK)
            .WithMessage(string.Format(MSG_EXPIRES, maxDays));

        RuleFor(x => x.MaxUses)
            .Must(uses => uses == null || (uses >= 1 && uses <= MAX_USES))
            .WithErrorCode(TeamCodes.INVALID_INVITE_LINK)
            .WithMessage(MSG_MAX_USES);
    }
}
