using FluentValidation;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Validators;

/// <summary>
/// Input rules of an entry method (contracts/entry-methods-api.md §1). Ownership and existence
/// are checked by <see cref="Services.CampaignEntryService"/> before this validator runs.
/// </summary>
public class CampaignEntryValidator : AbstractValidator<CampaignEntryDefinitionInfo>
{
    public const int TITLE_MAX_LENGTH = 300;
    public const int TARGET_URL_MAX_LENGTH = 500;

    public const string ENTRY_TYPE_UNAVAILABLE = "entryType: tipo de ação indisponível";
    public const string TITLE_REQUIRED = "title: informe o rótulo";
    public const string TITLE_TOO_LONG = "title: o rótulo deve ter no máximo 300 caracteres";
    public const string ENTRIES_MIN = "entries: os pontos devem ser no mínimo 1";
    public const string UNLOCK_NEGATIVE = "unlockAfterPoints: não pode ser negativo";
    public const string MANDATORY_WITH_UNLOCK = "unlockAfterPoints: uma ação obrigatória não pode ter desbloqueio";
    public const string TARGET_URL_REQUIRED = "targetUrl: informe a URL da página";
    public const string TARGET_URL_INVALID = "targetUrl: informe uma URL absoluta http ou https";
    public const string TARGET_URL_TOO_LONG = "targetUrl: a URL deve ter no máximo 500 caracteres";

    public CampaignEntryValidator()
    {
        RuleFor(x => x.EntryType)
            .Must(EntryActionTypes.IsEnabled).WithMessage(ENTRY_TYPE_UNAVAILABLE);

        RuleFor(x => x.Title)
            .Cascade(CascadeMode.Stop)
            .Must(title => !string.IsNullOrWhiteSpace(title)).WithMessage(TITLE_REQUIRED)
            .MaximumLength(TITLE_MAX_LENGTH).WithMessage(TITLE_TOO_LONG);

        RuleFor(x => x.Entries)
            .GreaterThanOrEqualTo(1).WithMessage(ENTRIES_MIN);

        RuleFor(x => x.UnlockAfterPoints)
            .GreaterThanOrEqualTo(0).WithMessage(UNLOCK_NEGATIVE);

        RuleFor(x => x.UnlockAfterPoints)
            .Equal(0).WithMessage(MANDATORY_WITH_UNLOCK)
            .When(x => x.Mandatory && x.UnlockAfterPoints > 0);

        When(x => x.EntryType == (int)EntryActionType.VisitPage, () =>
        {
            RuleFor(x => x.TargetUrl)
                .Cascade(CascadeMode.Stop)
                .Must(url => !string.IsNullOrWhiteSpace(url)).WithMessage(TARGET_URL_REQUIRED)
                .MaximumLength(TARGET_URL_MAX_LENGTH).WithMessage(TARGET_URL_TOO_LONG)
                .Must(IsAbsoluteHttpUrl).WithMessage(TARGET_URL_INVALID);
        });
    }

    /// <summary>Absolute URL with the http or https scheme and a host.</summary>
    public static bool IsAbsoluteHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);
}
