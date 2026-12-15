using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Transactional e-mails of feature 010 (research R3): fields + links → <see cref="IEmailTemplateService"/>
/// → <see cref="IMailerSendAppService"/>. Organizer e-mails are always pt; participant e-mails use the
/// participant's language, then the campaign's, then pt.
/// <para>
/// Feature 014 (research R9): participant e-mails of a campaign with a brand are sent as
/// <c>"{brand} via Viralt"</c> (address = <c>MailerSend__FromEmail</c>), reply to the brand contact
/// e-mail when it has one, and receive <c>brandName</c>. Legacy campaigns without brand keep the default
/// sender and an empty <c>brandName</c>.
/// </para>
/// <para>
/// Feature 017 (FR-012): the layout shows the "Viralt" footer line only when <c>showViraltBadge</c> is
/// filled. Organizer e-mails always show it; participant e-mails follow the plan of the campaign owner
/// (<see cref="IPlanLimitService.HasViraltBadge"/>; free plan = badge).
/// </para>
/// <para>
/// Feature 020 (research R5): outside production (<c>Deployment:Stage</c> ≠ Production) an e-mail whose
/// recipients all end with <c>@{Testing:EmailDomain}</c> is not sent to the provider: it is logged
/// (template id + recipient id, never the address) and reported to the caller as sent.
/// </para>
/// </summary>
public class EmailNotificationService : IEmailNotificationService
{
    public const string ACCOUNT_CONFIRM_PATH = "/account/confirm-email";
    public const string RESET_PASSWORD_PATH = "/account/reset-password";
    public const string RECOVERY_PASSWORD_PATH = "/account/recovery-password";
    public const string ACCESS_TOKENS_PATH = "/account/access-tokens";
    /// <summary>Feature 016: public page of a team invite (<c>/invite/{token}</c>).</summary>
    public const string TEAM_INVITE_PATH = "/invite/";
    /// <summary>Feature 017: "Plano e pagamentos" page of the panel (payment e-mails link here, never to the provider).</summary>
    public const string PLAN_PATH = "/account/plan";
    /// <summary>Organizer e-mails are pt-BR only (data-model "Modelos de e-mail").</summary>
    public const string ORGANIZER_LANGUAGE = "pt";

    /// <summary>Display name of the sender of participant e-mails of a brand: <c>"{brand} via Viralt"</c>.</summary>
    public const string BRAND_SENDER_FORMAT = "{0} via Viralt";

    /// <summary>Layout field (feature 017): non-blank shows the "Viralt" footer line.</summary>
    public const string SHOW_VIRALT_BADGE_FIELD = "showViraltBadge";

    private const string RECIPIENT_USER = "usuário";
    private const string RECIPIENT_CLIENT = "participante";
    private const string RECIPIENT_TEAM_INVITE = "convite de time";

    private readonly IEmailTemplateService _templateService;
    private readonly IMailerSendAppService _mailerSendAppService;
    private readonly FrontendSetting _frontendSetting;
    private readonly ILogger<EmailNotificationService> _logger;
    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly IPlanLimitService _planLimits;
    private readonly DeploymentSettings _deployment;
    private readonly TestingSettings _testing;

    public EmailNotificationService(
        IEmailTemplateService templateService,
        IMailerSendAppService mailerSendAppService,
        IOptions<FrontendSetting> frontendSetting,
        ILogger<EmailNotificationService> logger = null,
        IBrandRepository<Brand> brandRepository = null,
        IPlanLimitService planLimits = null,
        IOptions<DeploymentSettings> deployment = null,
        IOptions<TestingSettings> testing = null)
    {
        _templateService = templateService;
        _mailerSendAppService = mailerSendAppService;
        _frontendSetting = frontendSetting?.Value ?? new FrontendSetting();
        _logger = logger ?? NullLogger<EmailNotificationService>.Instance;
        _brandRepository = brandRepository;
        _planLimits = planLimits;
        // Without the settings (unit tests) the stage is Production: nothing is suppressed.
        _deployment = deployment?.Value ?? new DeploymentSettings();
        _testing = testing?.Value ?? new TestingSettings();
    }

