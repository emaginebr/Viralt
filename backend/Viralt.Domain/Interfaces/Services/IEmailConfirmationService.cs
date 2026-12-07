using Viralt.Domain.Models;
using Viralt.DTO.Email;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// E-mail confirmation of organizers and participants (feature 010, research R5, R7, R8, R11).
/// The link carries a random code (32 bytes, Base64Url); only its SHA-256 is stored; 24 h; single
/// use; a new request invalidates the previous active tokens of the same owner.
/// </summary>
public interface IEmailConfirmationService
{
    /// <summary>Creates the token of <paramref name="ownerId"/> (user or client) for <paramref name="email"/> and returns the code of the link.</summary>
    Task<string> CreateTokenAsync(EmailConfirmationPurpose purpose, long ownerId, string email);

    /// <summary>
    /// Looks up the code: unknown/tampered (or of another purpose) → <see cref="EmailConfirmationStatus.Invalid"/>;
    /// used or replaced → <see cref="EmailConfirmationStatus.Used"/>; older than 24 h →
    /// <see cref="EmailConfirmationStatus.Expired"/>; otherwise marks it used and returns
    /// <see cref="EmailConfirmationStatus.Valid"/>. The token is returned whenever it exists.
    /// </summary>
    Task<EmailConfirmationLookup> ConsumeAsync(EmailConfirmationPurpose purpose, string code);

    /// <summary>
    /// <c>POST api/Public/send-confirmation</c>: participant of the secret <paramref name="token"/>
    /// (<c>client_not_found</c>), with e-mail (<c>EMAIL_REQUIRED</c>), not confirmed yet
    /// (<c>EMAIL_ALREADY_CONFIRMED</c>), 1 per minute (<c>CONFIRMATION_RATE_LIMITED</c>).
    /// </summary>
    Task<EmailSendResult> SendParticipantConfirmationAsync(string token);

    /// <summary>
    /// <c>POST api/Public/confirm-email</c>: confirms the participant's e-mail for the whole campaign,
    /// credits the confirm-e-mail entry (50) through the completion rules and, when the campaign
    /// requires verification, the pending referral of whoever referred this participant.
    /// </summary>
    Task<ConfirmEmailResult> ConfirmParticipantEmailAsync(string code);

    /// <summary>
    /// After a participant registers (research R11): <c>participant-welcome</c> when the welcome e-mail
    /// is on (with the confirmation block when the campaign requires verification), else
    /// <c>participant-confirm-email</c> when it requires verification. Never throws.
    /// </summary>
    Task SendParticipantRegistrationEmailsAsync(long clientId);
}

public enum EmailConfirmationStatus
{
    Valid,
    Invalid,
    Expired,
    Used
}

/// <summary>Outcome of <see cref="IEmailConfirmationService.ConsumeAsync"/>.</summary>
public sealed class EmailConfirmationLookup
{
    public EmailConfirmationStatus Status { get; init; }
    /// <summary>Null only when <see cref="Status"/> is <see cref="EmailConfirmationStatus.Invalid"/> because the code is unknown.</summary>
    public EmailConfirmationToken Token { get; init; }
}
