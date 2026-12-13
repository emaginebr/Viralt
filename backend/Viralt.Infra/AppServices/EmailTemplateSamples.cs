using Viralt.Domain.Utils;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.Infra.AppServices;

/// <summary>
/// Sample data of the e-mail templates (<c>EmailTemplates/README.md</c> §5, from
/// <c>docs/design/email/README.md</c>): used by the Development preview
/// (<c>GET api/dev/email-preview/{templateId}</c>, research R12) and by the "no <c>{{</c> left" test.
/// The campaign title with <c>&amp;</c> checks the escape.
/// </summary>
public static class EmailTemplateSamples
{
    public const string SITE_URL = "https://viralt.site";
    public const string ORGANIZER_NAME = "Marina Costa";
    public const string PARTICIPANT_NAME = "Ana Souza";
    public const string CAMPAIGN_TITLE = "Kit Verão & Praia";
    /// <summary>Brand of the campaign (feature 014); empty in the alternative sample (legacy campaign without brand).</summary>
    public const string BRAND_NAME = "Loja Sol & Mar";
    public const string ACCOUNT_CONFIRM_LINK = SITE_URL + "/account/confirm-email?code=Hk3pV9sQ1xL7bT2mW5zR8cN4dF6gJ0aYuE1iO3qP9tS";
    public const string RESET_LINK = SITE_URL + "/account/reset-password?token=Zr8tB2nM6vC1xL4kJ7hG0fD3sA9pQ5wE2rT8yU1iO6";
    public const string FORGOT_LINK = SITE_URL + "/account/recovery-password";
    public const string CHANGED_AT = "07/12/2026 às 14:32 (horário de Brasília)";
    public const string PARTICIPANT_CONFIRM_LINK = SITE_URL + "/c/kit-verao/confirm-email?code=q9X2mB7rTz4Kc1VwH8nL0pYd3sEa6fGj5uRi2oQ7xZk";
    public const string REFERRAL_LINK = SITE_URL + "/c/kit-verao?ref=K7P2QX";
    public const string PRIZE_TITLE = "Kit Verão completo (cadeira, guarda-sol e bolsa térmica)";
    public const string TOKEN_NAME = "Claude no notebook & casa";
    public const string TOKEN_PREFIX = "vrt_pat_Ab3x";
    public const string TOKEN_DAYS = "7";
    public const string MANAGE_TOKENS_URL = SITE_URL + "/account/access-tokens";
    /// <summary>Feature 016: invite link of the team (token <c>vrt_inv_…</c>).</summary>
    public const string TEAM_INVITE_LINK = SITE_URL + "/invite/vrt_inv_Qm4tR8xK2pL7vB1nC9zW3sD6fG0hJ5aYuE1iO3qP9tS";
    public const string TEAM_INVITE_EXPIRES_AT = "18/12/2026 às 14:32 (horário de Brasília)";
    /// <summary>Feature 017: "Plano e pagamentos" page linked by the payment e-mails.</summary>
    public const string PLAN_URL = SITE_URL + "/account/plan";
    public const string PLAN_NAME = "Business";
    public const string PLAN_AMOUNT = "R$ 99,90";

    private static readonly IReadOnlyDictionary<string, string> TOKEN_EXPIRES_AT = new Dictionary<string, string>
    {
        ["pt"] = "16/12/2026 às 23:59 (horário de Brasília)",
        ["en"] = "Dec 16, 2026, 11:59 PM (Brasília time)",
        ["es"] = "16/12/2026 a las 23:59 (hora de Brasilia)"
    };

    private static readonly IReadOnlyDictionary<string, string> WELCOME_TEXT = new Dictionary<string, string>
    {
        ["pt"] = "Oi! Que bom ter você com a gente.\nO sorteio será no dia 20/12, ao vivo no nosso Instagram.\nBoa sorte & até lá!",
        ["en"] = "Hi! Great to have you with us.\nThe draw is on Dec 20, live on our Instagram.\nGood luck & see you there!",
        ["es"] = "¡Hola! Qué bueno tenerte con nosotros.\nEl sorteo será el 20/12, en vivo en nuestro Instagram.\n¡Buena suerte & hasta pronto!"
    };

