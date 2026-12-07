using Viralt.DTO.Email;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Invite friends by e-mail (entry 51, feature 010, research R9).</summary>
public interface IEmailInviteService
{
    public const int MAX_EMAILS_PER_REQUEST = 5;
    public const int MAX_INVITES_PER_PARTICIPANT = 20;

    /// <summary>
    /// <c>POST api/Public/invite-friends</c>: completion rules 1–7 (4b included) for the entry 51, then
    /// 1–5 e-mails (otherwise <see cref="Exceptions.DomainValidationException"/>, HTTP 400), each checked
    /// in the order of the contract. Every accepted e-mail stores the invite plus the points and sends
    /// <c>friend-invite</c>; a send failure undoes both (<c>SEND_FAILED</c>).
    /// </summary>
    Task<InviteFriendsResult> InviteAsync(InviteFriendsRequest request);

    /// <summary>Registration of <paramref name="email"/> in the campaign: marks its invite as registered, if any.</summary>
    void MarkRegistered(long campaignId, string email, long registeredClientId);
}
