using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class BrandWritePermissionRepository : IBrandWritePermissionRepository<BrandWritePermission>
{
    private readonly ViraltContext _context;

    public BrandWritePermissionRepository(ViraltContext context)
    {
        _context = context;
    }

    private IQueryable<long> OwnerBrandIds(long ownerUserId) =>
        _context.Brands.Where(b => b.UserId == ownerUserId).Select(b => b.BrandId);

    public IList<BrandWritePermission> ListByMemberAndOwner(long memberUserId, long ownerUserId)
    {
        var brandIds = OwnerBrandIds(ownerUserId);
        return _context.BrandWritePermissions
            .Where(p => p.MemberUserId == memberUserId && brandIds.Contains(p.BrandId))
            .OrderBy(p => p.BrandId)
            .ToList();
    }

    public IList<BrandWritePermission> ListByOwner(long ownerUserId)
    {
        var brandIds = OwnerBrandIds(ownerUserId);
        return _context.BrandWritePermissions
            .Where(p => brandIds.Contains(p.BrandId))
            .OrderBy(p => p.BrandId)
            .ToList();
    }

    public IList<BrandWritePermission> ListByMember(long memberUserId) =>
        _context.BrandWritePermissions
            .Where(p => p.MemberUserId == memberUserId)
            .OrderBy(p => p.BrandId)
            .ToList();

    public bool Exists(long brandId, long memberUserId) =>
        _context.BrandWritePermissions.Any(p => p.BrandId == brandId && p.MemberUserId == memberUserId);

    public IList<BrandWritePermission> Replace(long ownerUserId, long memberUserId, IEnumerable<long> brandIds, DateTime now)
    {
        var wanted = (brandIds ?? Enumerable.Empty<long>()).Distinct().ToHashSet();
        var current = ListByMemberAndOwner(memberUserId, ownerUserId);

        _context.BrandWritePermissions.RemoveRange(current.Where(p => !wanted.Contains(p.BrandId)));
        foreach (var brandId in wanted.Where(id => current.All(p => p.BrandId != id)))
        {
            _context.BrandWritePermissions.Add(new BrandWritePermission
            {
                BrandId = brandId,
                MemberUserId = memberUserId,
                GrantedAt = now
            });
        }
        _context.SaveChanges();
        return ListByMemberAndOwner(memberUserId, ownerUserId);
    }

    public void DeleteByBrand(long brandId)
    {
        var rows = _context.BrandWritePermissions.Where(p => p.BrandId == brandId).ToList();
        if (rows.Count == 0)
            return;
        _context.BrandWritePermissions.RemoveRange(rows);
        _context.SaveChanges();
    }

    public void DeleteByMember(long ownerUserId, long memberUserId)
    {
        var rows = ListByMemberAndOwner(memberUserId, ownerUserId);
        if (rows.Count == 0)
            return;
        _context.BrandWritePermissions.RemoveRange(rows);
        _context.SaveChanges();
    }
}
