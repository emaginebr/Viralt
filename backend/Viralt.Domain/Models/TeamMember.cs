namespace Viralt.Domain.Models;

/// <summary>
/// Membership of a user in the (implicit) team of another user (table <c>team_members</c>, feature 016,
/// research R1). Every member reads every brand of the owner; writing needs a
/// <see cref="BrandWritePermission"/> as well.
/// </summary>
public class TeamMember
{
    public long TeamMemberId { get; set; }
    /// <summary>Owner of the team (the brands belong to this user).</summary>
    public long OwnerUserId { get; set; }
    public long MemberUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>Invite used to join (null when the invite was deleted).</summary>
    public long? InviteId { get; set; }

    public virtual User Owner { get; set; }
    public virtual User Member { get; set; }
}