    public Task<bool> SendAccountWelcomeAsync(User user, string confirmationCode) =>
        TrySendAsync(EmailTemplateIds.ACCOUNT_WELCOME, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.ACCOUNT_WELCOME, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["confirmLink"] = AccountConfirmLink(confirmationCode)
            }));

    public Task<bool> SendAccountConfirmationAsync(User user, string confirmationCode) =>
        TrySendAsync(EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.ACCOUNT_CONFIRM_EMAIL, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["confirmLink"] = AccountConfirmLink(confirmationCode)
            }));

    public Task<bool> SendPasswordResetAsync(User user, string resetToken) =>
        TrySendAsync(EmailTemplateIds.PASSWORD_RESET, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.PASSWORD_RESET, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["resetLink"] = $"{BaseUrl()}{RESET_PASSWORD_PATH}?token={Uri.EscapeDataString(Required(resetToken))}"
            }));

    public Task<bool> SendPasswordChangedAsync(User user, DateTime changedAtUtc) =>
        TrySendAsync(EmailTemplateIds.PASSWORD_CHANGED, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.PASSWORD_CHANGED, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["changedAt"] = FormatOrganizerDate(changedAtUtc),
                // Recovery page only: never a link that grants access directly.
                ["forgotLink"] = $"{BaseUrl()}{RECOVERY_PASSWORD_PATH}"
            }));

    public Task<bool> SendParticipantConfirmationAsync(Client client, Campaign campaign, string confirmationCode) =>
        TrySendAsync(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, RECIPIENT_CLIENT, client?.ClientId, () => BuildParticipantMail(
            EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, campaign, ParticipantLanguage(client, campaign), client.Email, client.Name,
            new Dictionary<string, string>
            {
                ["name"] = client.Name,
                ["campaignTitle"] = campaign.Title,
                ["confirmLink"] = ParticipantConfirmLink(campaign, confirmationCode)
            }));

    public Task<bool> SendParticipantWelcomeAsync(Client client, Campaign campaign, string confirmationCode) =>
        TrySendAsync(EmailTemplateIds.PARTICIPANT_WELCOME, RECIPIENT_CLIENT, client?.ClientId, () => BuildParticipantMail(
            EmailTemplateIds.PARTICIPANT_WELCOME, campaign, ParticipantLanguage(client, campaign), client.Email, client.Name,
            new Dictionary<string, string>
            {
                ["name"] = client.Name,
                ["campaignTitle"] = campaign.Title,
                // Organizer's subject and text (docs/design/email/README.md §4): the subject key is
                // always sent (blank → default subject of the template); body = text HTML-encoded with
                // <br> per line break, used raw ({{{body}}}); bodyText = the same text, plain (.txt).
                ["subject"] = campaign.WelcomeEmailSubject?.Trim() ?? string.Empty,
                ["body"] = OrganizerTextToHtml(campaign.WelcomeEmailBody),
                ["bodyText"] = OrganizerPlainText(campaign.WelcomeEmailBody),
                ["referralLink"] = CampaignLink(campaign, client.ReferralToken),
                ["confirmLink"] = string.IsNullOrEmpty(confirmationCode)
                    ? string.Empty
                    : ParticipantConfirmLink(campaign, confirmationCode)
            }));

    public Task<bool> SendFriendInviteAsync(Client inviter, Campaign campaign, string friendEmail) =>
        // Logged by the inviter id: the friend's e-mail never goes to the log.
        TrySendAsync(EmailTemplateIds.FRIEND_INVITE, RECIPIENT_CLIENT, inviter?.ClientId, () => BuildParticipantMail(
            EmailTemplateIds.FRIEND_INVITE, campaign, ParticipantLanguage(inviter, campaign), friendEmail, null,
            new Dictionary<string, string>
            {
                ["inviterName"] = inviter.Name?.Trim(),
                ["campaignTitle"] = campaign.Title,
                ["campaignLink"] = CampaignLink(campaign, inviter.ReferralToken)
            }));

    public Task<bool> SendAccessTokenExpiringAsync(User user, PersonalAccessToken token, int days) =>
        TrySendAsync(EmailTemplateIds.ACCESS_TOKEN_EXPIRING, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.ACCESS_TOKEN_EXPIRING, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["tokenName"] = token.Name,
                ["tokenPrefix"] = token.TokenPrefix,
                ["expiresAt"] = FormatOrganizerDate(token.ExpiresAt),
                ["days"] = days.ToString(CultureInfo.InvariantCulture),
                ["manageUrl"] = $"{BaseUrl()}{ACCESS_TOKENS_PATH}"
            }));

    public Task<bool> SendTeamInviteAsync(User owner, TeamInvite invite, string token) =>
        TrySendAsync(EmailTemplateIds.TEAM_INVITE, RECIPIENT_TEAM_INVITE, invite?.TeamInviteId, () => BuildMail(
            EmailTemplateIds.TEAM_INVITE, ORGANIZER_LANGUAGE, invite.Email, null,
            new Dictionary<string, string>
            {
                ["ownerName"] = string.IsNullOrWhiteSpace(owner?.Name) ? owner?.Email : owner.Name.Trim(),
                ["inviteLink"] = TeamInviteLink(token),
                ["expiresAt"] = FormatOrganizerDate(invite.ExpiresAt)
            }));

    public Task<bool> SendPaymentConfirmedAsync(User user, Order order, string planName, DateTime? planRenewsAt) =>
        TrySendAsync(EmailTemplateIds.PAYMENT_CONFIRMED, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.PAYMENT_CONFIRMED, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["planName"] = Required(planName),
                ["amount"] = FormatBrl(order.Amount),
                ["paymentMethod"] = PaymentMethodLabel(order.PaymentMethod),
                ["paidAt"] = FormatOrganizerDate(order.PaidAt ?? DbClock.UtcNow()),
                ["renewsAt"] = planRenewsAt.HasValue ? FormatOrganizerDay(planRenewsAt.Value) : string.Empty,
                ["planUrl"] = $"{BaseUrl()}{PLAN_PATH}"
            }));

    public Task<bool> SendPaymentPendingAsync(User user, Order order, string planName) =>
        TrySendAsync(EmailTemplateIds.PAYMENT_PENDING, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.PAYMENT_PENDING, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["planName"] = Required(planName),
                ["amount"] = FormatBrl(order.Amount),
                ["paymentMethod"] = PaymentMethodLabel(order.PaymentMethod),
                ["dueDate"] = order.DueDate.HasValue ? FormatOrganizerDay(order.DueDate.Value) : string.Empty,
                ["payUrl"] = $"{BaseUrl()}{PLAN_PATH}"
            }));

    public Task<bool> SendPaymentOverdueAsync(User user, string planName, decimal amount, DateTime? graceUntil, bool reminder) =>
        TrySendAsync(EmailTemplateIds.PAYMENT_OVERDUE, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.PAYMENT_OVERDUE, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["planName"] = Required(planName),
                ["amount"] = FormatBrl(amount),
                ["graceUntil"] = graceUntil.HasValue ? FormatOrganizerDay(graceUntil.Value) : string.Empty,
                ["reminder"] = reminder ? "true" : string.Empty,
                ["payUrl"] = $"{BaseUrl()}{PLAN_PATH}"
            }));

    public Task<bool> SendPlanDowngradedAsync(User user, string previousPlanName) =>
        TrySendAsync(EmailTemplateIds.PLAN_DOWNGRADED, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.PLAN_DOWNGRADED, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["previousPlanName"] = Required(previousPlanName),
                ["planUrl"] = $"{BaseUrl()}{PLAN_PATH}"
            }));

    public Task<bool> SendSubscriptionCanceledAsync(User user, string planName, DateTime? endsAt) =>
        TrySendAsync(EmailTemplateIds.SUBSCRIPTION_CANCELED, RECIPIENT_USER, user?.UserId, () => BuildMail(
            EmailTemplateIds.SUBSCRIPTION_CANCELED, ORGANIZER_LANGUAGE, user.Email, user.Name,
            new Dictionary<string, string>
            {
                ["name"] = user.Name,
                ["planName"] = Required(planName),
                ["endsAt"] = endsAt.HasValue ? FormatOrganizerDay(endsAt.Value) : string.Empty,
                ["planUrl"] = $"{BaseUrl()}{PLAN_PATH}"
            }));

    /// <summary>Public invite page with the token: <c>{Frontend:BaseUrl}/invite/{token}</c>.</summary>
    public string TeamInviteLink(string token) => $"{BaseUrl()}{TEAM_INVITE_PATH}{Uri.EscapeDataString(Required(token))}";

    public async Task SendWinnerNotificationAsync(Client client, Campaign campaign, Prize prize)
    {
        try
        {
            var mail = BuildParticipantMail(EmailTemplateIds.WINNER_NOTIFICATION, campaign, ParticipantLanguage(client, campaign),
                client.Email, client.Name,
                new Dictionary<string, string>
                {
                    ["name"] = client.Name,
                    ["campaignTitle"] = campaign.Title,
                    ["prizeTitle"] = prize?.Title
                });
            await SendOrSuppressAsync(mail, EmailTemplateIds.WINNER_NOTIFICATION, RECIPIENT_CLIENT, client?.ClientId);
        }
        catch (Exception ex)
        {
            LogFailure(ex, EmailTemplateIds.WINNER_NOTIFICATION, RECIPIENT_CLIENT, client?.ClientId);
            throw;
        }
    }

    /// <summary>Builds and sends; any exception is logged (template id + recipient id only) and turns into false.</summary>
    private async Task<bool> TrySendAsync(string templateId, string recipientKind, long? recipientId, Func<MailerInfo> build)
    {
        try
        {
            await SendOrSuppressAsync(build(), templateId, recipientKind, recipientId);
            return true;
        }
        catch (Exception ex)
        {
            LogFailure(ex, templateId, recipientKind, recipientId);
            return false;
        }
    }

    /// <summary>
    /// Single send point: outside production, a mail addressed only to the test domain is suppressed
    /// (logged without the address); everything else goes to <see cref="IMailerSendAppService"/>.
    /// </summary>
    private async Task SendOrSuppressAsync(MailerInfo mail, string templateId, string recipientKind, long? recipientId)
    {
        if (IsSuppressed(mail))
        {
            _logger.LogInformation("E-mail suppressed for test domain: {TemplateId} for the {RecipientKind} {RecipientId}",
                templateId, recipientKind, recipientId);
            return;
        }
        await _mailerSendAppService.SendMail(mail);
    }

    /// <summary>Stage not Production and every recipient in <c>@{Testing:EmailDomain}</c>.</summary>
    public bool IsSuppressed(MailerInfo mail) =>
        !_deployment.IsProduction
        && mail?.To != null && mail.To.Count > 0
        && mail.To.All(r => _testing.IsTestEmail(r?.Email));

    private void LogFailure(Exception ex, string templateId, string recipientKind, long? recipientId)
    {
        // The exception messages never carry the link, the code nor the body (MailerSendException,
        // EmailTemplateException and the configuration errors below only describe the failure).
        _logger.LogError(ex, "Falha ao enviar o e-mail {TemplateId} para o {RecipientKind} {RecipientId}",
            templateId, recipientKind, recipientId);
    }

    private MailerInfo BuildMail(string templateId, string language, string toEmail, string toName,
        IReadOnlyDictionary<string, string> fields, bool showViraltBadge = true)
    {
        if (string.IsNullOrWhiteSpace(toEmail))
            throw new InvalidOperationException("Destinatário sem e-mail.");

        // Layout block {{#showViraltBadge}}: any non-blank value shows the "Viralt" footer line.
        var withBadge = new Dictionary<string, string>(fields)
        {
            [SHOW_VIRALT_BADGE_FIELD] = showViraltBadge ? "true" : string.Empty
        };
        var rendered = _templateService.Render(templateId, language, withBadge);
        return new MailerInfo
        {
            From = null, // sender comes from MailerSend__FromEmail / MailerSend__FromName (Infra)
            To = new List<MailerRecipientInfo>
            {
                new() { Email = toEmail.Trim(), Name = SafeName(toName, toEmail) }
            },
            Subject = rendered.Subject,
            Html = rendered.Html,
            Text = rendered.Text,
            Tags = new List<string> { templateId }
        };
    }

    /// <summary>
    /// Participant e-mail of <paramref name="campaign"/>: <c>brandName</c> added to the fields (empty
    /// without brand), sender name <c>"{brand} via Viralt"</c> and reply-to = brand contact e-mail.
    /// </summary>
    private MailerInfo BuildParticipantMail(string templateId, Campaign campaign, string language, string toEmail,
        string toName, IDictionary<string, string> fields)
    {
        var brand = ResolveBrand(campaign);
        var brandName = brand?.Name?.Trim() ?? string.Empty;
        fields["brandName"] = brandName;

        var mail = BuildMail(templateId, language, toEmail, toName, new Dictionary<string, string>(fields),
            ShowViraltBadge(campaign));
        if (brandName.Length > 0)
        {
            // Address null: MailerSendAppService fills MailerSend__FromEmail (verified domain).
            mail.From = new MailerRecipientInfo { Email = null, Name = SafeName(string.Format(BRAND_SENDER_FORMAT, brandName), null) };
            if (!string.IsNullOrWhiteSpace(brand.ContactEmail))
                mail.ReplyTo = new MailerRecipientInfo { Email = brand.ContactEmail.Trim(), Name = SafeName(brandName, null) };
        }
        return mail;
    }

    /// <summary>
    /// Feature 017: participant e-mails carry the "Viralt" line only when the plan of the campaign owner has
    /// the badge. Without the plan service (tests) or the owner, the badge stays (free-plan default).
    /// </summary>
    private bool ShowViraltBadge(Campaign campaign) =>
        _planLimits == null || campaign == null || campaign.UserId <= 0 || _planLimits.HasViraltBadge(campaign.UserId);

    /// <summary>Brand of the campaign (loaded navigation or by id); null for legacy campaigns without brand.</summary>
    private Brand ResolveBrand(Campaign campaign)
    {
        if (campaign?.Brand != null)
            return campaign.Brand;
        return campaign?.BrandId is long brandId && _brandRepository != null ? _brandRepository.GetById(brandId) : null;
    }

    private static string OrganizerPlainText(string text) =>
        (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    /// <summary>Never interpreted as HTML (US6-2): encoded, then each line break becomes <c>&lt;br&gt;</c>.</summary>
    private static string OrganizerTextToHtml(string text) =>
        HtmlText.EncodeWithLineBreaks(OrganizerPlainText(text));

    /// <summary>MailerSend refuses "&lt;" and "&gt;" in the recipient name.</summary>
    private static string SafeName(string name, string email)
    {
        var clean = (name ?? string.Empty).Replace("<", string.Empty).Replace(">", string.Empty).Trim();
        return clean.Length == 0 ? email?.Trim() : clean;
    }

    private static string ParticipantLanguage(Client client, Campaign campaign) =>
        EmailLanguage.Resolve(client?.Language, campaign?.Language);

    private string AccountConfirmLink(string code) =>
        $"{BaseUrl()}{ACCOUNT_CONFIRM_PATH}?code={Uri.EscapeDataString(Required(code))}";

    private string ParticipantConfirmLink(Campaign campaign, string code) =>
        $"{BaseUrl()}/c/{Uri.EscapeDataString(campaign.Slug ?? string.Empty)}/confirm-email?code={Uri.EscapeDataString(Required(code))}";

    /// <summary>Public campaign page with the participant's public referral code (<c>?ref=</c>), never the secret token.</summary>
    private string CampaignLink(Campaign campaign, string referralToken)
    {
        var link = $"{BaseUrl()}/c/{Uri.EscapeDataString(campaign.Slug ?? string.Empty)}";
        return string.IsNullOrWhiteSpace(referralToken) ? link : $"{link}?ref={Uri.EscapeDataString(referralToken)}";
    }

    private string BaseUrl()
    {
        var baseUrl = (_frontendSetting.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl))
            throw new InvalidOperationException("Frontend__BaseUrl não configurado: não é possível montar os links dos e-mails.");
        return baseUrl;
    }

    private static string Required(string code)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("Código do link não informado.");
        return code;
    }

    /// <summary>"dd/MM/yyyy" (Brasília calendar) of a UTC instant.</summary>
    private static string FormatOrganizerDay(DateTime utc)
    {
        var timeZone = CampaignTimeZone.ResolveTimeZone(null);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), timeZone);
        return local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
    }

    /// <summary>"R$ 1.234,56".</summary>
    private static string FormatBrl(decimal amount) => "R$ " + amount.ToString("N2", BrlFormat);

    /// <summary>pt-BR number format without depending on the culture data of the host (containers).</summary>
    private static readonly NumberFormatInfo BrlFormat = new() { NumberDecimalSeparator = ",", NumberGroupSeparator = ".", NumberGroupSizes = new[] { 3 } };

    /// <summary>Neutral label of the payment method (pt).</summary>
    private static string PaymentMethodLabel(string method) => method switch
    {
        "pix" => "PIX",
        "boleto" => "boleto",
        "credit_card" => "cartão de crédito",
        _ => string.Empty
    };

    /// <summary>"dd/MM/yyyy HH:mm (horário de Brasília)" in the default campaign time zone.</summary>
    private static string FormatOrganizerDate(DateTime changedAtUtc)
    {
        var timeZone = CampaignTimeZone.ResolveTimeZone(null);
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(changedAtUtc, DateTimeKind.Utc), timeZone);
        return local.ToString("dd/MM/yyyy 'às' HH:mm", CultureInfo.InvariantCulture) + " (horário de Brasília)";
    }
}
