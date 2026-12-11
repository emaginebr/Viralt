using FluentValidation;
using Microsoft.Extensions.Options;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IBrandService"/>
public class BrandService : IBrandService
{
    public const string MSG_BRAND_NOT_FOUND = "Marca não encontrada";
    public const string MSG_INVALID_BRAND = "Marca inválida";
    public const string MSG_EMAIL_NOT_CONFIRMED = "Confirme seu e-mail para criar marcas.";
    public const string MSG_LIMIT_REACHED = "Você atingiu o limite de {0} marcas. Exclua uma marca sem campanhas para criar outra.";
    public const string MSG_HAS_CAMPAIGNS = "Esta marca tem campanhas vinculadas e não pode ser excluída.";
    public const string MSG_PROFILE_IN_USE = "Este perfil, link ou site é usado por tarefas de campanhas desta marca. Altere essas tarefas antes de removê-lo.";

    /// <summary>Slug used when the name has no letters or digits (e.g. only emoji).</summary>
    public const string FALLBACK_SLUG = "marca";

    private readonly IBrandRepository<Brand> _repository;
    private readonly IBrandProfileRepository<BrandProfile> _profileRepository;
    private readonly IUserRepository<User> _userRepository;
    private readonly IImageAppService _imageAppService;
    private readonly ICampaignImageCleanupService _imageCleanup;
    private readonly IValidator<BrandSaveInfo> _validator;
    private readonly IUnitOfWork _unitOfWork;
    private readonly BrandSettings _settings;
    private readonly IAccessService _access;
    private readonly IBrandWritePermissionRepository<BrandWritePermission> _permissionRepository;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    /// <param name="permissionRepository">Write permissions removed with the brand (feature 016).</param>
    public BrandService(
        IBrandRepository<Brand> repository,
        IBrandProfileRepository<BrandProfile> profileRepository,
        IUserRepository<User> userRepository,
        IImageAppService imageAppService,
        ICampaignImageCleanupService imageCleanup,
        IValidator<BrandSaveInfo> validator,
        IOptions<BrandSettings> settings = null,
        IUnitOfWork unitOfWork = null,
        IAccessService access = null,
        IBrandWritePermissionRepository<BrandWritePermission> permissionRepository = null)
    {
        _repository = repository;
        _profileRepository = profileRepository;
        _userRepository = userRepository;
        _imageAppService = imageAppService;
        _imageCleanup = imageCleanup;
        _validator = validator;
        _settings = settings?.Value ?? new BrandSettings();
        _unitOfWork = unitOfWork;
        _access = access ?? AccessService.OwnerOnly(null, repository);
        _permissionRepository = permissionRepository;
    }

    /// <summary><c>Brands:MaxPerUser</c>; values ≤ 0 fall back to the default (10).</summary>
    public int MaxPerUser => _settings.MaxPerUser > 0 ? _settings.MaxPerUser : BrandSettings.DEFAULT_MAX_PER_USER;

    /// <summary>
    /// Own brands first, then the brands of the teams the user belongs to (feature 016), each with
    /// <c>owner</c>/<c>access</c>. <c>count</c>/<c>max</c> are about the own brands only.
    /// </summary>
    public BrandListResult List(long userId)
    {
        var result = new List<BrandInfo>();
        var ownCount = 0;
        foreach (var ownerId in _access.ReadableOwnerIds(userId))
        {
            var brands = (_repository.ListByUser(ownerId) ?? Enumerable.Empty<Brand>()).ToList();
            if (brands.Count == 0)
                continue;
            if (ownerId == userId)
                ownCount = brands.Count;
            var counts = _repository.CountCampaignsByUser(ownerId) ?? new Dictionary<long, int>();
            result.AddRange(brands.Select(b => MapToDto(b, counts.TryGetValue(b.BrandId, out var c) ? c : 0, userId)));
        }

        return new BrandListResult
        {
            Sucesso = true,
            Brands = result,
            Count = ownCount,
            Max = MaxPerUser
        };
    }

    public BrandInfo Get(long brandId, long userId)
    {
        var brand = _access.RequireBrand(brandId, userId, AccessLevel.Read);
        return MapToDto(brand, _repository.CountCampaigns(brand.BrandId), userId);
    }

