using Microsoft.Extensions.Caching.Memory;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IAccessService"/>
public class AccessService : IAccessService
{
    public const string MSG_BRAND_NOT_FOUND = BrandService.MSG_BRAND_NOT_FOUND;
    public const string MSG_CAMPAIGN_NOT_FOUND = CampaignOwnership.CAMPAIGN_NOT_FOUND;
    public const string MSG_WRITE_REQUIRED = "Você tem acesso de leitura nesta marca. Peça ao dono permissão de edição.";
    public const string MSG_OWNER_REQUIRED = "Somente o dono da marca pode fazer isso.";
    public const string MSG_EMAIL_NOT_CONFIRMED = "Confirme seu e-mail para continuar.";

    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly ITeamMemberRepository<TeamMember> _teamMemberRepository;
    private readonly IBrandWritePermissionRepository<BrandWritePermission> _permissionRepository;
    private readonly IUserRepository<User> _userRepository;
    private readonly IMemoryCache _memoryCache;
    private readonly IPlanService _planService;

    /// <summary>Owners whose effective plan includes a team, computed once per request (feature 017).</summary>
    private readonly Dictionary<long, bool> _ownerTeamAllowed = new();

    /// <summary>Readable owners per user, computed once per request (the service is scoped).</summary>
    private readonly Dictionary<long, IReadOnlyList<long>> _readableOwners = new();

    /// <summary>Owner names, loaded once per request.</summary>
    private readonly Dictionary<long, string> _ownerNames = new();

    public AccessService(
        IBrandRepository<Brand> brandRepository,
        ICampaignRepository<Campaign> campaignRepository,
        ITeamMemberRepository<TeamMember> teamMemberRepository,
        IBrandWritePermissionRepository<BrandWritePermission> permissionRepository,
        IUserRepository<User> userRepository,
        IMemoryCache memoryCache = null,
        IPlanService planService = null)
    {
        _planService = planService;
        _brandRepository = brandRepository;
        _campaignRepository = campaignRepository;
        _teamMemberRepository = teamMemberRepository;
        _permissionRepository = permissionRepository;
        _userRepository = userRepository;
        _memoryCache = memoryCache ?? new MemoryCache(new MemoryCacheOptions());
    }

    /// <summary>
    /// Owner-only access (no team) for services built without DI — unit tests that predate teams. Never
    /// grants more than the owner check of before feature 016.
    /// </summary>
    public static IAccessService OwnerOnly(ICampaignRepository<Campaign> campaignRepository, IBrandRepository<Brand> brandRepository = null) =>
        new AccessService(brandRepository, campaignRepository, null, null, null);

    // ---------- e-mail confirmed ----------

    public async Task<bool> IsEmailConfirmedAsync(long userId)
    {
        var key = EmailConfirmedCache.Key(userId);
        if (_memoryCache.TryGetValue(key, out bool confirmed))
            return confirmed;

        if (_userRepository == null)
            return true;
        var user = await _userRepository.GetByIdAsync(userId);
        confirmed = user != null && user.EmailConfirmed;
        _memoryCache.Set(key, confirmed, EmailConfirmedCache.DURATION);
        return confirmed;
    }

    public void EnsureEmailConfirmed(long userId)
    {
        if (!IsEmailConfirmedAsync(userId).GetAwaiter().GetResult())
            throw new ForbiddenException(MSG_EMAIL_NOT_CONFIRMED, AccessCodes.EMAIL_NOT_CONFIRMED);
    }

    // ---------- roles ----------

    public BrandRole GetBrandRole(long brandId, long userId) => GetBrandRole(_brandRepository?.GetById(brandId), userId);

    public BrandRole GetBrandRole(Brand brand, long userId)
    {
        if (brand == null || userId <= 0)
            return BrandRole.None;
        return RoleFor(brand.UserId, brand.BrandId, userId);
    }

    public BrandRole GetCampaignRole(Campaign campaign, long userId)
    {
        if (campaign == null || userId <= 0)
            return BrandRole.None;
        return RoleFor(campaign.UserId, campaign.BrandId, userId);
    }

