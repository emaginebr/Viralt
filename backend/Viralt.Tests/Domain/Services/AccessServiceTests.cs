using Microsoft.Extensions.Caching.Memory;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Access;
using Viralt.DTO.Brand;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T006 (feature 016, data-model.md, research R1/R2/R6) — <see cref="AccessService"/>: role on a brand and
/// on a campaign (owner / writer / reader / none), a write permission without an active membership is
/// worthless, <see cref="AccessService.ReadableOwnerIds"/> (self + owners of the teams, requires confirmed
/// e-mail, computed once per request) and the error of each access level (404 none, 403
/// <c>ACCESS_WRITE_REQUIRED</c>, 403 <c>ACCESS_OWNER_REQUIRED</c>). Repositories in memory (Moq).
/// </summary>
public class AccessServiceTests : IDisposable
{
    private const long Owner = 1;
    private const long Writer = 2;      // member + permission on BrandA
    private const long Reader = 3;      // member without permission
    private const long Stranger = 4;    // no relation
    private const long ExMember = 5;    // permission on BrandA left behind, no membership
    private const long OtherOwner = 6;  // owns a team Writer also belongs to

    private const long BrandA = 10;
    private const long BrandB = 11;
    private const long OtherBrand = 20;

    private const long CampaignA = 100;
    private const long CampaignB = 101;
    private const long LegacyCampaign = 102; // no brand

    private readonly Mock<IBrandRepository<Brand>> _brands = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaigns = new();
    private readonly Mock<ITeamMemberRepository<TeamMember>> _members = new();
    private readonly Mock<IBrandWritePermissionRepository<BrandWritePermission>> _permissions = new();
    private readonly Mock<IUserRepository<User>> _users = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    private readonly List<TeamMember> _memberships = new()
    {
        new TeamMember { OwnerUserId = Owner, MemberUserId = Writer },
        new TeamMember { OwnerUserId = Owner, MemberUserId = Reader },
        new TeamMember { OwnerUserId = OtherOwner, MemberUserId = Writer }
    };

    private readonly List<BrandWritePermission> _grants = new()
    {
        new BrandWritePermission { BrandId = BrandA, MemberUserId = Writer },
        new BrandWritePermission { BrandId = BrandA, MemberUserId = ExMember }
    };

    private readonly Dictionary<long, User> _userStore = new();

