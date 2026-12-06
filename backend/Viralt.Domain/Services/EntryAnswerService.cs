using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Answers stored in <c>client_entries.entry_value</c> for the bonus question (7), secret code (8)
/// and crypto wallet (22), scoped to the campaigns of the organizer (research R7).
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
                        && !string.IsNullOrEmpty(c.EntryValue))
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
        Value = model.EntryValue,
        CompletedAt = model.CompletedAt
    };
}
