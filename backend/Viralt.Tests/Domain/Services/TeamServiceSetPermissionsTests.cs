using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.DTO.Team;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T032 (feature 016, US3, contracts/api-team.md) — <see cref="TeamService.SetPermissions"/>: replaces the
/// list (never merges), empty list = read only, 404 <c>MEMBER_NOT_FOUND</c> for a non-member, 404
/// <c>BRAND_NOT_FOUND</c> (nothing changes) when a brand is missing or of another owner, and the new list
/// is what the real <see cref="AccessService"/> sees on the next check (immediate effect).
/// </summary>
public class TeamServiceSetPermissionsTests
{
    private const long Owner = 1;
    private const long Ana = 2;
    private const long Stranger = 3;
    private const long OtherOwner = 4;
    private const long BrandA = 10;
    private const long BrandB = 11;
    private const long ForeignBrand = 20;

    private readonly TeamFixture _f = new();

    public TeamServiceSetPermissionsTests()
    {
        _f.AddUser(Owner, "dono@example.com", "Dona");
        _f.AddUser(Ana, "ana@example.com", "Ana");
        _f.AddUser(Stranger, "x@example.com", "X");
        _f.AddUser(OtherOwner, "outro@example.com", "Outro");
        _f.AddBrand(BrandA, Owner, "Marca A");
        _f.AddBrand(BrandB, Owner, "Marca B");
        _f.AddBrand(ForeignBrand, OtherOwner, "Alheia");
        _f.BrandRepository.Setup(r => r.GetById(It.IsAny<long>()))
            .Returns((long id) => _f.Brands.FirstOrDefault(b => b.BrandId == id));
    }

    private AccessService Access() => new(_f.BrandRepository.Object, Mock.Of<ICampaignRepository<Campaign>>(),
        _f.MemberRepository.Object, _f.PermissionRepository.Object, _f.UserRepository.Object);

    [Fact]
    public void SetPermissions_ShouldGrantWrite_AndTakeEffectImmediately()
    {
        _f.AddMember(Owner, Ana);
        Assert.Equal(BrandRole.Reader, Access().GetBrandRole(BrandA, Ana));

        var member = _f.TeamService().SetPermissions(Owner, Ana, new long[] { BrandA });

        Assert.Equal(new long[] { BrandA }, member.WriteBrandIds);
        Assert.Equal(Ana, member.UserId);
        Assert.Equal(BrandRole.Writer, Access().GetBrandRole(BrandA, Ana));
        Assert.Equal(BrandRole.Reader, Access().GetBrandRole(BrandB, Ana));
    }

    [Fact]
    public void SetPermissions_ShouldReplaceTheList_NotMerge()
    {
        _f.AddMember(Owner, Ana, BrandA);

        var member = _f.TeamService().SetPermissions(Owner, Ana, new long[] { BrandB });

        Assert.Equal(new long[] { BrandB }, member.WriteBrandIds);
        Assert.DoesNotContain(_f.Permissions, p => p.MemberUserId == Ana && p.BrandId == BrandA);
        Assert.Equal(BrandRole.Reader, Access().GetBrandRole(BrandA, Ana));
        Assert.Equal(BrandRole.Writer, Access().GetBrandRole(BrandB, Ana));
    }

    [Fact]
    public void SetPermissions_ShouldMakeMemberReadOnly_WhenListIsEmpty()
    {
        _f.AddMember(Owner, Ana, BrandA, BrandB);

        var member = _f.TeamService().SetPermissions(Owner, Ana, Array.Empty<long>());

        Assert.Empty(member.WriteBrandIds);
        Assert.Equal(BrandRole.Reader, Access().GetBrandRole(BrandA, Ana));
    }

    [Fact]
    public void SetPermissions_ShouldIgnoreDuplicates()
    {
        _f.AddMember(Owner, Ana);

        var member = _f.TeamService().SetPermissions(Owner, Ana, new long[] { BrandA, BrandA });

        Assert.Equal(new long[] { BrandA }, member.WriteBrandIds);
    }

    [Fact]
    public void SetPermissions_ShouldNotTouchPermissionsOnOtherTeams()
    {
        _f.AddMember(Owner, Ana, BrandA);
        _f.AddMember(OtherOwner, Ana, ForeignBrand);

        _f.TeamService().SetPermissions(Owner, Ana, Array.Empty<long>());

        Assert.Contains(_f.Permissions, p => p.MemberUserId == Ana && p.BrandId == ForeignBrand);
    }

    [Fact]
    public void SetPermissions_ShouldThrowMemberNotFound_WhenUserIsNotMember()
    {
        var ex = Assert.Throws<NotFoundException>(() => _f.TeamService().SetPermissions(Owner, Stranger, new long[] { BrandA }));

        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND, ex.Code);
        _f.PermissionRepository.Verify(r => r.Replace(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<IEnumerable<long>>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Theory]
    [InlineData(ForeignBrand)]
    [InlineData(999L)]
    public void SetPermissions_ShouldThrowBrandNotFound_AndChangeNothing_WhenBrandIsNotOfTheOwner(long brandId)
    {
        _f.AddMember(Owner, Ana, BrandA);

        var ex = Assert.Throws<NotFoundException>(() => _f.TeamService().SetPermissions(Owner, Ana, new[] { BrandB, brandId }));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
        Assert.Single(_f.Permissions, p => p.MemberUserId == Ana);
        Assert.Contains(_f.Permissions, p => p.MemberUserId == Ana && p.BrandId == BrandA);
    }

    [Fact]
    public void SetPermissions_ShouldThrowMemberNotFound_WhenAWriterTriesToManageTheOwnerTeam()
    {
        // A writer of the owner team has no team of its own: the call is scoped to the caller as owner.
        _f.AddMember(Owner, Ana, BrandA);
        _f.AddMember(Owner, Stranger);

        var ex = Assert.Throws<NotFoundException>(() => _f.TeamService().SetPermissions(Ana, Stranger, new long[] { BrandA }));

        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND, ex.Code);
        Assert.DoesNotContain(_f.Permissions, p => p.MemberUserId == Stranger);
    }

    [Fact]
    public void RemoveMember_ShouldRevokeAccessImmediately()
    {
        _f.AddMember(Owner, Ana, BrandA);
        Assert.Equal(BrandRole.Writer, Access().GetBrandRole(BrandA, Ana));

        _f.TeamService().RemoveMember(Owner, Ana);

        Assert.Equal(BrandRole.None, Access().GetBrandRole(BrandA, Ana));
        Assert.DoesNotContain(_f.Permissions, p => p.MemberUserId == Ana);
    }

    [Fact]
    public void RemoveMember_ShouldThrowMemberNotFound_WhenAWriterTriesToRemoveAnotherMember()
    {
        _f.AddMember(Owner, Ana, BrandA);
        _f.AddMember(Owner, Stranger);

        var ex = Assert.Throws<NotFoundException>(() => _f.TeamService().RemoveMember(Ana, Stranger));

        Assert.Equal(TeamCodes.MEMBER_NOT_FOUND, ex.Code);
        Assert.Contains(_f.Members, m => m.OwnerUserId == Owner && m.MemberUserId == Stranger);
    }
}
