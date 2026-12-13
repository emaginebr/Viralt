using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T007 (feature 017, FR-011..FR-014, contracts/api-billing.md) — <see cref="PlanLimitService"/>: each limit
/// of the plan of the owner (campaigns, brands, team, MCP, Instagram actions), the 403
/// <c>PLAN_LIMIT_REACHED</c> details (<c>limit</c>, <c>current</c>, <c>max</c>) and the cheapest
/// <c>requiredPlan</c> that unlocks the action.
/// </summary>
public class PlanLimitServiceTests
{
    private const long Owner = 7;

    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();
    private readonly Mock<IBrandRepository<Brand>> _brandRepo = new();
    private readonly Mock<ITeamMemberRepository<TeamMember>> _memberRepo = new();

    private PlanLimitService Sut(PlanDefinition plan) =>
        new(TestPlans.Service(plan), _campaignRepo.Object, _brandRepo.Object, _memberRepo.Object);

    private static void AssertPlanLimit(PlanLimitException ex, string limit, int? current, int? max, string requiredPlan)
    {
        Assert.IsAssignableFrom<ForbiddenException>(ex);
        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
        Assert.Equal(limit, ex.Limit);
        Assert.Equal(current, ex.Current);
        Assert.Equal(max, ex.Max);
        Assert.Equal(requiredPlan, ex.RequiredPlan);
        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    // ---------------------------------------------------------------- campaigns

    [Theory]
    [InlineData(PlanCatalog.FREE, 0, false, null)]
    [InlineData(PlanCatalog.FREE, 1, true, PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.FREE, 9, true, PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.FREE, 10, true, PlanCatalog.BUSINESS)] // above Basic's 10 → Business
    [InlineData(PlanCatalog.BASIC, 9, false, null)]
    [InlineData(PlanCatalog.BASIC, 10, true, PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.BUSINESS, 5000, false, null)]
    [InlineData(PlanCatalog.ENTERPRISE, 5000, false, null)]
    public void EnsureCanCreateCampaign_ShouldApplyTheCampaignLimit(string planKey, int current, bool refused, string requiredPlan)
    {
        var plan = PlanCatalog.Get(planKey);
        _campaignRepo.Setup(r => r.CountByUser(Owner)).Returns(current);

        if (!refused)
        {
            Sut(plan).EnsureCanCreateCampaign(Owner);
            return;
        }

        var ex = Assert.Throws<PlanLimitException>(() => Sut(plan).EnsureCanCreateCampaign(Owner));
        AssertPlanLimit(ex, PlanLimitKinds.CAMPAIGNS, current, plan.MaxCampaigns, requiredPlan);
        Assert.Equal(string.Format(PlanLimitService.MSG_CAMPAIGNS, plan.MaxCampaigns), ex.Message);
    }

    [Fact]
    public void EnsureCanCreateCampaign_ShouldNotCount_WhenThePlanIsUnlimited()
    {
        Sut(PlanCatalog.Business).EnsureCanCreateCampaign(Owner);

        _campaignRepo.Verify(r => r.CountByUser(It.IsAny<long>()), Times.Never);
    }

    // ---------------------------------------------------------------- brands

    [Theory]
    [InlineData(PlanCatalog.FREE, 0, false, null)]
    [InlineData(PlanCatalog.FREE, 1, true, PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.FREE, 3, true, PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.BASIC, 2, false, null)]
    [InlineData(PlanCatalog.BASIC, 3, true, PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.BUSINESS, 9, false, null)]
    [InlineData(PlanCatalog.BUSINESS, 10, true, PlanCatalog.ENTERPRISE)]
    [InlineData(PlanCatalog.ENTERPRISE, 1000, false, null)]
    public void EnsureCanCreateBrand_ShouldApplyTheBrandLimit(string planKey, int current, bool refused, string requiredPlan)
    {
        var plan = PlanCatalog.Get(planKey);
        _brandRepo.Setup(r => r.CountByUser(Owner)).Returns(current);

        if (!refused)
        {
            Sut(plan).EnsureCanCreateBrand(Owner);
            return;
        }

        var ex = Assert.Throws<PlanLimitException>(() => Sut(plan).EnsureCanCreateBrand(Owner));
        AssertPlanLimit(ex, PlanLimitKinds.BRANDS, current, plan.MaxBrands, requiredPlan);
        Assert.Equal(string.Format(PlanLimitService.MSG_BRANDS, plan.MaxBrands), ex.Message);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, 1)]
    [InlineData(PlanCatalog.BASIC, 3)]
    [InlineData(PlanCatalog.BUSINESS, 10)]
    [InlineData(PlanCatalog.ENTERPRISE, null)]
    public void MaxBrands_ShouldComeFromThePlan(string planKey, int? expected)
    {
        Assert.Equal(expected, Sut(PlanCatalog.Get(planKey)).MaxBrands(Owner));
    }

    // ---------------------------------------------------------------- team

    [Theory]
    [InlineData(PlanCatalog.FREE, false)]
    [InlineData(PlanCatalog.BASIC, true)]
    [InlineData(PlanCatalog.BUSINESS, true)]
    [InlineData(PlanCatalog.ENTERPRISE, true)]
    public void Team_ShouldOnlyBeAllowedOnPaidPlans(string planKey, bool allowed)
    {
        var sut = Sut(PlanCatalog.Get(planKey));

        Assert.Equal(allowed, sut.IsTeamAllowed(Owner));
        if (allowed)
        {
            sut.EnsureTeamAllowed(Owner);
            sut.EnsureCanJoinTeam(Owner);
        }
        else
        {
            var invite = Assert.Throws<PlanLimitException>(() => sut.EnsureTeamAllowed(Owner));
            AssertPlanLimit(invite, PlanLimitKinds.TEAM, null, 0, PlanCatalog.BASIC);
            Assert.Equal(PlanLimitService.MSG_TEAM, invite.Message);

            var join = Assert.Throws<PlanLimitException>(() => sut.EnsureCanJoinTeam(Owner));
            AssertPlanLimit(join, PlanLimitKinds.TEAM, null, 0, PlanCatalog.BASIC);
            Assert.Equal(PlanLimitService.MSG_TEAM_OWNER, join.Message);
        }
    }

