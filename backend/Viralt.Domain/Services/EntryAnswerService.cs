using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Access;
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
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public EntryAnswerService(
        ICampaignRepository<Campaign> campaignRepository,
        IClientEntryRepository<ClientEntry> clientEntryRepository,
        IAccessService access = null)
    {
        _campaignRepository = campaignRepository;
        _clientEntryRepository = clientEntryRepository;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public async Task<List<EntryAnswerInfo>> GetAnswersAsync(long campaignId, long userId)
    {
        // A missing campaign and a campaign without access look the same (404); answers are personal
        // data (feature 016): a team reader gets 403 ACCESS_WRITE_REQUIRED.
        var role = _access.GetCampaignRole(_campaignRepository.GetById(campaignId), userId);
        if (role == BrandRole.None)
            return null;
        _access.Require(role, AccessLevel.PersonalData, null);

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
