namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Write permissions of team members per brand (<c>brand_write_permissions</c>, feature 016).</summary>
public interface IBrandWritePermissionRepository<TModel> where TModel : class
{
    /// <summary>Permissions of <paramref name="memberUserId"/> on the brands of <paramref name="ownerUserId"/>.</summary>
    IList<TModel> ListByMemberAndOwner(long memberUserId, long ownerUserId);

    /// <summary>Every permission on the brands of <paramref name="ownerUserId"/>.</summary>
    IList<TModel> ListByOwner(long ownerUserId);

    /// <summary>Every permission of <paramref name="memberUserId"/>, any owner.</summary>
    IList<TModel> ListByMember(long memberUserId);

    bool Exists(long brandId, long memberUserId);

    /// <summary>
    /// Replaces the permissions of the member on the brands of the owner with <paramref name="brandIds"/>
    /// (the caller checks that they belong to the owner). Returns the resulting list.
    /// </summary>
    IList<TModel> Replace(long ownerUserId, long memberUserId, IEnumerable<long> brandIds, DateTime now);

    /// <summary>Removes every permission on the brand (brand deleted).</summary>
    void DeleteByBrand(long brandId);

    /// <summary>Removes the permissions of the member on the brands of the owner.</summary>
    void DeleteByMember(long ownerUserId, long memberUserId);
}
