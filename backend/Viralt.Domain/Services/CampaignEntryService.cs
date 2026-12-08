using FluentValidation;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignEntryService : ICampaignEntryService
{
    public const string ENTRY_NOT_FOUND = "Ação não encontrada";
    public const string INVALID_ENTRY = "Método de pontuar inválido";
    /// <summary>Only one refer-a-friend entry per campaign (<see cref="EntryCompletionCodes.DUPLICATE_REFERRAL_ENTRY"/>).</summary>
    public const string DUPLICATE_REFERRAL_ENTRY = "entryType: a campanha já tem uma tarefa de indicação";
    /// <summary>Only one confirm-e-mail entry per campaign (feature 010).</summary>
    public const string DUPLICATE_CONFIRM_EMAIL_ENTRY = "entryType: a campanha já tem uma tarefa de confirmação de e-mail";
    /// <summary>Only one invite-by-e-mail entry per campaign (<see cref="EntryCompletionCodes.DUPLICATE_INVITE_ENTRY"/>).</summary>
    public const string DUPLICATE_INVITE_ENTRY = "entryType: a campanha já tem uma tarefa de convite por e-mail";

    private readonly ICampaignEntryRepository<CampaignEntry> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IValidator<CampaignEntryDefinitionInfo> _validator;

    public CampaignEntryService(
        ICampaignEntryRepository<CampaignEntry> repository,
        ICampaignRepository<Campaign> campaignRepository,
        IValidator<CampaignEntryDefinitionInfo> validator)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
        _validator = validator;
    }

    public CampaignEntryDefinitionInfo Insert(CampaignEntryDefinitionInfo dto, long userId)
    {
        // Ownership first: a foreign campaign answers 404 before any validation detail leaks.
        var campaign = _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        // A new entry has no id yet (also keeps the single refer-a-friend check honest).
        dto.EntryId = 0;
        Validate(dto, campaign);

        var model = WithDefaultIcon(MapToModel(dto));
        model.EntryId = 0;
        return MapToDto(_repository.Insert(model));
    }

    public CampaignEntryDefinitionInfo Update(CampaignEntryDefinitionInfo dto, long userId)
    {
        GetOwnedEntry(dto.EntryId, userId);
        // The target campaign must be owned as well (an entry cannot be moved to another organizer).
        var campaign = _campaignRepository.GetOwnedCampaign(dto.CampaignId, userId);
        Validate(dto, campaign);
        return MapToDto(_repository.Update(WithDefaultIcon(MapToModel(dto))));
    }

    private static CampaignEntry WithDefaultIcon(CampaignEntry model)
    {
        if (string.IsNullOrWhiteSpace(model.Icon) && model.EntryType == (int)EntryActionType.VisitPage)
            model.Icon = EntryActionTypes.VISIT_PAGE_ICON;
        return model;
    }

    /// <summary>
    /// Trims the free-text fields, clears the level 3 fields that do not apply to the type, and
    /// applies <see cref="CampaignEntryValidator"/> plus the rules that need the campaign
    /// (AddToCalendar end, single refer-a-friend entry). HTTP 400 on failure. <c>entryValue</c> is
    /// not trimmed: a secret code with surrounding spaces is refused by the validator.
    /// </summary>
    private void Validate(CampaignEntryDefinitionInfo dto, Campaign campaign)
    {
        dto.Title = dto.Title?.Trim();
        dto.TargetUrl = NullIfBlank(dto.TargetUrl);
        dto.EntryLabel = NullIfBlank(dto.EntryLabel);
        dto.Instructions = NullIfBlank(dto.Instructions);
        NormalizeLevel3Fields(dto);
        NormalizeInstagramFields(dto);

        var errors = _validator.Validate(dto).Errors.Select(e => e.ErrorMessage).ToList();
        if (!CampaignEntryValidator.HasCalendarEnd(dto.EntryType, dto.EventEndAt, campaign?.EndTime))
            errors.Add(CampaignEntryValidator.EVENT_END_REQUIRED);
        if (HasOtherEntryOfType(dto, EntryActionType.ReferAFriend))
            errors.Add(DUPLICATE_REFERRAL_ENTRY);
        if (HasOtherEntryOfType(dto, EntryActionType.ConfirmEmail))
            errors.Add(DUPLICATE_CONFIRM_EMAIL_ENTRY);
        if (HasOtherEntryOfType(dto, EntryActionType.EmailInvite))
            errors.Add(DUPLICATE_INVITE_ENTRY);

        if (errors.Count > 0)
            throw new DomainValidationException(INVALID_ENTRY, errors.Distinct());
    }

    /// <summary>
    /// Level 3 fields (feature 009): kept only for their own type; <c>minPreviousCampaigns</c>
    /// defaults to 1; survey texts and ids are trimmed.
    /// </summary>
    private static void NormalizeLevel3Fields(CampaignEntryDefinitionInfo dto)
    {
        // referralLimit: referrals that score (3) or invites that score (51, feature 010).
        if (dto.EntryType != (int)EntryActionType.ReferAFriend && dto.EntryType != (int)EntryActionType.EmailInvite)
            dto.ReferralLimit = null;

        if (dto.EntryType == (int)EntryActionType.LoyaltyBonus)
            dto.MinPreviousCampaigns ??= 1;
        else
            dto.MinPreviousCampaigns = null;

        if (dto.EntryType != (int)EntryActionType.Survey)
        {
            dto.Survey = null;
            return;
        }

        foreach (var question in dto.Survey?.Questions ?? Enumerable.Empty<EntrySurveyQuestionInfo>())
        {
            if (question == null) continue;
            question.Id = question.Id?.Trim();
            question.Text = question.Text?.Trim();
            question.Kind = question.Kind?.Trim().ToLowerInvariant();
            question.Options ??= new List<EntrySurveyOptionInfo>();
            foreach (var option in question.Options.Where(o => o != null))
            {
                option.Id = option.Id?.Trim();
                option.Text = option.Text?.Trim();
            }
        }
    }

    /// <summary>
    /// Instagram actions (feature 011, research R3/R4): <c>targetUrl</c> stored in a single form
    /// (profile <c>https://www.instagram.com/{usuario}/</c> for 2/52/57, post or reel
    /// <c>https://www.instagram.com/p/{id}/</c> for 53–56), hashtags of 57 with single spaces,
    /// <c>minMentions</c> kept only for tag friends (55) and <c>requireVerification</c> always false
    /// (every Instagram action is honor system, completed through <c>complete-entry</c>). Invalid
    /// values are left as sent so that <see cref="CampaignEntryValidator"/> refuses them with the
    /// field message.
    /// </summary>
    private static void NormalizeInstagramFields(CampaignEntryDefinitionInfo dto)
    {
        if (dto.EntryType != (int)EntryActionType.InstagramTagFriends)
            dto.MinMentions = null;

        if (!EntryActionTypes.IsInstagram(dto.EntryType))
            return;

        dto.RequireVerification = false;

        var isProfileTarget = EntryActionTypes.IsInstagramProfile(dto.EntryType)
                              || dto.EntryType == (int)EntryActionType.InstagramPublishPost;
        if (isProfileTarget && InstagramUrl.TryNormalizeProfile(dto.TargetUrl, out var profileUrl))
            dto.TargetUrl = profileUrl;
        else if (EntryActionTypes.IsInstagramPost(dto.EntryType) && InstagramUrl.TryNormalizePost(dto.TargetUrl, out var postUrl))
            dto.TargetUrl = postUrl;

        if (dto.EntryType == (int)EntryActionType.InstagramPublishPost)
            dto.EntryLabel = InstagramUrl.NormalizeHashtags(dto.EntryLabel);
    }

    /// <summary>
    /// True when <paramref name="dto"/> is of <paramref name="type"/> and the campaign already has
    /// another entry of it (refer a friend, confirm e-mail and invite by e-mail: one per campaign).
    /// </summary>
    private bool HasOtherEntryOfType(CampaignEntryDefinitionInfo dto, EntryActionType type) =>
        dto.EntryType == (int)type
        && (_repository.ListEntries(dto.CampaignId) ?? Enumerable.Empty<CampaignEntry>())
            .Any(e => e.EntryType == (int)type && e.EntryId != dto.EntryId);

    private static string NullIfBlank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    /// <summary>
    /// Entry definitions of an owned campaign, ordered by <c>sortOrder</c>, with the private
    /// <c>entryValue</c> (secret code) that the builder needs to edit and that GraphQL never exposes.
    /// </summary>
    public List<CampaignEntryDefinitionInfo> ListByCampaign(long campaignId, long userId)
    {
        _campaignRepository.GetOwnedCampaign(campaignId, userId);

        // Feature 011 (research R9): approved / pending / rejected per entry, one grouped query.
        var counts = _repository.CountCompletionsByStatus(campaignId)
                     ?? Array.Empty<(long EntryId, int Status, int Count)>();
        var stats = counts
            .GroupBy(c => c.EntryId)
            .ToDictionary(g => g.Key, g => new EntryStatsInfo
            {
                Approved = g.Where(c => c.Status == ClientEntryStatus.APPROVED).Sum(c => c.Count),
                Pending = g.Where(c => c.Status == ClientEntryStatus.PENDING).Sum(c => c.Count),
                Rejected = g.Where(c => c.Status == ClientEntryStatus.REJECTED).Sum(c => c.Count)
            });

        return _repository.ListEntries(campaignId)
            .OrderBy(e => e.SortOrder)
            .ThenBy(e => e.EntryId)
            .Select(e =>
            {
                var dto = MapToDto(e);
                dto.Stats = stats.TryGetValue(e.EntryId, out var entryStats) ? entryStats : new EntryStatsInfo();
                return dto;
            })
            .ToList();
    }

    public void Reorder(IEnumerable<CampaignEntryReorderInfo> items, long userId)
    {
        // Check every item before changing anything: one foreign entry aborts the whole request.
        var pending = (items ?? Enumerable.Empty<CampaignEntryReorderInfo>())
            .Select(item => (Entry: GetOwnedEntry(item.EntryId, userId), item.SortOrder))
            .ToList();

        foreach (var (entry, sortOrder) in pending)
        {
            entry.SortOrder = sortOrder;
            _repository.Update(entry);
        }
    }

    public void Delete(long entryId, long userId)
    {
        GetOwnedEntry(entryId, userId);
        _repository.Delete(entryId);
    }

    private CampaignEntry GetOwnedEntry(long entryId, long userId)
    {
        var entry = _repository.GetById(entryId);
        if (entry == null || !_campaignRepository.IsOwnedBy(entry.CampaignId, userId))
            throw new NotFoundException(ENTRY_NOT_FOUND);
        return entry;
    }

    private static CampaignEntryDefinitionInfo MapToDto(CampaignEntry model)
    {
        if (model == null) return null;
        return new CampaignEntryDefinitionInfo
        {
            EntryId = model.EntryId,
            CampaignId = model.CampaignId,
            EntryType = model.EntryType,
            Title = model.Title,
            Entries = model.Entries,
            Daily = model.Daily,
            Mandatory = model.Mandatory,
            UnlockAfterPoints = model.UnlockAfterPoints,
            EntryLabel = model.EntryLabel,
            EntryValue = model.EntryValue,
            SortOrder = model.SortOrder,
            Icon = model.Icon,
            Instructions = model.Instructions,
            RequireVerification = model.RequireVerification,
            TargetUrl = model.TargetUrl,
            ExternalProvider = model.ExternalProvider,
            ExternalEntryId = model.ExternalEntryId,
            EventStartAt = model.EventStartAt,
            EventEndAt = model.EventEndAt,
            ReferralLimit = model.ReferralLimit,
            MinPreviousCampaigns = model.MinPreviousCampaigns,
            Survey = EntryJson.ParseSurvey(model.SurveyData),
            MinMentions = model.MinMentions
        };
    }

    private static CampaignEntry MapToModel(CampaignEntryDefinitionInfo dto) => new()
    {
        EntryId = dto.EntryId,
        CampaignId = dto.CampaignId,
        EntryType = dto.EntryType,
        Title = dto.Title,
        Entries = dto.Entries,
        Daily = dto.Daily,
        Mandatory = dto.Mandatory,
        UnlockAfterPoints = dto.UnlockAfterPoints,
        EntryLabel = dto.EntryLabel,
        EntryValue = dto.EntryValue,
        SortOrder = dto.SortOrder,
        Icon = dto.Icon,
        Instructions = dto.Instructions,
        RequireVerification = dto.RequireVerification,
        TargetUrl = dto.TargetUrl,
        ExternalProvider = dto.ExternalProvider,
        ExternalEntryId = dto.ExternalEntryId,
        EventStartAt = dto.EventStartAt.HasValue ? DbClock.ToDb(dto.EventStartAt.Value) : null,
        EventEndAt = dto.EventEndAt.HasValue ? DbClock.ToDb(dto.EventEndAt.Value) : null,
        ReferralLimit = dto.ReferralLimit,
        MinPreviousCampaigns = dto.MinPreviousCampaigns,
        SurveyData = EntryJson.SerializeSurvey(dto.Survey),
        MinMentions = dto.MinMentions
    };
}
