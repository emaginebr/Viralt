using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Brand;
using Viralt.DTO.Team;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="ITeamService"/>
public class TeamService : ITeamService
{
    public const string MSG_MEMBER_NOT_FOUND = "Membro não encontrado";

    private readonly ITeamMemberRepository<TeamMember> _memberRepository;
    private readonly IBrandWritePermissionRepository<BrandWritePermission> _permissionRepository;
    private readonly ITeamInviteRepository<TeamInvite> _inviteRepository;
    private readonly IBrandRepository<Brand> _brandRepository;
    private readonly IImageAppService _imageAppService;
    private readonly IPlanService _planService;
    private readonly TimeProvider _timeProvider;

    public TeamService(
        ITeamMemberRepository<TeamMember> memberRepository,
        IBrandWritePermissionRepository<BrandWritePermission> permissionRepository,
        ITeamInviteRepository<TeamInvite> inviteRepository,
        IBrandRepository<Brand> brandRepository,
        IImageAppService imageAppService,
        IPlanService planService,
        TimeProvider timeProvider = null)
    {
        _memberRepository = memberRepository;
        _permissionRepository = permissionRepository;
        _inviteRepository = inviteRepository;
        _brandRepository = brandRepository;
        _imageAppService = imageAppService;
        _planService = planService ?? throw new ArgumentNullException(nameof(planService));
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public TeamInfo GetTeam(long ownerUserId)
    {
        var now = Now();
        var members = _memberRepository.ListByOwner(ownerUserId);
        var permissions = _permissionRepository.ListByOwner(ownerUserId)
            .GroupBy(p => p.MemberUserId)
            .ToDictionary(g => g.Key, g => (IList<long>)g.Select(p => p.BrandId).OrderBy(id => id).ToList());

        return new TeamInfo
        {
            Sucesso = true,
            Members = members.Select(m => new TeamMemberInfo
            {
                UserId = m.MemberUserId,
                Name = m.Member?.Name,
                Email = m.Member?.Email,
                JoinedAt = m.CreatedAt,
                WriteBrandIds = permissions.TryGetValue(m.MemberUserId, out var ids) ? ids : new List<long>()
            }).ToList(),
            Invites = _inviteRepository.ListPendingByOwner(ownerUserId, now.Subtract(TeamInviteService.EXPIRED_LISTING_WINDOW))
                .Select(i => TeamInviteService.MapToDto(i, now))
                .ToList(),
            Brands = _brandRepository.ListByUser(ownerUserId).Select(b => new TeamBrandInfo
            {
                BrandId = b.BrandId,
                Name = b.Name,
                LogoImageUrl = ResolveImageUrl(b.LogoImage)
            }).ToList(),
            // Feature 017: no member limit on paid plans; the free plan has no team.
            MaxMembers = null,
            TeamIncluded = _planService.GetEffectivePlan(ownerUserId).Team,
            Count = members.Count
        };
    }

    public MembershipListResult ListMemberships(long userId)
    {
        var permissions = _permissionRepository.ListByMember(userId).Select(p => p.BrandId).ToHashSet();
        var memberships = _memberRepository.ListByMember(userId);

        return new MembershipListResult
        {
            Sucesso = true,
            Teams = memberships.Select(m => (Member: m, Plan: _planService.GetEffectivePlan(m.OwnerUserId))).Select(x => new MembershipInfo
            {
                OwnerUserId = x.Member.OwnerUserId,
                OwnerName = TeamInviteService.OwnerName(x.Member.Owner),
                JoinedAt = x.Member.CreatedAt,
                OwnerPlan = x.Plan.Key,
                Suspended = !x.Plan.Team,
                // Only the brands of this owner (a permission is worth nothing outside its team).
                WriteBrandIds = _brandRepository.ListByUser(x.Member.OwnerUserId)
                    .Select(b => b.BrandId)
                    .Where(permissions.Contains)
                    .OrderBy(id => id)
                    .ToList()
            }).ToList()
        };
    }

    public TeamMemberInfo SetPermissions(long ownerUserId, long memberUserId, IEnumerable<long> writeBrandIds)
    {
        var member = _memberRepository.Get(ownerUserId, memberUserId)
            ?? throw new NotFoundException(MSG_MEMBER_NOT_FOUND, TeamCodes.MEMBER_NOT_FOUND);

        var wanted = (writeBrandIds ?? Enumerable.Empty<long>()).Distinct().ToList();
        var ownBrands = _brandRepository.ListByUser(ownerUserId).Select(b => b.BrandId).ToHashSet();
        // All or nothing: one brand of another owner (or missing) refuses the whole list.
        if (wanted.Any(id => !ownBrands.Contains(id)))
            throw new NotFoundException(BrandService.MSG_BRAND_NOT_FOUND, BrandCodes.BRAND_NOT_FOUND);

        var saved = _permissionRepository.Replace(ownerUserId, memberUserId, wanted, Now());
        return new TeamMemberInfo
        {
            UserId = member.MemberUserId,
            Name = member.Member?.Name,
            Email = member.Member?.Email,
            JoinedAt = member.CreatedAt,
            WriteBrandIds = saved.Select(p => p.BrandId).OrderBy(id => id).ToList()
        };
    }

    public void RemoveMember(long ownerUserId, long memberUserId)
    {
        if (!_memberRepository.Remove(ownerUserId, memberUserId))
            throw new NotFoundException(MSG_MEMBER_NOT_FOUND, TeamCodes.MEMBER_NOT_FOUND);
    }

    public void Leave(long userId, long ownerUserId)
    {
        if (!_memberRepository.Remove(ownerUserId, userId))
            throw new NotFoundException(MSG_MEMBER_NOT_FOUND, TeamCodes.MEMBER_NOT_FOUND);
    }

    private string ResolveImageUrl(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || _imageAppService == null)
            return null;
        var url = _imageAppService.GetImageUrl(value);
        return string.IsNullOrEmpty(url) ? null : url;
    }

    private DateTime Now() => DbClock.UtcNow(_timeProvider);
}
