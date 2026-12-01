using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

public class CampaignService : ICampaignService
{
    public const string BRAND_NOT_FOUND = "Marca não encontrada";
    public const string PUBLISH_WITHOUT_ENTRIES = "A campanha precisa de ao menos um método de pontuar para ser publicada.";

    private readonly ICampaignRepository<Campaign> _repository;
    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;

    public CampaignService(
        ICampaignRepository<Campaign> repository,
        IBrandRepository<Brand> brandRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository)
    {
        _repository = repository;
        _brandRepository = brandRepository;
        _entryRepository = entryRepository;
    }

    public CampaignInfo Insert(CampaignInfo dto, long userId)
    {
        EnsureBrandOwned(dto.BrandId, userId);
        // A new campaign has no entry methods yet, so it can never be created already published.
        if (dto.IsPublished)
            throw new DomainValidationException(PUBLISH_WITHOUT_ENTRIES);

        var model = MapToModel(dto);
        model.CampaignId = 0;
        // The owner always comes from the authenticated user, never from the body.
        model.UserId = userId;

        if (!string.IsNullOrWhiteSpace(dto.Title) && string.IsNullOrWhiteSpace(dto.Slug))
        {
            model.Slug = SlugHelper.GerarSlug(dto.Title);
        }

        var saved = _repository.Insert(model);
        return MapToDto(saved);
    }

    public CampaignInfo Update(CampaignInfo dto, long userId)
    {
        var existing = _repository.GetOwnedCampaign(dto.CampaignId, userId);
        EnsureBrandOwned(dto.BrandId, userId);
        // Only the transition to published requires an entry method: campaigns that are already
        // published (including legacy ones without entries) stay editable.
        if (dto.IsPublished && !existing.IsPublished && !_entryRepository.ListEntries(dto.CampaignId).Any())
            throw new DomainValidationException(PUBLISH_WITHOUT_ENTRIES);

        var model = MapToModel(dto);
        // Ownership cannot be transferred through the body.
        model.UserId = userId;
        var updated = _repository.Update(model);
        return MapToDto(updated);
    }

    public CampaignInfo GetById(long campaignId, long userId)
    {
        return MapToDto(_repository.GetOwnedCampaign(campaignId, userId));
    }

    public CampaignInfo Duplicate(long campaignId, long userId)
    {
        var existing = MapToDto(_repository.GetOwnedCampaign(campaignId, userId));

        existing.CampaignId = 0;
        existing.Title = existing.Title + " (Copy)";
        existing.Slug = null;
        existing.IsPublished = false;
        existing.TotalEntries = 0;
        existing.TotalParticipants = 0;
        existing.ViewCount = 0;

        return Insert(existing, userId);
    }

    public void Delete(long campaignId, long userId)
    {
        _repository.GetOwnedCampaign(campaignId, userId);
        _repository.Delete(campaignId);
    }

    public List<CampaignInfo> ListByUser(long userId)
    {
        return _repository.ListByUser(userId).Select(MapToDto).ToList();
    }

    public CampaignInfo GetBySlug(string slug)
    {
        var model = _repository.GetBySlug(slug);
        return MapToDto(model);
    }

    public void IncrementViewCount(long campaignId)
    {
        var model = _repository.GetById(campaignId);
        if (model == null) return;
        model.ViewCount += 1;
        _repository.Update(model);
    }

    private void EnsureBrandOwned(long? brandId, long userId)
    {
        if (!brandId.HasValue) return;
        var brand = _brandRepository.GetById(brandId.Value);
        if (brand == null || brand.UserId != userId)
            throw new NotFoundException(BRAND_NOT_FOUND);
    }

    private static CampaignInfo MapToDto(Campaign model)
    {
        if (model == null) return null;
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
            LogoImage = model.LogoImage,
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
            Language = model.Language
        };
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
        LogoImage = dto.LogoImage,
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
        Language = dto.Language
    };
}
