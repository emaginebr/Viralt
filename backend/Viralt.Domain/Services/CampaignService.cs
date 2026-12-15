using FluentValidation;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignService : ICampaignService
{
    public const string BRAND_NOT_FOUND = "Marca não encontrada";
    public const string PUBLISH_WITHOUT_ENTRIES = "A campanha precisa de ao menos um método de pontuar para ser publicada.";
    public const string INVALID_CAMPAIGN = "Campanha inválida";
    public const string EMAIL_NOT_CONFIRMED = "Confirme seu e-mail para criar campanhas.";
    public const string PUBLISH_CALENDAR_WITHOUT_END = "A ação \"Adicionar à agenda\" precisa do fim do evento ou da data de término da campanha.";
    public const string BRAND_REQUIRED = "Escolha a marca da campanha.";
    public const string CAMPAIGN_ARCHIVED = "A campanha está arquivada e não pode ser encerrada.";

    /// <summary><c>campaigns.status</c>: 3 Ended (closes the public page, shows the winners).</summary>
    public const int STATUS_ENDED = 3;
    /// <summary><c>campaigns.status</c>: 5 Archived.</summary>
    public const int STATUS_ARCHIVED = 5;
    public const string BRAND_CHANGE_NOT_ALLOWED = "A marca não pode ser trocada: a campanha já foi publicada ou já tem participantes.";

    private readonly ICampaignRepository<Campaign> _repository;
    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly IUserRepository<User> _userRepository;
    private readonly IImageAppService _imageAppService;
    private readonly ICampaignImageCleanupService _imageCleanup;
    private readonly IValidator<CampaignInfo> _validator;
    private readonly IAccessService _access;
    private readonly IPlanLimitService _planLimits;

    /// <param name="planLimits">Feature 017: campaign limit of the plan of the brand owner.</param>
    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public CampaignService(
        ICampaignRepository<Campaign> repository,
        IBrandRepository<Brand> brandRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        IUserRepository<User> userRepository,
        IImageAppService imageAppService,
        ICampaignImageCleanupService imageCleanup,
        IValidator<CampaignInfo> validator,
        IPlanLimitService planLimits,
        IAccessService access = null)
    {
        _repository = repository;
        _brandRepository = brandRepository;
        _entryRepository = entryRepository;
        _userRepository = userRepository;
        _imageAppService = imageAppService;
        _imageCleanup = imageCleanup;
        _validator = validator;
        _planLimits = planLimits ?? throw new ArgumentNullException(nameof(planLimits));
        _access = access ?? AccessService.OwnerOnly(repository, brandRepository);
    }

    public CampaignInfo Insert(CampaignInfo dto, long userId) => Insert(dto, userId, validateImages: true);

    /// <param name="validateImages">
    /// False only for <see cref="Duplicate"/>: the copy keeps the source cover/background images (same
    /// owner, legacy links included) and both campaigns point to the same files. The logo is never copied.
    /// </param>
    private CampaignInfo Insert(CampaignInfo dto, long userId, bool validateImages)
    {
        EnsureEmailConfirmed(userId);
        Validate(dto);
        // Feature 014 (FR-008): every new campaign belongs to a brand; feature 016: own brand or a team
        // brand with write permission (reader → 403 ACCESS_WRITE_REQUIRED, no access → 404).
        if (!dto.BrandId.HasValue || dto.BrandId.Value <= 0)
            throw new DomainValidationException(BRAND_REQUIRED, new[] { BRAND_REQUIRED }, BrandCodes.BRAND_REQUIRED);
        var brand = GetWritableBrand(dto.BrandId.Value, userId);
        // Feature 017 (research R4): the campaign counts for the brand owner (covers Duplicate and a team
        // member creating in the owner's brand) â†’ 403 PLAN_LIMIT_REACHED (limit: campaigns).
        _planLimits.EnsureCanCreateCampaign(brand.UserId);
        // Image keys live in the folder of the brand owner (research R4).
        if (validateImages)
            ValidateImages(dto, null, brand.UserId);
        // A new campaign has no entry methods yet, so it can never be created already published.
        if (dto.IsPublished)
            throw new DomainValidationException(PUBLISH_WITHOUT_ENTRIES);

        var model = MapToModel(dto);
        model.CampaignId = 0;
        // Research R3: the campaign belongs to the brand owner (never to the body); the creator is audited.
        model.UserId = brand.UserId;
        model.CreatedByUserId = userId;
        // Feature 015 (research R7): the logo always comes from the brand; the legacy column is never written.
        model.LogoImage = null;

        if (!string.IsNullOrWhiteSpace(dto.Title) && string.IsNullOrWhiteSpace(dto.Slug))
        {
            model.Slug = SlugHelper.GerarSlug(dto.Title);
        }

        var saved = _repository.Insert(model);
        return MapToDto(saved, brand, canChangeBrand: true, userId);
    }

    public CampaignInfo Update(CampaignInfo dto, long userId)
    {
        var existing = _access.GetCampaign(dto.CampaignId, userId, AccessLevel.Write);
        Validate(dto);
        // Captured before the update: the repository overwrites the tracked entity.
        var previousImages = new[] { existing.LogoImage, existing.TopImage, existing.BgImage };
        var ownerUserId = existing.UserId;
        var createdByUserId = existing.CreatedByUserId;
        ValidateImages(dto, existing, ownerUserId);
        var brand = ResolveBrandForUpdate(dto, existing, userId);
        // Only the transition to published requires an entry method: campaigns that are already
        // published (including legacy ones without entries) stay editable.
        if (dto.IsPublished && !existing.IsPublished && !_entryRepository.ListEntries(dto.CampaignId).Any())
            throw new DomainValidationException(PUBLISH_WITHOUT_ENTRIES);
        // AddToCalendar (feature 008) without its own end uses the campaign end, which must exist.
        if (dto.IsPublished && !dto.EndTime.HasValue && _entryRepository.ListEntries(dto.CampaignId)
                .Any(e => !Validators.CampaignEntryValidator.HasCalendarEnd(e.EntryType, e.EventEndAt, null)))
            throw new DomainValidationException(PUBLISH_CALENDAR_WITHOUT_END,
                new[] { Validators.CampaignEntryValidator.EVENT_END_REQUIRED });

        var model = MapToModel(dto);
        // Ownership cannot be transferred through the body nor by a team member editing (research R3).
        model.UserId = ownerUserId;
        model.CreatedByUserId = createdByUserId;
        model.BrandId = brand?.BrandId ?? existing.BrandId;
        // Feature 015 (research R7): the logo always comes from the brand; a legacy logo still stored
        // is discarded here (and its file released below when nothing else references it).
        model.LogoImage = null;
        var updated = _repository.Update(model);

        // Replaced or removed platform keys are deleted once the change is saved (best-effort).
        var currentImages = new[] { updated.LogoImage, updated.TopImage, updated.BgImage };
        _imageCleanup.DeleteUnreferenced(previousImages.Except(currentImages, StringComparer.Ordinal));
        return MapToDto(updated, brand, CanChangeBrand(updated), userId);
    }

    public CampaignInfo GetById(long campaignId, long userId)
    {
        var model = _access.GetCampaign(campaignId, userId, AccessLevel.Read);
        return MapToDto(model, LoadBrand(model.BrandId), CanChangeBrand(model), userId);
    }

    public CampaignInfo Duplicate(long campaignId, long userId)
    {
        // Checked before reading the source: an unconfirmed organizer gets the same 403 for any id.
        EnsureEmailConfirmed(userId);
        var source = _access.GetCampaign(campaignId, userId, AccessLevel.Write);
        // The copy stays in the brand of the source (feature 014, research R7); its logo is the brand's.
        var existing = MapToDto(source, null, false, null);

        existing.CampaignId = 0;
        existing.Title = existing.Title + " (Copy)";
        existing.Slug = null;
        existing.IsPublished = false;
        existing.TotalEntries = 0;
        existing.TotalParticipants = 0;
        existing.ViewCount = 0;

        return Insert(existing, userId, validateImages: false);
    }

    /// <summary>
    /// Creating a campaign (insert or duplicate) requires a confirmed account e-mail. Read from the
    /// database on every call (never from a token claim): the organizer may confirm after logging in.
    /// Editing, publishing and deleting existing campaigns are not affected.
    /// </summary>
    private void EnsureEmailConfirmed(long userId) =>
        AccountRules.EnsureEmailConfirmed(_userRepository, userId, EMAIL_NOT_CONFIRMED);

    public void Delete(long campaignId, long userId)
    {
        var campaign = _access.GetCampaign(campaignId, userId, AccessLevel.Write);
        var images = new[] { campaign.LogoImage, campaign.TopImage, campaign.BgImage };
        _repository.Delete(campaignId);
        // Prize images are cleaned when the prizes are deleted (PrizeService.Delete).
        _imageCleanup.DeleteUnreferenced(images);
    }

    public CampaignInfo End(long campaignId, long userId)
    {
        var model = _access.GetCampaign(campaignId, userId, AccessLevel.Write);
        if (model.Status == STATUS_ARCHIVED)
            throw new ConflictException(CAMPAIGN_ARCHIVED, CampaignCodes.CAMPAIGN_ARCHIVED);
        if (model.Status != STATUS_ENDED)
        {
            // Only the status: end time, publication and winners stay as they are.
            model.Status = STATUS_ENDED;
            model = _repository.Update(model) ?? model;
        }
        return MapToDto(model, LoadBrand(model.BrandId), CanChangeBrand(model), userId);
    }

    public List<CampaignInfo> ListByUser(long userId)
    {
        var campaigns = _repository.ListByUser(userId).ToList();
        if (campaigns.Count == 0)
            return new List<CampaignInfo>();

        // One query per kind of data, not per campaign.
        var brands = (_brandRepository.ListByUser(userId) ?? Enumerable.Empty<Brand>()).ToDictionary(b => b.BrandId);
        var withParticipants = _repository.ListIdsWithParticipants(userId) ?? new HashSet<long>();
        return campaigns
            .Select(c => MapToDto(c,
                c.BrandId.HasValue && brands.TryGetValue(c.BrandId.Value, out var brand) ? brand : null,
                !c.IsPublished && !withParticipants.Contains(c.CampaignId), userId))
            .ToList();
    }

    public CampaignInfo GetBySlug(string slug)
    {
        var model = _repository.GetBySlug(slug);
        return model == null ? null : MapToDto(model, LoadBrand(model.BrandId), false, null);
    }

    public void IncrementViewCount(long campaignId)
    {
        var model = _repository.GetById(campaignId);
        if (model == null) return;
        model.ViewCount += 1;
        _repository.Update(model);
    }

    private void Validate(CampaignInfo dto)
    {
        var result = _validator.Validate(dto);
        if (!result.IsValid)
            throw new DomainValidationException(INVALID_CAMPAIGN, result.Errors.Select(e => e.ErrorMessage).Distinct());
    }

    /// <summary>
    /// data-model §4 for cover and background (400 "Imagem inválida: envie um arquivo"). The logo is not
    /// validated: it belongs to the brand and the value received is ignored (feature 014, research R5).
    /// </summary>
    private static void ValidateImages(CampaignInfo dto, Campaign current, long userId)
    {
        CampaignImageRules.ValidateIncoming(dto.TopImage, current?.TopImage, userId);
        CampaignImageRules.ValidateIncoming(dto.BgImage, current?.BgImage, userId);
    }

    /// <summary>
    /// Brand (with profiles) the user can write: own or of a team with write permission (feature 016).
    /// Missing or without access → 404 <c>BRAND_NOT_FOUND</c>; team reader → 403 <c>ACCESS_WRITE_REQUIRED</c>.
    /// </summary>
    private Brand GetWritableBrand(long brandId, long userId) =>
        _access.RequireBrand(brandId, userId, AccessLevel.Write);

    private Brand LoadBrand(long? brandId) =>
        brandId.HasValue ? _brandRepository.GetById(brandId.Value) : null;

    /// <summary>FR-010: the brand can change only while the campaign is not published and has no participants.</summary>
    private bool CanChangeBrand(Campaign campaign) =>
        campaign != null && !campaign.IsPublished && !_repository.HasParticipants(campaign.CampaignId);

    /// <summary>
    /// Brand kept or chosen by an update (research R7). No <c>brandId</c> keeps the current brand; a legacy
    /// campaign without brand may get one at any time; changing it is allowed only while the campaign is
    /// not published and has no participants (409 <c>BRAND_CHANGE_NOT_ALLOWED</c>), and the entries must
    /// still resolve against the new brand (profiles used, content links).
    /// </summary>
    private Brand ResolveBrandForUpdate(CampaignInfo dto, Campaign existing, long userId)
    {
        var requested = dto.BrandId is > 0 ? dto.BrandId : null;
        if (!requested.HasValue || requested == existing.BrandId)
            return LoadBrand(existing.BrandId);

        // Feature 016: write on the destination too (the source is already checked by the update), and
        // the destination must belong to the owner of the campaign — a campaign never changes owner.
        var brand = GetWritableBrand(requested.Value, userId);
        if (brand.UserId != existing.UserId)
            throw new NotFoundException(BRAND_NOT_FOUND, BrandCodes.BRAND_NOT_FOUND);
        if (!existing.BrandId.HasValue)
            return brand;

        if (existing.IsPublished || _repository.HasParticipants(existing.CampaignId))
            throw new ConflictException(BRAND_CHANGE_NOT_ALLOWED, BrandCodes.BRAND_CHANGE_NOT_ALLOWED);

        EnsureEntriesFitBrand(existing.CampaignId, LoadBrand(existing.BrandId), brand);
        return brand;
    }

    /// <summary>
    /// Entries of the campaign checked against the new brand: a brand profile in use must exist there
    /// (400 <c>BRAND_PROFILE_MISSING</c>) and a content link that belonged to the old brand must belong to
    /// the new one (400 <c>URL_NOT_FROM_BRAND</c>).
    /// </summary>
    private void EnsureEntriesFitBrand(long campaignId, Brand current, Brand next)
    {
        foreach (var entry in _entryRepository.ListEntries(campaignId) ?? Enumerable.Empty<CampaignEntry>())
        {
            if (entry.UseBrandProfile)
            {
                if (BrandUrlRules.ResolveProfileUrl(entry.EntryType, next) == null)
                    throw CampaignEntryService.ProfileMissing(entry.EntryType);
            }
            else if (!string.IsNullOrWhiteSpace(entry.TargetUrl)
                     && BrandUrlRules.BelongsToBrand(entry.EntryType, entry.TargetUrl, current)
                     && !BrandUrlRules.BelongsToBrand(entry.EntryType, entry.TargetUrl, next))
            {
                throw CampaignEntryService.UrlNotFromBrand();
            }
        }
    }

    /// <summary>Brand summary of the organizer reads; null for legacy campaigns without brand.</summary>
    private CampaignBrandInfo MapBrand(Brand brand) => brand == null
        ? null
        : new CampaignBrandInfo
        {
            BrandId = brand.BrandId,
            Name = brand.Name,
            LogoImageUrl = ResolveImageUrl(brand.LogoImage)
        };

    /// <param name="viewerUserId">
    /// User reading the campaign: fills <c>owner</c>/<c>access</c> (feature 016). Null for public reads
    /// and internal copies.
    /// </param>
    private CampaignInfo MapToDto(Campaign model, Brand brand, bool canChangeBrand, long? viewerUserId)
    {
        if (model == null) return null;
        var brandInfo = MapBrand(brand);
        return new CampaignInfo
        {
            CampaignId = model.CampaignId,
            UserId = model.UserId,
            Title = model.Title,
            Description = model.Description,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            Status = model.Status,
            NameRequired = model.NameRequired,
            EmailRequired = model.EmailRequired,
            PhoneRequired = model.PhoneRequired,
            MinAge = model.MinAge,
            BgImage = model.BgImage,
            TopImage = model.TopImage,
            YoutubeUrl = model.YoutubeUrl,
            CustomCss = model.CustomCss,
            MinEntry = model.MinEntry,
            Slug = model.Slug,
            Timezone = model.Timezone,
            MaxEntriesPerUser = model.MaxEntriesPerUser,
            WinnerCount = model.WinnerCount,
            IsPublished = model.IsPublished,
            Password = model.Password,
            ThemePrimaryColor = model.ThemePrimaryColor,
            ThemeSecondaryColor = model.ThemeSecondaryColor,
            ThemeBgColor = model.ThemeBgColor,
            ThemeFont = model.ThemeFont,
            // Feature 015 (research R7): always null; the logo comes from the brand.
            LogoImage = null,
            TermsUrl = model.TermsUrl,
            RedirectUrl = model.RedirectUrl,
            WelcomeEmailEnabled = model.WelcomeEmailEnabled,
            WelcomeEmailSubject = model.WelcomeEmailSubject,
            WelcomeEmailBody = model.WelcomeEmailBody,
            GeoCountries = model.GeoCountries,
            BlockVpn = model.BlockVpn,
            RequireEmailVerification = model.RequireEmailVerification,
            EntryType = model.EntryType.ToString(),
            TotalEntries = model.TotalEntries,
            TotalParticipants = model.TotalParticipants,
            ViewCount = model.ViewCount,
            GaTrackingId = model.GaTrackingId,
            FbPixelId = model.FbPixelId,
            TiktokPixelId = model.TiktokPixelId,
            GtmId = model.GtmId,
            BrandId = model.BrandId,
            Language = model.Language,
            BgImageMode = model.BgImageMode,
            BgOverlay = model.BgOverlay,
            // Feature 015 (research R7): the brand logo only (null when the brand has none).
            LogoImageUrl = brandInfo?.LogoImageUrl,
            TopImageUrl = ResolveImageUrl(model.TopImage),
            BgImageUrl = ResolveImageUrl(model.BgImage),
            Brand = brandInfo,
            CanChangeBrand = canChangeBrand,
            CreatedByUserId = viewerUserId.HasValue ? model.CreatedByUserId : null,
            Owner = viewerUserId.HasValue ? _access.ToOwnerInfo(model.UserId) : null,
            Access = viewerUserId.HasValue ? _access.ToAccessInfo(_access.GetCampaignRole(model, viewerUserId.Value)) : null
        };
    }

    /// <summary>Key or legacy link → public URL; empty → null (feature 007, research R3).</summary>
    private string ResolveImageUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var url = _imageAppService.GetImageUrl(value);
        return string.IsNullOrEmpty(url) ? null : url;
    }

    private static Campaign MapToModel(CampaignInfo dto) => new()
    {
        CampaignId = dto.CampaignId,
        UserId = dto.UserId,
        Title = dto.Title,
        Description = dto.Description,
        StartTime = dto.StartTime.HasValue ? DbClock.ToDb(dto.StartTime.Value) : null,
        EndTime = dto.EndTime.HasValue ? DbClock.ToDb(dto.EndTime.Value) : null,
        Status = dto.Status,
        NameRequired = dto.NameRequired,
        EmailRequired = dto.EmailRequired,
        PhoneRequired = dto.PhoneRequired,
        MinAge = dto.MinAge,
        BgImage = dto.BgImage,
        TopImage = dto.TopImage,
        YoutubeUrl = dto.YoutubeUrl,
        CustomCss = dto.CustomCss,
        MinEntry = dto.MinEntry,
        Slug = dto.Slug,
        Timezone = dto.Timezone,
        MaxEntriesPerUser = dto.MaxEntriesPerUser,
        WinnerCount = dto.WinnerCount ?? 0,
        IsPublished = dto.IsPublished,
        Password = dto.Password,
        ThemePrimaryColor = dto.ThemePrimaryColor,
        ThemeSecondaryColor = dto.ThemeSecondaryColor,
        ThemeBgColor = dto.ThemeBgColor,
        ThemeFont = dto.ThemeFont,
        // Feature 015 (research R7): the logo of the input is ignored.
        LogoImage = null,
        TermsUrl = dto.TermsUrl,
        RedirectUrl = dto.RedirectUrl,
        WelcomeEmailEnabled = dto.WelcomeEmailEnabled,
        WelcomeEmailSubject = dto.WelcomeEmailSubject,
        WelcomeEmailBody = dto.WelcomeEmailBody,
        GeoCountries = dto.GeoCountries,
        BlockVpn = dto.BlockVpn,
        RequireEmailVerification = dto.RequireEmailVerification,
        EntryType = int.TryParse(dto.EntryType, out var et) ? et : 0,
        TotalEntries = dto.TotalEntries,
        TotalParticipants = dto.TotalParticipants,
        ViewCount = dto.ViewCount,
        GaTrackingId = dto.GaTrackingId,
        FbPixelId = dto.FbPixelId,
        TiktokPixelId = dto.TiktokPixelId,
        GtmId = dto.GtmId,
        BrandId = dto.BrandId,
        Language = dto.Language,
        BgImageMode = dto.BgImageMode,
        BgOverlay = dto.BgOverlay
    };
}
