using Viralt.DTO.Team;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Team of the current user and the teams it belongs to (feature 016, contracts/api-team.md).</summary>
public interface ITeamService
{
    /// <summary>Members (with <c>writeBrandIds</c>), pending invites, brands and limits of the owner's team.</summary>
    TeamInfo GetTeam(long ownerUserId);

    /// <summary>Teams <paramref name="userId"/> belongs to.</summary>
    MembershipListResult ListMemberships(long userId);

    /// <summary>
    /// Replaces the brands <paramref name="memberUserId"/> can write (empty = read only). Not a member →
    /// <c>MEMBER_NOT_FOUND</c>; a brand that is not of the owner → <c>BRAND_NOT_FOUND</c> (nothing changes).
    /// </summary>
    TeamMemberInfo SetPermissions(long ownerUserId, long memberUserId, IEnumerable<long> writeBrandIds);

    /// <summary>Removes a member and its permissions on the owner's brands; not a member → <c>MEMBER_NOT_FOUND</c>.</summary>
    void RemoveMember(long ownerUserId, long memberUserId);

    /// <summary>The member leaves the team of <paramref name="ownerUserId"/>; not a member → <c>MEMBER_NOT_FOUND</c>.</summary>
    void Leave(long userId, long ownerUserId);
}