    public AccessServiceTests()
    {
        var brands = new Dictionary<long, Brand>
        {
            [BrandA] = new() { BrandId = BrandA, UserId = Owner, Name = "A" },
            [BrandB] = new() { BrandId = BrandB, UserId = Owner, Name = "B" },
            [OtherBrand] = new() { BrandId = OtherBrand, UserId = OtherOwner, Name = "Outra" }
        };
        var campaigns = new Dictionary<long, Campaign>
        {
            [CampaignA] = new() { CampaignId = CampaignA, UserId = Owner, BrandId = BrandA },
            [CampaignB] = new() { CampaignId = CampaignB, UserId = Owner, BrandId = BrandB },
            [LegacyCampaign] = new() { CampaignId = LegacyCampaign, UserId = Owner, BrandId = null }
        };

        _brands.Setup(r => r.GetById(It.IsAny<long>())).Returns((long id) => brands.GetValueOrDefault(id));
        _campaigns.Setup(r => r.GetById(It.IsAny<long>())).Returns((long id) => campaigns.GetValueOrDefault(id));
        _members.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long owner, long member) => _memberships.Any(m => m.OwnerUserId == owner && m.MemberUserId == member));
        _members.Setup(r => r.ListOwnerIdsByMember(It.IsAny<long>()))
            .Returns((long member) => _memberships.Where(m => m.MemberUserId == member).Select(m => m.OwnerUserId).ToList());
        _permissions.Setup(r => r.Exists(It.IsAny<long>(), It.IsAny<long>()))
            .Returns((long brandId, long member) => _grants.Any(g => g.BrandId == brandId && g.MemberUserId == member));

        foreach (var id in new[] { Owner, Writer, Reader, Stranger, ExMember, OtherOwner })
            _userStore[id] = new User { UserId = id, Email = $"u{id}@viralt.test", EmailConfirmedAt = new DateTime(2026, 1, 1) };
        _users.Setup(r => r.GetByIdAsync(It.IsAny<long>())).ReturnsAsync((long id) => _userStore.GetValueOrDefault(id));
    }

    public void Dispose() => _cache.Dispose();

    private AccessService Sut() =>
        new(_brands.Object, _campaigns.Object, _members.Object, _permissions.Object, _users.Object, _cache);

    // ---------- roles ----------

    [Theory]
    [InlineData(Owner, BrandRole.Owner)]
    [InlineData(Writer, BrandRole.Writer)]
    [InlineData(Reader, BrandRole.Reader)]
    [InlineData(Stranger, BrandRole.None)]
    [InlineData(ExMember, BrandRole.None)]
    [InlineData(OtherOwner, BrandRole.None)]
    public void GetBrandRole_ShouldFollowMembershipAndPermission(long userId, BrandRole expected)
    {
        Assert.Equal(expected, Sut().GetBrandRole(BrandA, userId));
    }

    [Fact]
    public void GetBrandRole_ShouldBeReader_OnABrandOfTheTeamWithoutPermission()
    {
        Assert.Equal(BrandRole.Reader, Sut().GetBrandRole(BrandB, Writer));
    }

    [Fact]
    public void GetBrandRole_ShouldBeNone_ForUnknownBrandOrInvalidUser()
    {
        var sut = Sut();

        Assert.Equal(BrandRole.None, sut.GetBrandRole(999, Owner));
        Assert.Equal(BrandRole.None, sut.GetBrandRole(BrandA, 0));
        Assert.Equal(BrandRole.None, sut.GetBrandRole((Brand)null, Owner));
    }

    [Fact]
    public void GetBrandRole_PermissionWithoutMembership_ShouldBeWorthless_AfterTheMemberIsRemoved()
    {
        var sut = Sut();
        Assert.Equal(BrandRole.Writer, sut.GetBrandRole(BrandA, Writer));

        _memberships.RemoveAll(m => m.OwnerUserId == Owner && m.MemberUserId == Writer);

        Assert.Equal(BrandRole.None, sut.GetBrandRole(BrandA, Writer));
    }

    [Theory]
    [InlineData(CampaignA, Owner, BrandRole.Owner)]
    [InlineData(CampaignA, Writer, BrandRole.Writer)]
    [InlineData(CampaignA, Reader, BrandRole.Reader)]
    [InlineData(CampaignA, Stranger, BrandRole.None)]
    [InlineData(CampaignA, ExMember, BrandRole.None)]
    [InlineData(CampaignB, Writer, BrandRole.Reader)]
    [InlineData(LegacyCampaign, Owner, BrandRole.Owner)]
    [InlineData(LegacyCampaign, Writer, BrandRole.Reader)]
    [InlineData(LegacyCampaign, Stranger, BrandRole.None)]
    public void GetCampaignRole_ShouldUseTheCampaignOwnerAndBrand(long campaignId, long userId, BrandRole expected)
    {
        var campaign = _campaigns.Object.GetById(campaignId);

        Assert.Equal(expected, Sut().GetCampaignRole(campaign, userId));
    }

    [Fact]
    public void GetCampaignRole_ShouldBeNone_ForNullCampaign()
    {
        Assert.Equal(BrandRole.None, Sut().GetCampaignRole(null, Owner));
    }

    // ---------- requirements / codes ----------

    public static IEnumerable<object[]> AllowedCases() => new[]
    {
        new object[] { Owner, AccessLevel.Read }, new object[] { Owner, AccessLevel.Write },
        new object[] { Owner, AccessLevel.PersonalData }, new object[] { Owner, AccessLevel.Owner },
        new object[] { Writer, AccessLevel.Read }, new object[] { Writer, AccessLevel.Write },
        new object[] { Writer, AccessLevel.PersonalData },
        new object[] { Reader, AccessLevel.Read }
    };

    [Theory]
    [MemberData(nameof(AllowedCases))]
    public void RequireBrand_ShouldReturnTheBrand_WhenTheLevelIsAllowed(long userId, AccessLevel level)
    {
        var brand = Sut().RequireBrand(BrandA, userId, level);

        Assert.Equal(BrandA, brand.BrandId);
    }

    [Theory]
    [InlineData(Reader, AccessLevel.Write)]
    [InlineData(Reader, AccessLevel.PersonalData)]
    public void RequireBrand_ShouldAnswer403WriteRequired_ForAReader(long userId, AccessLevel level)
    {
        var ex = Assert.Throws<ForbiddenException>(() => Sut().RequireBrand(BrandA, userId, level));

        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED, ex.Code);
        Assert.Equal(AccessService.MSG_WRITE_REQUIRED, ex.Message);
    }

    [Theory]
    [InlineData(Writer)]
    [InlineData(Reader)]
    public void RequireBrand_ShouldAnswer403OwnerRequired_ForAMemberOnOwnerOnlyActions(long userId)
    {
        var ex = Assert.Throws<ForbiddenException>(() => Sut().RequireBrand(BrandA, userId, AccessLevel.Owner));

        Assert.Equal(AccessCodes.ACCESS_OWNER_REQUIRED, ex.Code);
    }

    [Theory]
    [InlineData(Stranger, AccessLevel.Read)]
    [InlineData(Stranger, AccessLevel.Owner)]
    [InlineData(ExMember, AccessLevel.Write)]
    public void RequireBrand_ShouldAnswer404BrandNotFound_WithoutAccess(long userId, AccessLevel level)
    {
        var ex = Assert.Throws<NotFoundException>(() => Sut().RequireBrand(BrandA, userId, level));

        Assert.Equal(BrandCodes.BRAND_NOT_FOUND, ex.Code);
    }

    [Fact]
    public void RequireBrand_ShouldAnswer404_ForAnUnknownBrand()
    {
        Assert.Throws<NotFoundException>(() => Sut().RequireBrand(999, Owner, AccessLevel.Read));
    }

    [Fact]
    public void RequireCampaign_ShouldApplyTheSameMatrix()
    {
        var sut = Sut();

        Assert.Equal(CampaignA, sut.RequireCampaign(CampaignA, Writer, AccessLevel.Write).CampaignId);
        Assert.Equal(CampaignB, sut.RequireCampaign(CampaignB, Writer, AccessLevel.Read).CampaignId);
        Assert.Equal(AccessCodes.ACCESS_WRITE_REQUIRED,
            Assert.Throws<ForbiddenException>(() => sut.RequireCampaign(CampaignB, Writer, AccessLevel.Write)).Code);
        Assert.Equal(AccessCodes.ACCESS_OWNER_REQUIRED,
            Assert.Throws<ForbiddenException>(() => sut.RequireCampaign(CampaignA, Writer, AccessLevel.Owner)).Code);
        var notFound = Assert.Throws<NotFoundException>(() => sut.RequireCampaign(CampaignA, Stranger, AccessLevel.Read));
        Assert.Equal(AccessService.MSG_CAMPAIGN_NOT_FOUND, notFound.Message);
        Assert.Throws<NotFoundException>(() => sut.RequireCampaign(999, Owner, AccessLevel.Read));
    }

    [Fact]
    public void Require_ShouldUseTheNotFoundFactory_OnlyForNone()
    {
        var sut = Sut();
        var custom = new NotFoundException("x", "CUSTOM");

        Assert.Same(custom, Assert.Throws<NotFoundException>(() => sut.Require(BrandRole.None, AccessLevel.Read, () => custom)));
        Assert.Throws<NotFoundException>(() => sut.Require(BrandRole.None, AccessLevel.Read, null));
        sut.Require(BrandRole.Reader, AccessLevel.Read, () => custom);
    }

    // ---------- ReadableOwnerIds ----------

    [Fact]
    public void ReadableOwnerIds_ShouldBeSelfPlusTheOwnersOfTheTeams()
    {
        var sut = Sut();

        Assert.Equal(new[] { Writer, Owner, OtherOwner }, sut.ReadableOwnerIds(Writer));
        Assert.Equal(new[] { Reader, Owner }, sut.ReadableOwnerIds(Reader));
        Assert.Equal(new[] { Owner }, sut.ReadableOwnerIds(Owner));
        Assert.Equal(new[] { ExMember }, sut.ReadableOwnerIds(ExMember));
    }

    [Fact]
    public void ReadableOwnerIds_ShouldIgnoreDuplicatesAndSelf()
    {
        _memberships.Add(new TeamMember { OwnerUserId = Owner, MemberUserId = Writer });
        _memberships.Add(new TeamMember { OwnerUserId = Writer, MemberUserId = Writer });

        Assert.Equal(new[] { Writer, Owner, OtherOwner }, Sut().ReadableOwnerIds(Writer));
    }

    [Fact]
    public void ReadableOwnerIds_ShouldBeComputedOncePerInstance()
    {
        var sut = Sut();

        sut.ReadableOwnerIds(Writer);
        sut.ReadableOwnerIds(Writer);

        _members.Verify(r => r.ListOwnerIdsByMember(Writer), Times.Once);
    }

    [Fact]
    public void ReadableOwnerIds_ShouldRefuseEmailNotConfirmed()
    {
        _userStore[Reader].EmailConfirmedAt = null;

        var ex = Assert.Throws<ForbiddenException>(() => Sut().ReadableOwnerIds(Reader));

        Assert.Equal(AccessCodes.EMAIL_NOT_CONFIRMED, ex.Code);
        _members.Verify(r => r.ListOwnerIdsByMember(It.IsAny<long>()), Times.Never);
    }

    // ---------- e-mail confirmed (cache) ----------

    [Fact]
    public async Task IsEmailConfirmedAsync_ShouldReadTheDatabase_AndCacheTheAnswer()
    {
        _userStore[Reader].EmailConfirmedAt = null;
        var sut = Sut();

        Assert.False(await sut.IsEmailConfirmedAsync(Reader));
        _userStore[Reader].EmailConfirmedAt = new DateTime(2026, 12, 1);
        Assert.False(await sut.IsEmailConfirmedAsync(Reader)); // cached for 30 s

        EmailConfirmedCache.Invalidate(_cache, Reader);
        Assert.True(await sut.IsEmailConfirmedAsync(Reader));
        _users.Verify(r => r.GetByIdAsync(Reader), Times.Exactly(2));
    }

    [Fact]
    public async Task IsEmailConfirmedAsync_ShouldBeFalse_ForAnUnknownUser()
    {
        Assert.False(await Sut().IsEmailConfirmedAsync(999));
    }

    [Fact]
    public void EnsureEmailConfirmed_ShouldThrowEmailNotConfirmed()
    {
        _userStore[Stranger].EmailConfirmedAt = null;
        var sut = Sut();

        var ex = Assert.Throws<ForbiddenException>(() => sut.EnsureEmailConfirmed(Stranger));

        Assert.Equal(AccessCodes.EMAIL_NOT_CONFIRMED, ex.Code);
        sut.EnsureEmailConfirmed(Owner);
    }

    // ---------- AccessInfo ----------

    [Theory]
    [InlineData(BrandRole.Owner, AccessRoles.OWNER, true, true)]
    [InlineData(BrandRole.Writer, AccessRoles.WRITER, true, true)]
    [InlineData(BrandRole.Reader, AccessRoles.READER, false, false)]
    public void ToAccessInfo_ShouldDescribeTheRole(BrandRole role, string name, bool canWrite, bool canViewPersonalData)
    {
        var info = Sut().ToAccessInfo(role);

        Assert.Equal(name, info.Role);
        Assert.Equal(canWrite, info.CanWrite);
        Assert.Equal(canViewPersonalData, info.CanViewPersonalData);
    }

    [Fact]
    public void ToAccessInfo_ShouldBeNull_ForNone()
    {
        Assert.Null(Sut().ToAccessInfo(BrandRole.None));
    }
}
