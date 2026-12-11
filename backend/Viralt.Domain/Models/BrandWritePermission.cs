namespace Viralt.Domain.Models;

/// <summary>
/// Write permission of a team member on one brand of the owner (table <c>brand_write_permissions</c>,
/// feature 016). Valid only while the member still belongs to the team of the brand owner.
/// </summary>
public class BrandWritePermission
{
    public long BrandWritePermissionId { get; set; }
    public long BrandId { get; set; }
    public long MemberUserId { get; set; }
    public DateTime GrantedAt { get; set; }
}
