using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.DTO.Settings;
using Viralt.DTO.Team;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T017 (feature 016, US1, contracts/api-team.md) — <see cref="Viralt.Domain.Services.TeamService"/>: the owner's
/// team (members with the brands each writes, pending + recently expired invites, own brands with logo URL,
/// <c>count</c>/<c>maxMembers</c>), memberships of the user (write brands only of that owner), removing a
/// member (with its permissions) and leaving (404 <c>MEMBER_NOT_FOUND</c>). <c>SetPermissions</c> is out of
/// scope (US3). Real service over <see cref="TeamFixture"/>.
/// </summary>
public class TeamServiceTests
{
    private const long Owner = 1;
    private const long Ana = 2;
    private const long Bruno = 3;
    private const long OtherOwner = 4;

    private readonly TeamFixture _f = new();

    public TeamServiceTests()
    {
        _f.AddUser(Owner, "dono@example.com", "Dona Marta");
        _f.AddUser(Ana, "ana@example.com", "Ana");
        _f.AddUser(Bruno, "bruno@example.com", "Bruno");
        _f.AddUser(OtherOwner, "outro@example.com", null);
        _f.AddBrand(10, Owner, "Marca A", "campaigns/1/a.png");
        _f.AddBrand(11, Owner, "Marca B");
        _f.AddBrand(20, OtherOwner, "Alheia");
    }

    [Fact]
    public void GetTeam_ShouldListMembersWithWriteBrands_BrandsAndLimits()
    {
        _f.AddMember(Owner, Ana, 11, 10);
        _f.AddMember(Owner, Bruno);
        _f.AddMember(OtherOwner, Ana, 20);

        var team = _f.TeamService().GetTeam(Owner);

        Assert.True(team.Sucesso);
        Assert.Equal(2, team.Count);
        Assert.Null(team.MaxMembers); // feature 017: no member limit on paid plans
        Assert.True(team.TeamIncluded);
        var ana = team.Members.Single(m => m.UserId == Ana);
        Assert.Equal("Ana", ana.Name);
        Assert.Equal("ana@example.com", ana.Email);
        Assert.Equal(new long[] { 10, 11 }, ana.WriteBrandIds); // sorted, no brand of another owner
        Assert.Empty(team.Members.Single(m => m.UserId == Bruno).WriteBrandIds);
        Assert.Equal(new long[] { 10, 11 }, team.Brands.Select(b => b.BrandId));
        Assert.Equal("https://cdn.viralt.test/campaigns/1/a.png", team.Brands[0].LogoImageUrl);
        Assert.Null(team.Brands[1].LogoImageUrl);
    }

    [Fact]
    public void GetTeam_ShouldListPendingInvites_AndExpiredOnesForThirtyDays_ButNotRevoked()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "nova@example.com");
        _f.AddInvite(Owner, TeamInviteKind.Link, expiresAt: _f.Now.AddDays(-2));
        _f.AddInvite(Owner, TeamInviteKind.Link, expiresAt: _f.Now.AddDays(-40));
        _f.AddInvite(Owner, TeamInviteKind.Link, configure: i => i.Status = (int)TeamInviteStatus.Revoked);
        _f.AddInvite(OtherOwner, TeamInviteKind.Link);

        var team = _f.TeamService().GetTeam(Owner);

        Assert.Equal(2, team.Invites.Count);
        Assert.Contains(team.Invites, i => i.Kind == TeamInvite.KIND_EMAIL && i.Status == TeamInvite.STATUS_PENDING && i.Email == "nova@example.com");
        Assert.Contains(team.Invites, i => i.Kind == TeamInvite.KIND_LINK && i.Status == TeamInvite.STATUS_EXPIRED);
        Assert.All(team.Invites, i => Assert.StartsWith("vrt_inv_", i.TokenPrefix));
    }

    [Fact]
    public void GetTeam_OfAnAccountWithoutTeam_ShouldBeEmpty()
    {

        var team = _f.TeamService().GetTeam(Bruno);

        Assert.Equal(0, team.Count);
        Assert.Empty(team.Members);
        Assert.Empty(team.Invites);
        Assert.Empty(team.Brands);
        Assert.Null(team.MaxMembers);
    }

    [Fact]
    public void ListMemberships_ShouldListTheTeamsWithTheWriteBrandsOfEachOwner()
    {
        _f.AddMember(Owner, Ana, 10);
        _f.AddMember(OtherOwner, Ana);
        // A permission on a brand of an owner whose team Ana left/never joined must not leak into another team.
        _f.Permissions.Add(new BrandWritePermission { BrandId = 20, MemberUserId = Ana });

        var result = _f.TeamService().ListMemberships(Ana);

        Assert.True(result.Sucesso);
        Assert.Equal(2, result.Teams.Count);
        var owner = result.Teams.Single(t => t.OwnerUserId == Owner);
        Assert.Equal("Dona Marta", owner.OwnerName);
        Assert.Equal(new long[] { 10 }, owner.WriteBrandIds);
        var other = result.Teams.Single(t => t.OwnerUserId == OtherOwner);
        Assert.Equal("outro@example.com", other.OwnerName); // no name → e-mail
        Assert.Equal(new long[] { 20 }, other.WriteBrandIds);
    }

    [Fact]
    public void ListMemberships_ShouldBeEmpty_ForAUserWithoutTeams()
    {
        Assert.Empty(_f.TeamService().ListMemberships(Bruno).Teams);
    }

    [Fact]
    public void RemoveMember_ShouldRemoveTheMemberAndItsPermissionsOnTheOwnerBrands()
    {
        _f.AddMember(Owner, Ana, 10, 11);
        _f.AddMember(OtherOwner, Ana, 20);

        _f.TeamService().RemoveMember(Owner, Ana);

        Assert.DoesNotContain(_f.Members, m => m.OwnerUserId == Owner && m.MemberUserId == Ana);
        Assert.Contains(_f.Members, m => m.OwnerUserId == OtherOwner && m.MemberUserId == Ana);
        Assert.Equal(new long[] { 20 }, _f.Permissions.Where(p => p.MemberUserId == Ana).Select(p => p.BrandId));
        _f.MemberRepository.Verify(r => r.Remove(Owner, Ana), Moq.Times.Once);
    }

    [Fact]
    public void RemoveMember_ShouldAnswer404_WhenNotAMember()
    {
        _f.AddMember(OtherOwner, Ana);

        var ex = Assert.Throws<NotFoundException>(() => _f.TeamService().RemoveMember(Owner, Ana));

        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND, ex.Code);
        Assert.Single(_f.Members);
    }

    [Fact]
    public void Leave_ShouldRemoveTheMembership()
    {
        _f.AddMember(Owner, Ana, 10);

        _f.TeamService().Leave(Ana, Owner);

        Assert.Empty(_f.Members);
        Assert.Empty(_f.Permissions);
    }

    [Fact]
    public void Leave_ShouldAnswer404_ForATeamTheUserIsNotIn()
    {
        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND,
            Assert.Throws<NotFoundException>(() => _f.TeamService().Leave(Ana, Owner)).Code);
    }
}
