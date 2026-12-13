using FluentValidation;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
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

    // Feature 014 (research R3): brand profile × content link.
    public const string MSG_BRAND_PROFILE_MISSING = "A marca da campanha não tem perfil de {0}. Cadastre o perfil na marca para usar esta tarefa.";
    public const string MSG_BRAND_WEBSITE_MISSING = "A marca da campanha não tem site cadastrado. Cadastre o site na marca para usar esta tarefa.";
    public const string MSG_URL_NOT_FROM_BRAND = "O link precisa ser do site ou de um perfil/link cadastrado na marca da campanha.";
    public const string URL_NOT_FROM_BRAND_ERROR = "targetUrl: o link não pertence à marca da campanha";

    private readonly ICampaignEntryRepository<CampaignEntry> _repository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly IValidator<CampaignEntryDefinitionInfo> _validator;
    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly IAccessService _access;
    private readonly IPlanLimitService _planLimits;

    /// <param name="brandRepository">
    /// Brand of the campaign (feature 014). Without it (or for a legacy campaign without brand) the
    /// entries keep the rules of before the brands: own <c>targetUrl</c>, no brand checks.
    /// </param>
    /// <param name="planLimits">Feature 017: entry types allowed by the plan of the campaign owner.</param>
    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public CampaignEntryService(
        ICampaignEntryRepository<CampaignEntry> repository,
        ICampaignRepository<Campaign> campaignRepository,
        IValidator<CampaignEntryDefinitionInfo> validator,
        IPlanLimitService planLimits,
        IBrandRepository<Brand> brandRepository = null,
        IAccessService access = null)
    {
        _repository = repository;
        _campaignRepository = campaignRepository;
        _validator = validator;
        _planLimits = planLimits ?? throw new ArgumentNullException(nameof(planLimits));
        _brandRepository = brandRepository;
        _access = access ?? AccessService.OwnerOnly(campaignRepository, brandRepository);
    }

    /// <summary>400 <c>BRAND_PROFILE_MISSING</c> naming the network (or the website, VisitPage) the brand lacks.</summary>
    public static BrandProfileMissingException ProfileMissing(int entryType)
    {
        var network = BrandNetworks.NetworkForEntryType(entryType);
        var message = network.HasValue
            ? string.Format(MSG_BRAND_PROFILE_MISSING, BrandNetworks.NameOf((int)network.Value))
            : MSG_BRAND_WEBSITE_MISSING;
        return new BrandProfileMissingException(message, network.HasValue ? (int)network.Value : null);
    }

    /// <summary>400 <c>URL_NOT_FROM_BRAND</c>: content link outside the brand website, profiles and extra links.</summary>
    public static DomainValidationException UrlNotFromBrand() =>
        new(MSG_URL_NOT_FROM_BRAND, new[] { URL_NOT_FROM_BRAND_ERROR }, BrandCodes.URL_NOT_FROM_BRAND);

    public CampaignEntryDefinitionInfo Insert(CampaignEntryDefinitionInfo dto, long userId)
    {
        // Access first: a campaign without access answers 404 (reader: 403) before any validation detail leaks.
        var campaign = _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        // A new entry has no id yet (also keeps the single refer-a-friend check honest).
        dto.EntryId = 0;
        // Feature 017: the plan of the campaign owner (campaigns.user_id) must accept the type
        // (free plan: no Instagram action above "visit profile") → 403 PLAN_LIMIT_REACHED (limit: social).
        _planLimits.EnsureEntryTypeAllowed(campaign.UserId, dto.EntryType);
        var brand = LoadBrand(campaign);
        Validate(dto, campaign, brand);

        var model = WithDefaultIcon(MapToModel(dto));
        model.EntryId = 0;
        return MapToDto(_repository.Insert(model), brand);
    }

    public CampaignEntryDefinitionInfo Update(CampaignEntryDefinitionInfo dto, long userId)
    {
        var existing = GetOwnedEntry(dto.EntryId, userId);
        // The target campaign must be writable as well (an entry cannot be moved to another organizer).
        var campaign = _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        // Feature 017 (research R4): an existing task keeps working after a downgrade and can still be edited
        // with its type; only changing it TO a type the plan blocks is refused.
        if (existing.EntryType != dto.EntryType)
            _planLimits.EnsureEntryTypeAllowed(campaign.UserId, dto.EntryType);
        var brand = LoadBrand(campaign);
        Validate(dto, campaign, brand);
        return MapToDto(_repository.Update(WithDefaultIcon(MapToModel(dto))), brand);
    }

    private Brand LoadBrand(Campaign campaign) =>
        campaign?.BrandId is long brandId && _brandRepository != null ? _brandRepository.GetById(brandId) : null;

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
    private void Validate(CampaignEntryDefinitionInfo dto, Campaign campaign, Brand brand)
    {
        dto.Title = dto.Title?.Trim();
        dto.TargetUrl = NullIfBlank(dto.TargetUrl);
        dto.EntryLabel = NullIfBlank(dto.EntryLabel);
        dto.Instructions = NullIfBlank(dto.Instructions);
        NormalizeLevel3Fields(dto);
        NormalizeBrandProfile(dto, campaign);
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

        EnsureBelongsToBrand(dto, campaign, brand);
    }

    /// <summary>
    /// Feature 014 (research R3): in a campaign with a brand, Instagram follow / visit profile (2, 52)
    /// always use the brand profile; <c>useBrandProfile</c> is kept only for the types that can use it
    /// (<see cref="BrandUrlRules.CanUseBrandProfile"/>) and then the own <c>targetUrl</c> is dropped
    /// (resolved on read). Legacy campaigns without brand keep the previous rules.
    /// </summary>
    private static void NormalizeBrandProfile(CampaignEntryDefinitionInfo dto, Campaign campaign)
    {
        if (campaign?.BrandId == null)
        {
            dto.UseBrandProfile = false;
            return;
        }

        if (BrandNetworks.ProfileOnlyTypes.Contains((EntryActionType)dto.EntryType))
            dto.UseBrandProfile = true;
        else if (!BrandUrlRules.CanUseBrandProfile(dto.EntryType))
            dto.UseBrandProfile = false;

        if (dto.UseBrandProfile)
            dto.TargetUrl = null;
    }

    /// <summary>
    /// Brand checks after the field validation (FR-014/FR-015): a brand profile in use must exist
    /// (400 <c>BRAND_PROFILE_MISSING</c>); an own link (any type that takes one) must belong to the
    /// brand (400 <c>URL_NOT_FROM_BRAND</c>). Skipped for legacy campaigns without brand.
    /// </summary>
    private static void EnsureBelongsToBrand(CampaignEntryDefinitionInfo dto, Campaign campaign, Brand brand)
    {
        if (campaign?.BrandId == null)
            return;

        if (dto.UseBrandProfile)
        {
            if (BrandUrlRules.ResolveProfileUrl(dto.EntryType, brand) == null)
                throw ProfileMissing(dto.EntryType);
            return;
        }

        if (!string.IsNullOrWhiteSpace(dto.TargetUrl) && !BrandUrlRules.BelongsToBrand(dto.EntryType, dto.TargetUrl, brand))
            throw UrlNotFromBrand();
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
    /// Entry definitions of a campaign, ordered by <c>sortOrder</c>, with the private
    /// <c>entryValue</c> (secret code) that the builder needs to edit and that GraphQL never exposes —
    /// hence the personal-data level (feature 016: owner or member with write permission).
    /// </summary>
    public List<CampaignEntryDefinitionInfo> ListByCampaign(long campaignId, long userId)
    {
        var campaign = _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);
        var brand = LoadBrand(campaign);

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
                var dto = MapToDto(e, brand);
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
        _access.GetCampaignOf(entry?.CampaignId, userId, AccessLevel.Write, () => new NotFoundException(ENTRY_NOT_FOUND));
        return entry;
    }

    /// <summary>Organizer DTO; <c>targetUrl</c> resolved from <paramref name="brand"/> when the entry uses the brand profile.</summary>
    private static CampaignEntryDefinitionInfo MapToDto(CampaignEntry model, Brand brand)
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
            TargetUrl = BrandUrlRules.ResolveTargetUrl(model.EntryType, model.UseBrandProfile, model.TargetUrl, brand),
            UseBrandProfile = model.UseBrandProfile,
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
        TargetUrl = dto.UseBrandProfile ? null : dto.TargetUrl,
        UseBrandProfile = dto.UseBrandProfile,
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