    [Fact]
    public void Team_ShouldNeverCountMembers_PaidPlansAreUnlimited()
    {
        _memberRepo.Setup(r => r.CountByOwner(Owner)).Returns(10_000);

        Sut(PlanCatalog.Basic).EnsureTeamAllowed(Owner);
        Sut(PlanCatalog.Basic).EnsureCanJoinTeam(Owner);

        _memberRepo.Verify(r => r.CountByOwner(It.IsAny<long>()), Times.Never);
    }

    // ---------------------------------------------------------------- MCP

    [Theory]
    [InlineData(PlanCatalog.FREE, false)]
    [InlineData(PlanCatalog.BASIC, false)]
    [InlineData(PlanCatalog.BUSINESS, true)]
    [InlineData(PlanCatalog.ENTERPRISE, true)]
    public async Task Mcp_ShouldOnlyBeAllowedOnBusinessAndEnterprise(string planKey, bool allowed)
    {
        var sut = Sut(PlanCatalog.Get(planKey));

        Assert.Equal(allowed, await sut.IsMcpAllowedAsync(Owner));
        if (allowed)
        {
            sut.EnsureMcpAllowed(Owner);
            return;
        }
        var ex = Assert.Throws<PlanLimitException>(() => sut.EnsureMcpAllowed(Owner));
        AssertPlanLimit(ex, PlanLimitKinds.MCP, null, null, PlanCatalog.BUSINESS);
        Assert.Equal(PlanLimitService.MSG_MCP, ex.Message);
    }

    [Fact]
    public void McpException_ShouldRequireBusiness()
    {
        AssertPlanLimit(PlanLimitService.McpException(), PlanLimitKinds.MCP, null, null, PlanCatalog.BUSINESS);
    }

    // ---------------------------------------------------------------- Instagram actions (social)

    [Theory]
    [InlineData(2)]
    [InlineData(53)]
    [InlineData(54)]
    [InlineData(55)]
    [InlineData(56)]
    [InlineData(57)]
    public void EnsureEntryTypeAllowed_ShouldRefuseTheInstagramActionsAboveVisit_OnFree(int entryType)
    {
        var ex = Assert.Throws<PlanLimitException>(() => Sut(PlanCatalog.Free).EnsureEntryTypeAllowed(Owner, entryType));

        AssertPlanLimit(ex, PlanLimitKinds.SOCIAL, null, null, PlanCatalog.BASIC);
        Assert.Equal(PlanLimitService.MSG_SOCIAL, ex.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(52)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(51)]
    public void EnsureEntryTypeAllowed_ShouldAcceptVisitAndOtherTypes_OnFree(int entryType)
    {
        Sut(PlanCatalog.Free).EnsureEntryTypeAllowed(Owner, entryType);
    }

    [Theory]
    [InlineData(PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.ENTERPRISE)]
    public void EnsureEntryTypeAllowed_ShouldAcceptEveryInstagramAction_OnPaidPlans(string planKey)
    {
        var sut = Sut(PlanCatalog.Get(planKey));

        foreach (var type in PlanCatalog.PaidSocialEntryTypes)
            sut.EnsureEntryTypeAllowed(Owner, type);
    }

    // ---------------------------------------------------------------- badge + usage

    [Theory]
    [InlineData(PlanCatalog.FREE, true)]
    [InlineData(PlanCatalog.BASIC, false)]
    [InlineData(PlanCatalog.BUSINESS, false)]
    [InlineData(PlanCatalog.ENTERPRISE, false)]
    public void HasViraltBadge_ShouldOnlyBeTrueOnFree(string planKey, bool expected)
    {
        Assert.Equal(expected, Sut(PlanCatalog.Get(planKey)).HasViraltBadge(Owner));
    }

    [Fact]
    public void GetUsage_ShouldCountCampaignsBrandsAndMembersOfTheOwner()
    {
        _campaignRepo.Setup(r => r.CountByUser(Owner)).Returns(4);
        _brandRepo.Setup(r => r.CountByUser(Owner)).Returns(2);
        _memberRepo.Setup(r => r.CountByOwner(Owner)).Returns(6);

        var usage = Sut(PlanCatalog.Basic).GetUsage(Owner);

        Assert.Equal(4, usage.Campaigns);
        Assert.Equal(2, usage.Brands);
        Assert.Equal(6, usage.Members);
    }

    [Fact]
    public void Limits_ShouldUseThePlanOfTheGivenOwner()
    {
        const long other = 8;
        var plans = new Dictionary<long, PlanDefinition> { [Owner] = PlanCatalog.Free, [other] = PlanCatalog.Enterprise };
        var sut = new PlanLimitService(TestPlans.Service(plans), _campaignRepo.Object, _brandRepo.Object, _memberRepo.Object);
        _campaignRepo.Setup(r => r.CountByUser(It.IsAny<long>())).Returns(3);

        Assert.Throws<PlanLimitException>(() => sut.EnsureCanCreateCampaign(Owner));
        sut.EnsureCanCreateCampaign(other);
    }
}
