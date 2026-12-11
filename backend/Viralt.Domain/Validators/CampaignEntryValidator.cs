using FluentValidation;
using Viralt.Domain.Utils;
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

    // Level 3 actions (feature 009, contracts/api.md §1).
    public const int REFERRAL_LIMIT_MIN = 1;
    public const int REFERRAL_LIMIT_MAX = 1000;
    public const int CONSENT_MAX_LENGTH = 300;
    public const int ORDER_LABEL_MAX_LENGTH = 300;
    public const int MIN_PREVIOUS_CAMPAIGNS_MIN = 1;
    public const int MIN_PREVIOUS_CAMPAIGNS_MAX = 10;
    public const int SURVEY_MAX_QUESTIONS = 10;

    public const string DAILY_NOT_ALLOWED = "daily: esta ação não pode ser diária";
    public const string REFERRAL_NOT_MANDATORY = "mandatory: a ação de indicação não pode ser obrigatória";
    public const string REFERRAL_LIMIT_RANGE = "referralLimit: o limite deve estar entre 1 e 1000";
    public const string CONSENT_REQUIRED = "entryLabel: informe o texto de consentimento";
    public const string CONSENT_TOO_LONG = "entryLabel: o texto de consentimento deve ter no máximo 300 caracteres";
    public const string UPLOAD_INSTRUCTIONS_REQUIRED = "instructions: informe o que o participante deve enviar";
    public const string ORDER_LABEL_TOO_LONG = "entryLabel: o rótulo deve ter no máximo 300 caracteres";
    public const string MIN_PREVIOUS_CAMPAIGNS_RANGE = "minPreviousCampaigns: o mínimo deve estar entre 1 e 10";
    public const string SURVEY_QUESTIONS_COUNT = "survey: inclua de 1 a 10 perguntas";

    // E-mail actions (feature 010, contracts/api.md §4).
    public const int INVITE_LIMIT_MIN = 1;
    public const int INVITE_LIMIT_MAX = 20;
    public const string INVITE_NOT_MANDATORY = "mandatory: a ação de convite não pode ser obrigatória";
    public const string INVITE_LIMIT_RANGE = "referralLimit: o limite de convites deve estar entre 1 e 20";

    // Instagram actions (feature 011, data-model §2, contracts/api.md §1).
    public const int MIN_MENTIONS_MIN = 1;
    public const int MIN_MENTIONS_MAX = 5;
    public const int INSTAGRAM_KEYWORD_MAX_LENGTH = 100;
    public const string INSTAGRAM_DAILY_NOT_ALLOWED = "daily: esta ação só pode ser feita uma vez";
    public const string INSTAGRAM_PROFILE_INVALID = "targetUrl: informe um perfil do Instagram (@usuario ou link)";
    public const string INSTAGRAM_POST_INVALID = "targetUrl: informe o link de uma publicação do Instagram";
    public const string MIN_MENTIONS_RANGE = "minMentions: quantidade de amigos entre 1 e 5";
    public const string INSTAGRAM_PUBLISH_TARGET_REQUIRED = "entryLabel: informe uma hashtag ou um perfil para mencionar";
    public const string INSTAGRAM_HASHTAGS_INVALID = "entryLabel: hashtags inválidas";
    public const string INSTAGRAM_KEYWORD_TOO_LONG = "entryLabel: a palavra exigida deve ter no máximo 100 caracteres";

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

        // Level 1: every link action (VisitPage included) requires an absolute http(s) URL, unless it
        // uses the brand profile (feature 014: resolved on read, the brand checks are in CampaignEntryService).
        When(x => EntryActionTypes.IsLink(x.EntryType) && !x.UseBrandProfile, () =>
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

        // 3, 4, 47, 50, 51: never daily (Instagram once-only actions have their own message below).
        RuleFor(x => x.Daily)
            .Equal(false).WithMessage(DAILY_NOT_ALLOWED)
            .When(x => EntryActionTypes.IsOnceOnly(x.EntryType) && !EntryActionTypes.IsInstagram(x.EntryType));

        ConfigureInstagramRules();

        // 3 Refer a friend: optional limit of referrals that earn points (one entry per campaign:
        // checked by CampaignEntryService, which knows the campaign).
        When(x => x.EntryType == (int)EntryActionType.ReferAFriend, () =>
        {
            // Credited only by friends' registrations: as a mandatory entry it would block the others.
            RuleFor(x => x.Mandatory)
                .Equal(false).WithMessage(REFERRAL_NOT_MANDATORY);

            RuleFor(x => x.ReferralLimit)
                .InclusiveBetween(REFERRAL_LIMIT_MIN, REFERRAL_LIMIT_MAX).WithMessage(REFERRAL_LIMIT_RANGE)
                .When(x => x.ReferralLimit.HasValue);
        });

        // 51 Invite by e-mail: points per invite sent; optional "invites that score" (referralLimit,
        // 1–20, null = 20). One entry per campaign: checked by CampaignEntryService.
        When(x => x.EntryType == (int)EntryActionType.EmailInvite, () =>
        {
            // Completed only through the invite form: as a mandatory entry it would block the others.
            RuleFor(x => x.Mandatory)
                .Equal(false).WithMessage(INVITE_NOT_MANDATORY);

            RuleFor(x => x.ReferralLimit)
                .InclusiveBetween(INVITE_LIMIT_MIN, INVITE_LIMIT_MAX).WithMessage(INVITE_LIMIT_RANGE)
                .When(x => x.ReferralLimit.HasValue);
        });

        // 4 Newsletter: the consent text goes in entryLabel.
        When(x => x.EntryType == (int)EntryActionType.NewsletterSubscription, () =>
        {
            RuleFor(x => x.EntryLabel)
                .Cascade(CascadeMode.Stop)
                .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage(CONSENT_REQUIRED)
                .MaximumLength(CONSENT_MAX_LENGTH).WithMessage(CONSENT_TOO_LONG);
        });

        // 5 Upload file: what to send (required).
        When(x => x.EntryType == (int)EntryActionType.UploadFile, () =>
        {
            RuleFor(x => x.Instructions)
                .Cascade(CascadeMode.Stop)
                .Must(text => !string.IsNullOrWhiteSpace(text)).WithMessage(UPLOAD_INSTRUCTIONS_REQUIRED)
                .MaximumLength(INSTRUCTIONS_MAX_LENGTH).WithMessage(INSTRUCTIONS_TOO_LONG);
        });

        // 16 Manual purchase: optional instructions and optional order number label.
        When(x => x.EntryType == (int)EntryActionType.ManualPurchase, () =>
        {
            RuleFor(x => x.Instructions)
                .MaximumLength(INSTRUCTIONS_MAX_LENGTH).WithMessage(INSTRUCTIONS_TOO_LONG);

            RuleFor(x => x.EntryLabel)
                .MaximumLength(ORDER_LABEL_MAX_LENGTH).WithMessage(ORDER_LABEL_TOO_LONG);
        });

        // 46 Survey: optional introduction and 1–10 questions (child validators per question/option).
        When(x => x.EntryType == (int)EntryActionType.Survey, () =>
        {
            RuleFor(x => x.Instructions)
                .MaximumLength(INSTRUCTIONS_MAX_LENGTH).WithMessage(INSTRUCTIONS_TOO_LONG);

            RuleFor(x => x.Survey)
                .Must(survey => survey?.Questions != null
                                && survey.Questions.Count >= 1
                                && survey.Questions.Count <= SURVEY_MAX_QUESTIONS
                                && survey.Questions.All(q => q != null))
                .WithMessage(SURVEY_QUESTIONS_COUNT);

            RuleForEach(x => x.Survey.Questions)
                .SetValidator((dto, question) => new EntrySurveyQuestionValidator(
                    dto.Survey.Questions.IndexOf(question), dto.Survey.Questions))
                .When(x => x.Survey?.Questions != null);
        });

        // 47 Loyalty bonus: minimum previous campaigns (null → 1, applied by CampaignEntryService).
        When(x => x.EntryType == (int)EntryActionType.LoyaltyBonus, () =>
        {
            RuleFor(x => x.MinPreviousCampaigns)
                .InclusiveBetween(MIN_PREVIOUS_CAMPAIGNS_MIN, MIN_PREVIOUS_CAMPAIGNS_MAX).WithMessage(MIN_PREVIOUS_CAMPAIGNS_RANGE)
                .When(x => x.MinPreviousCampaigns.HasValue);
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
    /// Instagram actions (feature 011, data-model §2). The target goes in <c>targetUrl</c> (profile
    /// for 2/52, optional for 57; post or reel for 53–56), the keyword (54) or hashtags (57) in
    /// <c>entryLabel</c> and the minimum of tagged friends (55) in <c>minMentions</c>. All of them are
    /// honor system: <c>requireVerification</c> is not validated here because <c>CampaignEntryService</c>
    /// always stores it false for Instagram actions. They may be
    /// mandatory (the refer-a-friend restriction does not apply).
    /// </summary>
    private void ConfigureInstagramRules()
    {
        // 2, 53, 54, 55: once only.
        RuleFor(x => x.Daily)
            .Equal(false).WithMessage(INSTAGRAM_DAILY_NOT_ALLOWED)
            .When(x => EntryActionTypes.IsInstagram(x.EntryType) && EntryActionTypes.IsOnceOnly(x.EntryType));

        // 2, 52: profile required (the brand profile, feature 014, when the campaign has a brand).
        RuleFor(x => x.TargetUrl)
            .Must(url => InstagramUrl.TryNormalizeProfile(url, out _)).WithMessage(INSTAGRAM_PROFILE_INVALID)
            .When(x => EntryActionTypes.IsInstagramProfile(x.EntryType) && !x.UseBrandProfile);

        // 53–56: post or reel required.
        RuleFor(x => x.TargetUrl)
            .Must(url => InstagramUrl.TryNormalizePost(url, out _)).WithMessage(INSTAGRAM_POST_INVALID)
            .When(x => EntryActionTypes.IsInstagramPost(x.EntryType));

        // 55: 1–5 friends; every other type keeps it null.
        RuleFor(x => x.MinMentions)
            .Must(value => value is >= MIN_MENTIONS_MIN and <= MIN_MENTIONS_MAX).WithMessage(MIN_MENTIONS_RANGE)
            .When(x => x.EntryType == (int)EntryActionType.InstagramTagFriends);
        RuleFor(x => x.MinMentions)
            .Null().WithMessage(MIN_MENTIONS_RANGE)
            .When(x => x.EntryType != (int)EntryActionType.InstagramTagFriends);

        // 54: optional keyword.
        RuleFor(x => x.EntryLabel)
            .MaximumLength(INSTAGRAM_KEYWORD_MAX_LENGTH).WithMessage(INSTAGRAM_KEYWORD_TOO_LONG)
            .When(x => x.EntryType == (int)EntryActionType.InstagramComment);

        // 57: hashtags and/or a profile to mention (at least one).
        When(x => x.EntryType == (int)EntryActionType.InstagramPublishPost, () =>
        {
            RuleFor(x => x.EntryLabel)
                .Must((dto, label) => !string.IsNullOrWhiteSpace(label) || !string.IsNullOrWhiteSpace(dto.TargetUrl) || dto.UseBrandProfile)
                .WithMessage(INSTAGRAM_PUBLISH_TARGET_REQUIRED);

            RuleFor(x => x.EntryLabel)
                .Must(InstagramUrl.AreValidHashtags).WithMessage(INSTAGRAM_HASHTAGS_INVALID)
                .When(x => !string.IsNullOrWhiteSpace(x.EntryLabel));

            RuleFor(x => x.TargetUrl)
                .Must(url => InstagramUrl.TryNormalizeProfile(url, out _)).WithMessage(INSTAGRAM_PROFILE_INVALID)
                .When(x => !string.IsNullOrWhiteSpace(x.TargetUrl));
        });

        RuleFor(x => x.Instructions)
            .MaximumLength(INSTRUCTIONS_MAX_LENGTH).WithMessage(INSTRUCTIONS_TOO_LONG)
            .When(x => EntryActionTypes.IsInstagram(x.EntryType));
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
