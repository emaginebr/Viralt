using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Completion of an entry method by a participant (research R5–R7). Applies every rule on the
/// server and answers with a refusal code instead of throwing.
/// </summary>
public interface IEntryCompletionService
{
    /// <param name="token">Secret participant token (the public referral token is never accepted).</param>
    EntryCompletionResult Complete(string token, long entryId, string entryValue);
}
