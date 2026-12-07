using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Answers stored in <c>client_entries.entry_value</c> for the bonus question (7), secret code (8)
/// and crypto wallet (22) (feature 008, research R7), plus the survey snapshots stored in
/// <c>client_entries.answer_data</c> (46, feature 009, research R8), scoped to the campaigns of the
/// organizer.
/// </summary>
public class EntryAnswerService : IEntryAnswerService
{
    private static readonly IReadOnlyCollection<int> ANSWER_TYPES =
        EntryActionTypes.AnswerTypes.Select(t => (int)t).ToList();

    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IClientEntryRepository<ClientEntry> _clientEntryRepository;

    public EntryAnswerService(
        ICampaignRepository<Campaign> campaignRepository,
        IClientEntryRepository<ClientEntry> clientEntryRepository)
    {
        _campaignRepository = campaignRepository;
        _clientEntryRepository = clientEntryRepository;
    }

    public async Task<List<EntryAnswerInfo>> GetAnswersAsync(long campaignId, long userId)
    {
        // A missing campaign and a campaign of another organizer look the same (404).
        if (!_campaignRepository.IsOwnedBy(campaignId, userId))
            return null;

        var completions = await _clientEntryRepository.ListAnswersByCampaignAsync(campaignId, ANSWER_TYPES);
        return completions
            // Defensive: the repository already filters; keeps the contract if a fake returns more.
            .Where(c => c.Entry != null
                        && c.Entry.CampaignId == campaignId
                        && EntryActionTypes.IsAnswer(c.Entry.EntryType)
                        && (!string.IsNullOrEmpty(c.EntryValue) || !string.IsNullOrEmpty(c.AnswerData)))
            .OrderBy(c => c.ClientId)
            .ThenBy(c => c.CompletedAt)
            .Select(MapToDto)
            .ToList();
    }

    private static EntryAnswerInfo MapToDto(ClientEntry model) => new()
    {
        ClientId = model.ClientId,
        EntryId = model.Entry.EntryId,
        EntryType = model.Entry.EntryType,
        EntryTitle = model.Entry.Title,
        Value = model.Entry.EntryType == (int)EntryActionType.Survey ? null : model.EntryValue,
        Answers = model.Entry.EntryType == (int)EntryActionType.Survey
            ? EntryJson.ParseAnswers(model.AnswerData) ?? new List<EntrySurveyAnswerSnapshot>()
            : null,
        CompletedAt = model.CompletedAt
    };
}
