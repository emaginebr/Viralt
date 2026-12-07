using Viralt.Domain.Services;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Completion of an entry method by a participant (research R5–R7 of feature 008, R2/R6/R8–R10 of
/// feature 009). Applies every rule on the server and answers with a refusal code instead of throwing.
/// </summary>
public interface IEntryCompletionService
{
    /// <param name="token">Secret participant token (the public referral token is never accepted).</param>
    EntryCompletionResult Complete(string token, long entryId, string entryValue);

    /// <summary>
    /// Same as <see cref="Complete(string, long, string)"/> with the level 3 input:
    /// <c>consent</c> (newsletter) and <c>surveyAnswers</c> (survey).
    /// </summary>
    EntryCompletionResult CompleteWithInput(string token, long entryId, EntryCompletionInput input);

    /// <summary>
    /// Shared rules 1–7 (participant, entry of the same campaign, campaign open, confirmed e-mail when
    /// the campaign requires it (4b, feature 010), type enabled, mandatory first, unlock, once/daily
    /// with moderation). Used by <c>submit-entry</c> and <c>invite-friends</c>.
    /// </summary>
    EntryCompletionCheck CheckRules(string token, long entryId);

    /// <summary>
    /// Refer a friend (research R6): credits the points of the campaign's refer-a-friend entry to
    /// <paramref name="referrerClientId"/> for the referral <paramref name="referralId"/>, when the
    /// campaign is open, the entry is available to the referrer (mandatory first, unlock) and the
    /// referral limit was not reached. No retroactive credit. Returns the points credited (0 = none).
    /// </summary>
    int CreditReferral(long referrerClientId, long campaignId, long referralId);
}