    public BrandInfo Insert(BrandSaveInfo dto, long userId)
    {
        AccountRules.EnsureEmailConfirmed(_userRepository, userId, MSG_EMAIL_NOT_CONFIRMED);
        Validate(dto);

        // The existing brands keep working above the limit (e.g. limit reduced); only new ones are refused.
        if (_repository.CountByUser(userId) >= MaxPerUser)
        {
            var message = string.Format(MSG_LIMIT_REACHED, MaxPerUser);
            throw new DomainValidationException(message, new[] { message }, BrandCodes.BRAND_LIMIT_REACHED);
        }

        var logo = NullIfBlank(dto.LogoImage);
        CampaignImageRules.ValidateIncoming(logo, null, userId);

        var now = DbClock.UtcNow();
        var name = dto.Name.Trim();
        var model = new Brand
        {
            // The owner always comes from the authenticated user, never from the body.
            UserId = userId,
            Name = name,
            Slug = UniqueSlug(userId, name, null),
            LogoImage = logo,
            WebsiteUrl = NullIfBlank(dto.WebsiteUrl),
            ContactEmail = NullIfBlank(dto.ContactEmail),
            ShowContactEmail = dto.ShowContactEmail,
            CreatedAt = now,
            Profiles = MapProfiles(dto.Profiles, now)
        };

        var saved = _repository.Insert(model);
        return MapToDto(saved, 0, userId);
    }

    public BrandInfo Update(BrandSaveInfo dto, long userId)
    {
        Validate(dto);
        // Feature 016: owner or team member with write permission on the brand.
        var existing = _access.RequireBrand(dto.BrandId, userId, AccessLevel.Write);
        var ownerUserId = existing.UserId;

        // The logo key lives in the folder of the brand owner (research R4).
        var logo = NullIfBlank(dto.LogoImage);
        CampaignImageRules.ValidateIncoming(logo, existing.LogoImage, ownerUserId);

        var now = DbClock.UtcNow();
        var proposed = new Brand
        {
            BrandId = existing.BrandId,
            UserId = existing.UserId,
            WebsiteUrl = NullIfBlank(dto.WebsiteUrl),
            Profiles = MapProfiles(dto.Profiles, now)
        };
        EnsureProfilesNotInUse(existing, proposed);

        // Captured before the update: the repository overwrites the tracked entity.
        var previousLogo = existing.LogoImage;
        var name = dto.Name.Trim();

        existing.Slug = string.Equals(existing.Name, name, StringComparison.Ordinal)
            ? existing.Slug
            : UniqueSlug(ownerUserId, name, existing.BrandId);
        existing.Name = name;
        existing.LogoImage = logo;
        existing.WebsiteUrl = proposed.WebsiteUrl;
        existing.ContactEmail = NullIfBlank(dto.ContactEmail);
        existing.ShowContactEmail = dto.ShowContactEmail;
        existing.UpdatedAt = now;

        Brand updated;
        IList<BrandProfile> profiles;
        using (var transaction = _unitOfWork?.BeginTransaction())
        {
            updated = _repository.Update(existing);
            profiles = _profileRepository.ReplaceForBrand(existing.BrandId, proposed.Profiles);
            transaction?.Commit();
        }
        updated.Profiles = profiles;

        // Replaced or removed platform key deleted once the change is saved (best-effort).
        if (!string.Equals(previousLogo, updated.LogoImage, StringComparison.Ordinal))
            _imageCleanup.DeleteUnreferenced(new[] { previousLogo });

        return MapToDto(updated, _repository.CountCampaigns(updated.BrandId), userId);
    }

    public void Delete(long brandId, long userId)
    {
        // Owner only (feature 016): a team member gets 403 ACCESS_OWNER_REQUIRED, anyone else 404.
        var brand = _access.RequireBrand(brandId, userId, AccessLevel.Owner);
        // Any campaign (ended or never published included) protects the brand.
        if (_repository.CountCampaigns(brand.BrandId) > 0)
            throw new ConflictException(MSG_HAS_CAMPAIGNS, BrandCodes.BRAND_HAS_CAMPAIGNS);

        var logo = brand.LogoImage;
        // The write permissions on the brand go with it (no cascade in the database).
        _permissionRepository?.DeleteByBrand(brand.BrandId);
        _repository.Delete(brand.BrandId);
        _imageCleanup.DeleteUnreferenced(new[] { logo });
    }

    public IReadOnlyList<BrandNetworkInfo> Networks() => BrandNetworks.All;

