using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Participants' answers to the answer-type entries (feature 008, US3), for the campaign owner.</summary>
public interface IEntryAnswerService
{
    /// <summary>
    /// Answers of the campaign's participants to the entries of <see cref="EntryActionTypes.AnswerTypes"/>
    /// (only completions with a value), ordered by participant and completion date. Null when the
    /// campaign does not exist or belongs to another organizer (the caller answers 404).
    /// </summary>
    Task<List<EntryAnswerInfo>> GetAnswersAsync(long campaignId, long userId);
}