    /// <summary>
    /// Owner of the resource → owner; member of the owner's team → writer when it has a permission on
    /// the brand, reader otherwise; anyone else → none. A permission without membership is worthless.
    /// Feature 017: members of an owner whose effective plan has no team (free plan) are suspended → none;
    /// the membership is kept and works again as soon as the owner pays.
    /// </summary>
    private BrandRole RoleFor(long ownerUserId, long? brandId, long userId)
    {
        if (ownerUserId == userId)
            return BrandRole.Owner;
        if (_teamMemberRepository == null || !_teamMemberRepository.Exists(ownerUserId, userId))
            return BrandRole.None;
        if (!OwnerHasTeam(ownerUserId))
            return BrandRole.None;
        return brandId is long id && _permissionRepository != null && _permissionRepository.Exists(id, userId)
            ? BrandRole.Writer
            : BrandRole.Reader;
    }

    // ---------- requirements ----------

    public Brand RequireBrand(long brandId, long userId, AccessLevel level)
    {
        var brand = _brandRepository?.GetById(brandId);
        Require(GetBrandRole(brand, userId), level, () => new NotFoundException(MSG_BRAND_NOT_FOUND, BrandCodes.BRAND_NOT_FOUND));
        return brand;
    }

    public Campaign RequireCampaign(long campaignId, long userId, AccessLevel level) =>
        RequireCampaign(campaignId, userId, level, () => new NotFoundException(MSG_CAMPAIGN_NOT_FOUND));

    public Campaign RequireCampaign(long campaignId, long userId, AccessLevel level, Func<Exception> notFound)
    {
        var campaign = _campaignRepository.GetById(campaignId);
        Require(GetCampaignRole(campaign, userId), level, notFound);
        return campaign;
    }

    public void Require(BrandRole role, AccessLevel level, Func<Exception> notFound)
    {
        if (role == BrandRole.None)
            throw notFound?.Invoke() ?? new NotFoundException();

        switch (level)
        {
            case AccessLevel.Read:
                return;
            case AccessLevel.Write:
            case AccessLevel.PersonalData:
                if (role == BrandRole.Reader)
                    throw new ForbiddenException(MSG_WRITE_REQUIRED, AccessCodes.ACCESS_WRITE_REQUIRED);
                return;
            case AccessLevel.Owner:
                if (role != BrandRole.Owner)
                    throw new ForbiddenException(MSG_OWNER_REQUIRED, AccessCodes.ACCESS_OWNER_REQUIRED);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(level), level, null);
        }
    }

    // ---------- lists ----------

    public IReadOnlyList<long> ReadableOwnerIds(long userId)
    {
        if (_readableOwners.TryGetValue(userId, out var cached))
            return cached;

        EnsureEmailConfirmed(userId);
        var owners = new List<long> { userId };
        if (_teamMemberRepository != null)
            owners.AddRange((_teamMemberRepository.ListOwnerIdsByMember(userId) ?? new List<long>())
                .Where(id => id != userId)
                .Distinct()
                // Feature 017: teams of owners without a team in the plan are suspended (not readable).
                .Where(OwnerHasTeam));
        _readableOwners[userId] = owners;
        return owners;
    }

    /// <summary>True when the effective plan of <paramref name="ownerUserId"/> includes a team (no plan service → true).</summary>
    private bool OwnerHasTeam(long ownerUserId)
    {
        if (_planService == null)
            return true;
        if (!_ownerTeamAllowed.TryGetValue(ownerUserId, out var allowed))
        {
            allowed = _planService.GetEffectivePlan(ownerUserId).Team;
            _ownerTeamAllowed[ownerUserId] = allowed;
        }
        return allowed;
    }

    public OwnerInfo ToOwnerInfo(long ownerUserId)
    {
        if (!_ownerNames.TryGetValue(ownerUserId, out var name))
        {
            var owner = _userRepository?.GetByIdAsync(ownerUserId).GetAwaiter().GetResult();
            name = owner == null ? null : TeamInviteService.OwnerName(owner);
            _ownerNames[ownerUserId] = name;
        }
        return new OwnerInfo { UserId = ownerUserId, Name = name };
    }

    public AccessInfo ToAccessInfo(BrandRole role) => role switch
    {
        BrandRole.Owner => new AccessInfo { Role = AccessRoles.OWNER, CanWrite = true, CanViewPersonalData = true },
        BrandRole.Writer => new AccessInfo { Role = AccessRoles.WRITER, CanWrite = true, CanViewPersonalData = true },
        BrandRole.Reader => new AccessInfo { Role = AccessRoles.READER, CanWrite = false, CanViewPersonalData = false },
        _ => null
    };
}
