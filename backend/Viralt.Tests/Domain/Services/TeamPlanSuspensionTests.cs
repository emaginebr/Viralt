using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Services;
using Viralt.DTO.Access;
using Viralt.DTO.Billing;
using Viralt.DTO.Campaign;
using Viralt.Tests.Helpers;
using static Viralt.Tests.Helpers.AccessMatrixWorld;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T015 (feature 017, FR-014, research R5) — suspension of the members of an owner whose effective plan has
/// no team (free plan): the membership and the write permissions are kept but give no access (404, as for a
/// stranger; GraphQL admin does not list the owner) and come back as soon as the owner pays. The owner itself
/// and the other teams of the member are not affected. <see cref="AccessService"/> over
/// <see cref="AccessMatrixWorld"/>; <see cref="TeamService"/> over <see cref="TeamFixture"/>.
/// </summary>
public class TeamPlanSuspensionTests
{
    private readonly AccessMatrixWorld _w = new();

    [Fact]
    public void Members_ShouldLoseAccess_WhenTheOwnerIsOnTheFreePlan()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        var access = _w.Access();

        Assert.Equal(BrandRole.None, access.GetCampaignRole(_w.CampaignRepository.Object.GetById(CampaignA), Writer));
        Assert.Equal(BrandRole.None, access.GetCampaignRole(_w.CampaignRepository.Object.GetById(CampaignA), Reader));
        Assert.Throws<NotFoundException>(() => access.RequireCampaign(CampaignA, Reader, AccessLevel.Read));
        Assert.Throws<NotFoundException>(() => access.RequireBrand(BrandA, Writer, AccessLevel.Write));
        Assert.Throws<NotFoundException>(() => _w.CampaignService().Insert(new CampaignInfo { BrandId = BrandA, Title = "X", Slug = "x" }, Writer));
        Assert.Empty(_w.InsertedCampaigns);
    }

    [Fact]
    public void ReadableOwnerIds_ShouldDropOnlyTheSuspendedTeams()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        _w.Plans[OtherOwner] = PlanCatalog.Basic;

        var owners = _w.Access().ReadableOwnerIds(Writer);

        Assert.Contains(Writer, owners);
        Assert.Contains(OtherOwner, owners);
        Assert.DoesNotContain(Owner, owners);
    }

    [Fact]
    public void OtherTeamsOfTheMember_ShouldStayActive()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        _w.Plans[OtherOwner] = PlanCatalog.Business;

        Assert.Equal(BrandRole.Writer, _w.Access().GetCampaignRole(_w.CampaignRepository.Object.GetById(ForeignCampaign), Writer));
    }

    [Fact]
    public void TheOwner_ShouldKeepFullAccess_OnTheFreePlan()
    {
        _w.Plans[Owner] = PlanCatalog.Free;

        Assert.Equal(BrandRole.Owner, _w.Access().GetCampaignRole(_w.CampaignRepository.Object.GetById(CampaignA), Owner));
        Assert.Contains(Owner, _w.Access().ReadableOwnerIds(Owner));
    }

    [Fact]
    public void Members_ShouldGetTheirRolesBack_AfterTheOwnerUpgrades_WithoutTouchingTheMemberships()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        Assert.Equal(BrandRole.None, _w.Access().GetBrandRole(BrandA, Writer));

        _w.Plans[Owner] = PlanCatalog.Basic;
        var access = _w.Access();

        Assert.Equal(BrandRole.Writer, access.GetBrandRole(BrandA, Writer));
        Assert.Equal(BrandRole.Reader, access.GetBrandRole(BrandB, Writer));
        Assert.Equal(BrandRole.Reader, access.GetBrandRole(BrandA, Reader));
        Assert.Contains(Owner, access.ReadableOwnerIds(Reader));
        _w.CampaignService().Insert(new CampaignInfo { BrandId = BrandA, Title = "Volta", Slug = "volta" }, Writer);
        Assert.Single(_w.InsertedCampaigns);
        _w.MemberRepository.Verify(r => r.Remove(It.IsAny<long>(), It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public void AccessService_ShouldAskThePlanOncePerOwnerPerRequest()
    {
        var plans = TestPlans.ServiceMock(_ => PlanCatalog.Basic);
        var access = new AccessService(_w.BrandRepository.Object, _w.CampaignRepository.Object, _w.MemberRepository.Object,
            _w.PermissionRepository.Object, _w.UserRepository.Object, null, plans.Object);

        access.GetBrandRole(BrandA, Writer);
        access.GetBrandRole(BrandB, Writer);
        access.GetBrandRole(BrandA, Reader);

        plans.Verify(p => p.GetEffectivePlan(Owner), Times.Once);
    }
}

/// <summary>
/// T015 (feature 017, FR-014) — <see cref="TeamService"/> reports the plan: <c>teamIncluded</c> of the own team,
/// <c>maxMembers</c> null (paid plans have no member limit) and, per membership, the owner's plan and
/// <c>suspended</c>.
/// </summary>
public class TeamServicePlanTests
{
    private const long Owner = 1;
    private const long Ana = 2;
    private const long OtherOwner = 4;

    private readonly TeamFixture _f = new();

    public TeamServicePlanTests()
    {
        _f.AddUser(Owner, "dono@example.com", "Dono");
        _f.AddUser(Ana, "ana@example.com", "Ana");
        _f.AddUser(OtherOwner, "outro@example.com", "Outro");
        _f.AddMember(Owner, Ana);
        _f.AddMember(OtherOwner, Ana);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, false)]
    [InlineData(PlanCatalog.BASIC, true)]
    [InlineData(PlanCatalog.BUSINESS, true)]
    [InlineData(PlanCatalog.ENTERPRISE, true)]
    public void GetTeam_ShouldReportTeamIncluded_AndNoMemberLimit(string planKey, bool included)
    {
        _f.Plans[Owner] = PlanCatalog.Get(planKey);

        var team = _f.TeamService().GetTeam(Owner);

        Assert.Equal(included, team.TeamIncluded);
        Assert.Null(team.MaxMembers);
        // The members are kept even when suspended.
        Assert.Single(team.Members);
    }

    [Fact]
    public void ListMemberships_ShouldFlagTheSuspendedTeams_WithTheOwnerPlan()
    {
        _f.Plans[Owner] = PlanCatalog.Free;
        _f.Plans[OtherOwner] = PlanCatalog.Business;

        var teams = _f.TeamService().ListMemberships(Ana).Teams;

        var suspended = teams.Single(t => t.OwnerUserId == Owner);
        Assert.True(suspended.Suspended);
        Assert.Equal(PlanCatalog.FREE, suspended.OwnerPlan);
        var active = teams.Single(t => t.OwnerUserId == OtherOwner);
        Assert.False(active.Suspended);
        Assert.Equal(PlanCatalog.BUSINESS, active.OwnerPlan);
    }
}
