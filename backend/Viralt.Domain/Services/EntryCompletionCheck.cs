using Viralt.Domain.Models;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Services;

/// <summary>
/// Outcome of the shared completion rules (participant → entry → campaign open → type enabled →
/// mandatory first → unlock → once/daily with moderation, research R2). Either
/// <see cref="Refusal"/> is set, or the loaded participant, entry and campaign are.
/// Reused by <c>complete-entry</c> and <c>submit-entry</c>.
/// </summary>
public sealed class EntryCompletionCheck
{
    public EntryCompletionResult Refusal { get; private init; }
    public Client Client { get; private init; }
    public CampaignEntry Entry { get; private init; }
    public Campaign Campaign { get; private init; }
    /// <summary>UTC wall clock of the evaluation.</summary>
    public DateTime Now { get; private init; }

    public bool Passed => Refusal == null;

    public static EntryCompletionCheck Refused(EntryCompletionResult refusal) => new() { Refusal = refusal };

    public static EntryCompletionCheck Accepted(Client client, CampaignEntry entry, Campaign campaign, DateTime now) => new()
    {
        Client = client,
        Entry = entry,
        Campaign = campaign,
        Now = now
    };
}
