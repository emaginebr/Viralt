using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class TeamMemberRepository : ITeamMemberRepository<TeamMember>
{
    private readonly ViraltContext _context;

    public TeamMemberRepository(ViraltContext context)
    {
        _context = context;
    }

    public IList<TeamMember> ListByOwner(long ownerUserId) =>
        _context.TeamMembers
            .Include(m => m.Member)
            .Where(m => m.OwnerUserId == ownerUserId)
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.TeamMemberId)
            .ToList();

    public IList<TeamMember> ListByMember(long memberUserId) =>
        _context.TeamMembers
            .Include(m => m.Owner)
            .Where(m => m.MemberUserId == memberUserId)
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.TeamMemberId)
            .ToList();

    public IList<long> ListOwnerIdsByMember(long memberUserId) =>
        _context.TeamMembers
            .Where(m => m.MemberUserId == memberUserId)
            .Select(m => m.OwnerUserId)
            .ToList();

    public TeamMember Get(long ownerUserId, long memberUserId) =>
        _context.TeamMembers
            .Include(m => m.Owner)
            .Include(m => m.Member)
            .FirstOrDefault(m => m.OwnerUserId == ownerUserId && m.MemberUserId == memberUserId);

    public bool Exists(long ownerUserId, long memberUserId) =>
        _context.TeamMembers.Any(m => m.OwnerUserId == ownerUserId && m.MemberUserId == memberUserId);

    public int CountByOwner(long ownerUserId) =>
        _context.TeamMembers.Count(m => m.OwnerUserId == ownerUserId);

    public TeamMember Insert(TeamMember model)
    {
        _context.TeamMembers.Add(model);
        _context.SaveChanges();
        return model;
    }

    public bool Remove(long ownerUserId, long memberUserId)
    {
        var member = _context.TeamMembers.FirstOrDefault(m => m.OwnerUserId == ownerUserId && m.MemberUserId == memberUserId);
        if (member == null)
            return false;

        var ownerBrandIds = _context.Brands.Where(b => b.UserId == ownerUserId).Select(b => b.BrandId);
        var permissions = _context.BrandWritePermissions
            .Where(p => p.MemberUserId == memberUserId && ownerBrandIds.Contains(p.BrandId))
            .ToList();

        _context.BrandWritePermissions.RemoveRange(permissions);
        _context.TeamMembers.Remove(member);
        _context.SaveChanges();
        return true;
    }
}