    private void Validate(BrandSaveInfo dto)
    {
        if (dto == null)
            throw new DomainValidationException(MSG_INVALID_BRAND, new[] { BrandValidator.MSG_NAME_REQUIRED });

        var result = _validator.Validate(dto);
        if (result.IsValid)
            return;

        var code = result.Errors.Any(e => e.ErrorCode == BrandCodes.INVALID_BRAND_PROFILE)
            ? BrandCodes.INVALID_BRAND_PROFILE
            : null;
        throw new DomainValidationException(MSG_INVALID_BRAND, result.Errors.Select(e => e.ErrorMessage).Distinct(), code);
    }

    /// <summary>
    /// Research R7 / FR-016: an entry of a campaign of the brand that resolves today must keep
    /// resolving after the change. Entries that use the brand profile need the profile of their network
    /// (or the website, VisitPage); content links must still belong to the brand. Legacy entries that
    /// did not belong to the brand before are not affected.
    /// </summary>
    private void EnsureProfilesNotInUse(Brand current, Brand proposed)
    {
        var blocked = _repository.ListEntryTargets(current.BrandId)
            .Where(e => e.UseBrandProfile
                ? BrandUrlRules.ResolveProfileUrl(e.EntryType, current) != null
                  && BrandUrlRules.ResolveProfileUrl(e.EntryType, proposed) == null
                : BrandUrlRules.BelongsToBrand(e.EntryType, e.TargetUrl, current)
                  && !BrandUrlRules.BelongsToBrand(e.EntryType, e.TargetUrl, proposed))
            .GroupBy(e => e.CampaignId)
            .Select(g => new BrandCampaignRefInfo { CampaignId = g.Key, Title = g.First().CampaignTitle })
            .OrderBy(c => c.CampaignId)
            .ToList();

        if (blocked.Count > 0)
            throw new BrandProfileInUseException(MSG_PROFILE_IN_USE, blocked);
    }

    /// <summary>Slug of the name, unique per organizer (<c>-2</c>, <c>-3</c>… when taken).</summary>
    private string UniqueSlug(long userId, string name, long? exceptBrandId)
    {
        var baseSlug = SlugHelper.GerarSlug(name);
        if (string.IsNullOrEmpty(baseSlug))
            baseSlug = FALLBACK_SLUG;

        var slug = baseSlug;
        for (var suffix = 2; _repository.SlugExists(userId, slug, exceptBrandId); suffix++)
            slug = $"{baseSlug}-{suffix}";
        return slug;
    }

    /// <summary>Validated profiles as models: Instagram canonical URL, other URLs trimmed, label only for links.</summary>
    private static List<BrandProfile> MapProfiles(IEnumerable<BrandProfileInfo> profiles, DateTime now) =>
        (profiles ?? Enumerable.Empty<BrandProfileInfo>())
            .Where(p => p != null)
            .Select(p => new BrandProfile
            {
                Network = p.Network,
                Url = BrandUrlRules.NormalizeProfileUrl((BrandNetwork)p.Network, p.Url),
                Label = p.Network == (int)BrandNetwork.Link ? p.Label?.Trim() : null,
                CreatedAt = now
            })
            .ToList();

    private BrandInfo MapToDto(Brand model, int campaignCount, long viewerUserId) => new()
    {
        Owner = _access.ToOwnerInfo(model.UserId),
        Access = _access.ToAccessInfo(_access.GetBrandRole(model, viewerUserId)),
        BrandId = model.BrandId,
        Name = model.Name,
        Slug = model.Slug,
        LogoImage = model.LogoImage,
        LogoImageUrl = ResolveImageUrl(model.LogoImage),
        WebsiteUrl = model.WebsiteUrl,
        ContactEmail = model.ContactEmail,
        ShowContactEmail = model.ShowContactEmail,
        Profiles = (model.Profiles ?? Enumerable.Empty<BrandProfile>())
            .OrderBy(p => p.Network)
            .ThenBy(p => p.BrandProfileId)
            .Select(p => new BrandProfileInfo { Network = p.Network, Url = p.Url, Label = p.Label })
            .ToList(),
        CampaignCount = campaignCount,
        CreatedAt = model.CreatedAt,
        UpdatedAt = model.UpdatedAt
    };

    /// <summary>Key or legacy link → public URL; empty → null.</summary>
    private string ResolveImageUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var url = _imageAppService.GetImageUrl(value);
        return string.IsNullOrEmpty(url) ? null : url;
    }

    private static string NullIfBlank(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