    /// <summary>
    /// Fields of <paramref name="templateId"/> in <paramref name="language"/>. With
    /// <paramref name="alternative"/>: the optional parts empty (welcome without the confirmation
    /// block, invite without the inviter's name, participant e-mails without the "Viralt" line of the
    /// paid plans). Unknown id → empty dictionary.
    /// </summary>
    public static IReadOnlyDictionary<string, string> GetFields(string templateId, string language, bool alternative = false)
    {
        var bodyText = WELCOME_TEXT.TryGetValue((language ?? "pt").Trim().ToLowerInvariant(), out var text) ? text : WELCOME_TEXT["pt"];
        Dictionary<string, string> fields = templateId switch
        {
            EmailTemplateIds.ACCOUNT_WELCOME or EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL => new Dictionary<string, string>
            {
                ["name"] = ORGANIZER_NAME,
                ["confirmLink"] = ACCOUNT_CONFIRM_LINK
            },
            EmailTemplateIds.PASSWORD_RESET => new Dictionary<string, string>
            {
                ["name"] = ORGANIZER_NAME,
                ["resetLink"] = RESET_LINK
            },
            EmailTemplateIds.PASSWORD_CHANGED => new Dictionary<string, string>
            {
                ["name"] = ORGANIZER_NAME,
                ["changedAt"] = CHANGED_AT,
                ["forgotLink"] = FORGOT_LINK
            },
            EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL => new Dictionary<string, string>
            {
                ["name"] = PARTICIPANT_NAME,
                ["campaignTitle"] = CAMPAIGN_TITLE,
                ["brandName"] = alternative ? string.Empty : BRAND_NAME,
                ["confirmLink"] = PARTICIPANT_CONFIRM_LINK
            },
            EmailTemplateIds.PARTICIPANT_WELCOME => new Dictionary<string, string>
            {
                ["name"] = PARTICIPANT_NAME,
                ["campaignTitle"] = CAMPAIGN_TITLE,
                ["brandName"] = alternative ? string.Empty : BRAND_NAME,
                ["subject"] = string.Empty,
                ["body"] = HtmlText.EncodeWithLineBreaks(bodyText),
                ["bodyText"] = bodyText,
                ["referralLink"] = REFERRAL_LINK,
                ["confirmLink"] = alternative ? string.Empty : PARTICIPANT_CONFIRM_LINK
            },
            EmailTemplateIds.FRIEND_INVITE => new Dictionary<string, string>
            {
                ["inviterName"] = alternative ? string.Empty : PARTICIPANT_NAME,
                ["campaignTitle"] = CAMPAIGN_TITLE,
                ["brandName"] = alternative ? string.Empty : BRAND_NAME,
                ["campaignLink"] = REFERRAL_LINK
            },
            EmailTemplateIds.WINNER_NOTIFICATION => new Dictionary<string, string>
            {
                ["name"] = PARTICIPANT_NAME,
                ["campaignTitle"] = CAMPAIGN_TITLE,
                ["brandName"] = alternative ? string.Empty : BRAND_NAME,
                ["prizeTitle"] = PRIZE_TITLE
            },
            EmailTemplateIds.ACCESS_TOKEN_EXPIRING => new Dictionary<string, string>
            {
                ["name"] = alternative ? string.Empty : ORGANIZER_NAME,
                ["tokenName"] = TOKEN_NAME,
                ["tokenPrefix"] = TOKEN_PREFIX,
                ["expiresAt"] = TOKEN_EXPIRES_AT.TryGetValue((language ?? "pt").Trim().ToLowerInvariant(), out var expiresAt)
                    ? expiresAt
                    : TOKEN_EXPIRES_AT["pt"],
                ["days"] = TOKEN_DAYS,
                ["manageUrl"] = MANAGE_TOKENS_URL
            },
            EmailTemplateIds.TEAM_INVITE => new Dictionary<string, string>
            {
                ["ownerName"] = alternative ? "Loja Sol & Mar <Equipe>" : ORGANIZER_NAME,
                ["inviteLink"] = TEAM_INVITE_LINK,
                ["expiresAt"] = TEAM_INVITE_EXPIRES_AT
            },
            EmailTemplateIds.PAYMENT_CONFIRMED => new Dictionary<string, string>
            {
                ["name"] = alternative ? string.Empty : ORGANIZER_NAME,
                ["planName"] = PLAN_NAME,
                ["amount"] = alternative ? "R$ 74,92" : PLAN_AMOUNT,
                ["paymentMethod"] = alternative ? "PIX" : "cartão de crédito",
                ["paidAt"] = CHANGED_AT,
                ["renewsAt"] = alternative ? string.Empty : "06/01/2027",
                ["planUrl"] = PLAN_URL
            },
            EmailTemplateIds.PAYMENT_PENDING => new Dictionary<string, string>
            {
                ["name"] = alternative ? string.Empty : ORGANIZER_NAME,
                ["planName"] = PLAN_NAME,
                ["amount"] = PLAN_AMOUNT,
                ["paymentMethod"] = alternative ? "boleto" : "PIX",
                ["dueDate"] = alternative ? string.Empty : "06/01/2027",
                ["payUrl"] = PLAN_URL
            },
            EmailTemplateIds.PAYMENT_OVERDUE => new Dictionary<string, string>
            {
                ["name"] = alternative ? string.Empty : ORGANIZER_NAME,
                ["planName"] = PLAN_NAME,
                ["amount"] = PLAN_AMOUNT,
                ["graceUntil"] = alternative ? string.Empty : "13/01/2027",
                ["reminder"] = alternative ? "true" : string.Empty,
                ["payUrl"] = PLAN_URL
            },
            EmailTemplateIds.PLAN_DOWNGRADED => new Dictionary<string, string>
            {
                ["name"] = alternative ? string.Empty : ORGANIZER_NAME,
                ["previousPlanName"] = PLAN_NAME,
                ["planUrl"] = PLAN_URL
            },
            EmailTemplateIds.SUBSCRIPTION_CANCELED => new Dictionary<string, string>
            {
                ["name"] = alternative ? string.Empty : ORGANIZER_NAME,
                ["planName"] = PLAN_NAME,
                ["endsAt"] = alternative ? string.Empty : "06/01/2027",
                ["planUrl"] = PLAN_URL
            },
            _ => new Dictionary<string, string>()
        };
        if (fields.Count == 0)
            return fields;
        // Feature 017: "Viralt" footer line of the layout. The alternative variant of a participant e-mail
        // previews a paid plan (no badge); organizer e-mails always show it.
        var participant = fields.ContainsKey("brandName");
        fields["showViraltBadge"] = alternative && participant ? string.Empty : "true";
        return fields;
    }
}
