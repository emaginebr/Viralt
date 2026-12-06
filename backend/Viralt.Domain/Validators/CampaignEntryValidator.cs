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

    // Level 2 actions (feature 008, data-model §3).
    public const int INSTRUCTIONS_MAX_LENGTH = 500;
    public const int QUESTION_MAX_LENGTH = 300;
    public const int SECRET_CODE_MAX_LENGTH = 100;
    public const int WALLET_NETWORK_MAX_LENGTH = 60;
    public const int EVENT_TITLE_MAX_LENGTH = 300;

    public const string INSTRUCTIONS_REQUIRED = "instructions: informe a instrução";
    public const string INSTRUCTIONS_TOO_LONG = "instructions: o texto deve ter no máximo 500 caracteres";
    public const string QUESTION_REQUIRED = "entryLabel: informe a pergunta";
    public const string QUESTION_TOO_LONG = "entryLabel: a pergunta deve ter no máximo 300 caracteres";
    public const string SECRET_CODE_REQUIRED = "entryValue: informe o código secreto";
    public const string SECRET_CODE_TOO_LONG = "entryValue: o código deve ter no máximo 100 caracteres";
    public const string SECRET_CODE_SPACES = "entryValue: o código não pode começar nem terminar com espaço";
    public const string WALLET_NETWORK_TOO_LONG = "entryLabel: a rede deve ter no máximo 60 caracteres";
    public const string EVENT_TITLE_TOO_LONG = "entryLabel: o título do evento deve ter no máximo 300 caracteres";
    public const string EVENT_END_BEFORE_START = "eventEndAt: o fim do evento deve ser igual ou posterior ao início";
    /// <summary>
    /// AddToCalendar without <c>eventEndAt</c> needs the campaign end. The validator has no access to
    /// the campaign: <see cref="Services.CampaignEntryService"/> (insert/update) and
    /// <see cref="Services.CampaignService"/> (publication) apply this rule.
    /// </summary>
    public const string EVENT_END_REQUIRED = "eventEndAt: informe o fim do evento ou a data de término da campanha";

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

        // Level 1: every link action (VisitPage included) requires an absolute http(s) URL.
        When(x => EntryActionTypes.IsLink(x.EntryType), () =>
        {
            RuleFor(x => x.TargetUrl)
                .Cascade(CascadeMode.Stop)
                .Must(url => !string.IsNullOrWhiteSpace(url)).WithMessage(TARGET_URL_REQUIRED)
                .MaximumLength(TARGET_URL_MAX_LENGTH).WithMessage(TARGET_URL_TOO_LONG)
                .Must(IsAbsoluteHttpUrl).WithMessage(TARGET_URL_INVALID);
        });

        // 6 Custom action: instruction required, optional link.
        When(x => x.EntryType == (int)EntryActionType.CreateYourOwn, () =>
        {
            RuleFor(x => x.Instructions)
                .Cascade(CascadeMode.Stop)
                .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage(INSTRUCTIONS_REQUIRED)
                .MaximumLength(INSTRUCTIONS_MAX_LENGTH).WithMessage(INSTRUCTIONS_TOO_LONG);

            RuleFor(x => x.TargetUrl)
                .Cascade(CascadeMode.Stop)
                .MaximumLength(TARGET_URL_MAX_LENGTH).WithMessage(TARGET_URL_TOO_LONG)
                .Must(IsAbsoluteHttpUrl).WithMessage(TARGET_URL_INVALID)
                .When(x => !string.IsNullOrWhiteSpace(x.TargetUrl));
        });

        // 7 Bonus question: the question goes in entryLabel.
        When(x => x.EntryType == (int)EntryActionType.BonusFormField, () =>
        {
            RuleFor(x => x.EntryLabel)
                .Cascade(CascadeMode.Stop)
                .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage(QUESTION_REQUIRED)
                .MaximumLength(QUESTION_MAX_LENGTH).WithMessage(QUESTION_TOO_LONG);
        });

        // 8 Secret code: private code in entryValue, optional hint in instructions.
        When(x => x.EntryType == (int)EntryActionType.SecretCode, () =>
        {
            RuleFor(x => x.EntryValue)
                .Cascade(CascadeMode.Stop)
                .Must(code => !string.IsNullOrWhiteSpace(code)).WithMessage(SECRET_CODE_REQUIRED)
                .MaximumLength(SECRET_CODE_MAX_LENGTH).WithMessage(SECRET_CODE_TOO_LONG)
                .Must(code => code == code.Trim()).WithMessage(SECRET_CODE_SPACES);

            RuleFor(x => x.Instructions)
                .MaximumLength(INSTRUCTIONS_MAX_LENGTH).WithMessage(INSTRUCTIONS_TOO_LONG);
        });

        // 22 Crypto wallet: optional network label.
        When(x => x.EntryType == (int)EntryActionType.CryptoWallet, () =>
        {
            RuleFor(x => x.EntryLabel)
                .MaximumLength(WALLET_NETWORK_MAX_LENGTH).WithMessage(WALLET_NETWORK_TOO_LONG);
        });

        // 49 Add to calendar: optional title and dates (campaign end rule: see EVENT_END_REQUIRED).
        When(x => x.EntryType == (int)EntryActionType.AddToCalendar, () =>
        {
            RuleFor(x => x.EntryLabel)
                .MaximumLength(EVENT_TITLE_MAX_LENGTH).WithMessage(EVENT_TITLE_TOO_LONG);

            RuleFor(x => x.EventEndAt)
                .Must((dto, end) => end.Value >= dto.EventStartAt.Value).WithMessage(EVENT_END_BEFORE_START)
                .When(x => x.EventStartAt.HasValue && x.EventEndAt.HasValue);
        });
    }

    /// <summary>
    /// True when an AddToCalendar entry has an end: its own <c>eventEndAt</c> or the campaign
    /// <paramref name="campaignEndTime"/>. Other types always pass.
    /// </summary>
    public static bool HasCalendarEnd(int entryType, DateTime? eventEndAt, DateTime? campaignEndTime) =>
        entryType != (int)EntryActionType.AddToCalendar || eventEndAt.HasValue || campaignEndTime.HasValue;

    /// <summary>Absolute URL with the http or https scheme and a host.</summary>
    public static bool IsAbsoluteHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && !string.IsNullOrEmpty(uri.Host);
}
