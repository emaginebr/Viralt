namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>
/// E-mail templates of <c>backend/Viralt.Infra/EmailTemplates/{pt,en,es}/</c> (feature 010, research
/// R1/R2): <c>_layout.html/.txt</c> plus <c>{id}.html/.txt</c> per message, embedded in the assembly.
/// <list type="bullet">
/// <item><c>{{field}}</c>: HTML-encoded in the HTML, plain in the text and in the subject.</item>
/// <item><c>{{field|nl2br}}</c>: like <c>{{field}}</c>, with line breaks turned into <c>&lt;br&gt;</c> in the HTML.</item>
/// <item><c>{{{field}}}</c>: raw (only for HTML produced by the service itself, e.g. the layout content).</item>
/// <item><c>{{#field}}…{{/field}}</c>: shown only when the field is not empty; <c>{{^field}}…{{/field}}</c>: only when empty.</item>
/// <item><c>&lt;title&gt;</c>, <c>&lt;meta name="preheader"&gt;</c> and <c>&lt;meta name="reason"&gt;</c> of the
/// rendered <c>{id}.html</c> become the subject, preheader and reason (plain text) and leave the body.</item>
/// <item>Layout reserved fields (filled by the engine): <c>content</c>, <c>subject</c>, <c>preheader</c>,
/// <c>reason</c>, <c>siteUrl</c>. A block field that was not sent counts as empty.</item>
/// </list>
/// </summary>
public interface IEmailTemplateService
{
    /// <summary>
    /// Renders <paramref name="templateId"/> (one of <see cref="EmailTemplateIds"/>) in
    /// <paramref name="language"/> (falls back to <c>pt</c>). Every field used by the template must be
    /// a key of <paramref name="fields"/> (a null or empty value is allowed); otherwise
    /// <see cref="EmailTemplateException"/> is thrown, so <c>{{field}}</c> never reaches a recipient.
    /// </summary>
    RenderedEmail Render(string templateId, string language, IReadOnlyDictionary<string, string> fields);

    /// <summary>Languages available for <paramref name="templateId"/> (empty when unknown).</summary>
    IReadOnlyCollection<string> GetLanguages(string templateId);
}

/// <summary>Rendered e-mail: subject (plain text), HTML body (layout included) and text body.</summary>
public sealed class RenderedEmail
{
    public string Subject { get; init; }
    public string Html { get; init; }
    public string Text { get; init; }
}

/// <summary>Unknown template, malformed template or field missing in the data.</summary>
public class EmailTemplateException : Exception
{
    public EmailTemplateException(string message) : base(message) { }
}

/// <summary>Ids of the e-mail templates (data-model "Modelos de e-mail").</summary>
public static class EmailTemplateIds
{
    /// <summary>Organizer, pt: <c>name</c>, <c>confirmLink</c>.</summary>
    public const string ACCOUNT_WELCOME = "account-welcome";
    /// <summary>Organizer, pt: <c>name</c>, <c>confirmLink</c>.</summary>
    public const string ACCOUNT_CONFIRM_EMAIL = "account-confirm-email";
    /// <summary>Organizer, pt: <c>name</c>, <c>resetLink</c>.</summary>
    public const string PASSWORD_RESET = "password-reset";
    /// <summary>Organizer, pt: <c>name</c>, <c>changedAt</c>, <c>forgotLink</c>.</summary>
    public const string PASSWORD_CHANGED = "password-changed";
    /// <summary>Participant, pt/en/es: <c>name</c>, <c>campaignTitle</c>, <c>confirmLink</c>, optional <c>brandName</c> (feature 014).</summary>
    public const string PARTICIPANT_CONFIRM_EMAIL = "participant-confirm-email";
    /// <summary>Participant, pt/en/es: <c>name</c>, <c>campaignTitle</c>, <c>subject</c>, <c>body</c> (escaped HTML), <c>bodyText</c>, <c>referralLink</c>, optional <c>confirmLink</c> and <c>brandName</c>.</summary>
    public const string PARTICIPANT_WELCOME = "participant-welcome";
    /// <summary>Invited friend, pt/en/es: <c>inviterName</c>, <c>campaignTitle</c>, <c>campaignLink</c>, optional <c>brandName</c>.</summary>
    public const string FRIEND_INVITE = "friend-invite";
    /// <summary>Winner, pt/en/es: <c>name</c>, <c>campaignTitle</c>, <c>prizeTitle</c>, optional <c>brandName</c>.</summary>
    public const string WINNER_NOTIFICATION = "winner-notification";
    /// <summary>
    /// Organizer, pt/en/es (sent in pt, like every organizer e-mail; feature 013): <c>name</c>,
    /// <c>tokenName</c>, <c>tokenPrefix</c>, <c>expiresAt</c>, <c>days</c>, <c>manageUrl</c>.
    /// </summary>
    public const string ACCESS_TOKEN_EXPIRING = "access-token-expiring";
    /// <summary>Invited person, pt (feature 016): <c>ownerName</c>, <c>inviteLink</c>, <c>expiresAt</c>.</summary>
    public const string TEAM_INVITE = "team-invite";
    /// <summary>
    /// Organizer, pt (feature 017): <c>name</c>, <c>planName</c>, <c>amount</c>, <c>paymentMethod</c>,
    /// <c>paidAt</c>, <c>renewsAt</c> (optional), <c>planUrl</c>.
    /// </summary>
    public const string PAYMENT_CONFIRMED = "payment-confirmed";
    /// <summary>
    /// Organizer, pt (feature 017, PIX/boleto renewal): <c>name</c>, <c>planName</c>, <c>amount</c>,
    /// <c>paymentMethod</c>, <c>dueDate</c> (optional), <c>payUrl</c> (plan page of the Viralt).
    /// </summary>
    public const string PAYMENT_PENDING = "payment-pending";
    /// <summary>
    /// Organizer, pt (feature 017): <c>name</c>, <c>planName</c>, <c>amount</c>, <c>graceUntil</c>
    /// (optional), <c>reminder</c> (block: second notice), <c>payUrl</c>.
    /// </summary>
    public const string PAYMENT_OVERDUE = "payment-overdue";
    /// <summary>Organizer, pt (feature 017): <c>name</c>, <c>previousPlanName</c>, <c>planUrl</c>.</summary>
    public const string PLAN_DOWNGRADED = "plan-downgraded";
    /// <summary>Organizer, pt (feature 017): <c>name</c>, <c>planName</c>, <c>endsAt</c> (optional), <c>planUrl</c>.</summary>
    public const string SUBSCRIPTION_CANCELED = "subscription-canceled";

    public static readonly IReadOnlyList<string> ALL = new[]
    {
        ACCOUNT_WELCOME, ACCOUNT_CONFIRM_EMAIL, PASSWORD_RESET, PASSWORD_CHANGED,
        PARTICIPANT_CONFIRM_EMAIL, PARTICIPANT_WELCOME, FRIEND_INVITE, WINNER_NOTIFICATION,
        ACCESS_TOKEN_EXPIRING, TEAM_INVITE,
        PAYMENT_CONFIRMED, PAYMENT_PENDING, PAYMENT_OVERDUE, PLAN_DOWNGRADED, SUBSCRIPTION_CANCELED
    };
}
