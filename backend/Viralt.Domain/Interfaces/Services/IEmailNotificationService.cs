using Viralt.Domain.Models;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// One method per transactional e-mail (feature 010, research R3). Builds the fields and the links
/// (from <c>Frontend__BaseUrl</c>), renders the template (<c>IEmailTemplateService</c>) and sends it
/// (<c>IMailerSendAppService</c>). No e-mail text lives in the business services.
/// <para>
/// The <c>Send…</c> methods that return <see cref="bool"/> never throw: a failure (missing
/// configuration, template, provider) is logged with the template id and the recipient id only
/// (never the link, the code, the token nor the body) and returns false, so the main action goes on.
/// </para>
/// </summary>
public interface IEmailNotificationService
{
    /// <summary><c>account-welcome</c>: new organizer account, with the confirmation link.</summary>
    Task<bool> SendAccountWelcomeAsync(User user, string confirmationCode);

    /// <summary><c>account-confirm-email</c>: resend, or e-mail changed in the profile.</summary>
    Task<bool> SendAccountConfirmationAsync(User user, string confirmationCode);

    /// <summary><c>password-reset</c>: link valid for 1 hour, single use.</summary>
    Task<bool> SendPasswordResetAsync(User user, string resetToken);

    /// <summary><c>password-changed</c>: security notice, without any direct access link.</summary>
    Task<bool> SendPasswordChangedAsync(User user, DateTime changedAtUtc);

    /// <summary><c>participant-confirm-email</c>: link valid for 24 hours, single use.</summary>
    Task<bool> SendParticipantConfirmationAsync(Client client, Campaign campaign, string confirmationCode);

    /// <summary>
    /// <c>participant-welcome</c>: subject and text of the organizer (plain text), referral link and,
    /// when <paramref name="confirmationCode"/> is given, the confirmation block (one e-mail only).
    /// </summary>
    Task<bool> SendParticipantWelcomeAsync(Client client, Campaign campaign, string confirmationCode);

    /// <summary><c>friend-invite</c>: invite to <paramref name="friendEmail"/> with the inviter's referral link.</summary>
    Task<bool> SendFriendInviteAsync(Client inviter, Campaign campaign, string friendEmail);

    /// <summary>
    /// <c>winner-notification</c>. Unlike the others, a failure propagates (the winner is only marked
    /// as notified after the provider accepted the e-mail); it is also logged without the body.
    /// </summary>
    Task SendWinnerNotificationAsync(Client client, Campaign campaign, Prize prize);

    /// <summary>
    /// <c>access-token-expiring</c> (feature 013): a personal access token expires in
    /// <paramref name="days"/> days. Link only to the token page; never the token value.
    /// </summary>
    Task<bool> SendAccessTokenExpiringAsync(User user, PersonalAccessToken token, int days);

    /// <summary>
    /// <c>team-invite</c> (feature 016): invite of <paramref name="owner"/> to the address of the e-mail
    /// <paramref name="invite"/>, with the link <c>{Frontend:BaseUrl}/invite/{token}</c>. Logged by the
    /// invite id only (never the address, the link nor the token).
    /// </summary>
    Task<bool> SendTeamInviteAsync(User owner, TeamInvite invite, string token);

    /// <summary>
    /// <c>payment-confirmed</c> (feature 017): a payment of <paramref name="order"/> was confirmed and the
    /// plan <paramref name="planName"/> is valid until <paramref name="planRenewsAt"/>. Link to the plan page.
    /// The payment provider never appears; logged by user id only.
    /// </summary>
    Task<bool> SendPaymentConfirmedAsync(User user, Order order, string planName, DateTime? planRenewsAt);

    /// <summary>
    /// <c>payment-pending</c> (feature 017): a PIX/boleto renewal charge was generated; the link opens the
    /// plan page of the Viralt (QR Code and digitable line there), never a page of the provider.
    /// </summary>
    Task<bool> SendPaymentPendingAsync(User user, Order order, string planName);

    /// <summary>
    /// <c>payment-overdue</c> (feature 017): the renewal of <paramref name="planName"/> is overdue; the plan
    /// stays until <paramref name="graceUntil"/>. <paramref name="reminder"/> = second notice.
    /// </summary>
    Task<bool> SendPaymentOverdueAsync(User user, string planName, decimal amount, DateTime? graceUntil, bool reminder);

    /// <summary><c>plan-downgraded</c> (feature 017): the account went back to the free plan (end of the paid coverage).</summary>
    Task<bool> SendPlanDowngradedAsync(User user, string previousPlanName);

    /// <summary><c>subscription-canceled</c> (feature 017): the subscription was canceled; the plan stays until <paramref name="endsAt"/>.</summary>
    Task<bool> SendSubscriptionCanceledAsync(User user, string planName, DateTime? endsAt);
}
