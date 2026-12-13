using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.DTO.Campaign;
using Viralt.Tests.Helpers;
using static Viralt.Tests.Helpers.AccessMatrixWorld;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T015 (feature 017, FR-002/FR-011, research R4) — campaign limit of the plan in <see cref="CampaignService"/>:
/// counted for the <b>brand owner</b> (covers <c>Duplicate</c> and a team member creating in the owner's brand),
/// 403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: campaigns</c>) with usage and <c>requiredPlan</c>; editing an
/// existing campaign above the limit stays allowed. Real services over <see cref="AccessMatrixWorld"/>.
/// </summary>
public class CampaignPlanLimitTests
{
    private readonly AccessMatrixWorld _w = new();

    private static CampaignInfo NewCampaign(long brandId) => new() { BrandId = brandId, Title = "Natal", Slug = "natal" };

    private void Usage(long owner, int campaigns) =>
        _w.CampaignRepository.Setup(r => r.CountByUser(owner)).Returns(campaigns);

    [Theory]
    [InlineData(PlanCatalog.FREE, 1, PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.BASIC, 10, PlanCatalog.BUSINESS)]
    public void Insert_ShouldThrowPlanLimit_WhenTheOwnerIsAtTheLimit(string planKey, int current, string requiredPlan)
    {
        _w.Plans[Owner] = PlanCatalog.Get(planKey);
        Usage(Owner, current);

        var ex = Assert.Throws<PlanLimitException>(() => _w.CampaignService().Insert(NewCampaign(BrandA), Owner));

        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
        Assert.Equal(PlanLimitKinds.CAMPAIGNS, ex.Limit);
        Assert.Equal(current, ex.Current);
        Assert.Equal(current, ex.Max);
        Assert.Equal(requiredPlan, ex.RequiredPlan);
        Assert.Empty(_w.InsertedCampaigns);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, 0)]
    [InlineData(PlanCatalog.BASIC, 9)]
    [InlineData(PlanCatalog.BUSINESS, 5000)]
    [InlineData(PlanCatalog.ENTERPRISE, 5000)]
    public void Insert_ShouldCreate_BelowTheLimitOrOnUnlimitedPlans(string planKey, int current)
    {
        _w.Plans[Owner] = PlanCatalog.Get(planKey);
        Usage(Owner, current);

        _w.CampaignService().Insert(NewCampaign(BrandA), Owner);

        Assert.Single(_w.InsertedCampaigns);
    }

    [Fact]
    public void Insert_ByAWriterMember_ShouldCountForTheBrandOwner_NotForTheMember()
    {
        _w.Plans[Owner] = PlanCatalog.Basic;
        _w.Plans[Writer] = PlanCatalog.Enterprise;
        Usage(Owner, 10);
        Usage(Writer, 0);

        var ex = Assert.Throws<PlanLimitException>(() => _w.CampaignService().Insert(NewCampaign(BrandA), Writer));

        Assert.Equal(PlanLimitKinds.CAMPAIGNS, ex.Limit);
        Assert.Equal(10, ex.Current);
        Assert.Empty(_w.InsertedCampaigns);
        _w.CampaignRepository.Verify(r => r.CountByUser(Writer), Times.Never);
    }

    [Fact]
    public void Insert_ByAWriterMember_ShouldCreate_WhenTheOwnerHasRoom_EvenIfTheMemberIsFull()
    {
        _w.Plans[Owner] = PlanCatalog.Business;
        _w.Plans[Writer] = PlanCatalog.Free;
        Usage(Writer, 1);

        _w.CampaignService().Insert(NewCampaign(BrandA), Writer);

        Assert.Equal(Owner, Assert.Single(_w.InsertedCampaigns).UserId);
    }

    [Fact]
    public void Duplicate_ShouldThrowPlanLimit_WhenTheOwnerIsAtTheLimit()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        Usage(Owner, 1);

        var ex = Assert.Throws<PlanLimitException>(() => _w.CampaignService().Duplicate(CampaignA, Owner));

        Assert.Equal(PlanLimitKinds.CAMPAIGNS, ex.Limit);
        Assert.Equal(PlanCatalog.BASIC, ex.RequiredPlan);
        Assert.Empty(_w.InsertedCampaigns);
    }

    [Fact]
    public void Duplicate_ByAWriterMember_ShouldCountForTheBrandOwner()
    {
        _w.Plans[Owner] = PlanCatalog.Basic;
        Usage(Owner, 10);

        Assert.Throws<PlanLimitException>(() => _w.CampaignService().Duplicate(CampaignA, Writer));

        Usage(Owner, 9);
        _w.CampaignService().Duplicate(CampaignA, Writer);
        Assert.Single(_w.InsertedCampaigns);
    }

    [Fact]
    public void Update_ShouldBeAllowed_WhenTheOwnerIsAboveTheLimitAfterADowngrade()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        Usage(Owner, 7);

        _w.CampaignService().Update(new CampaignInfo { CampaignId = CampaignA, BrandId = BrandA, Title = "Novo", Slug = "novo" }, Owner);

        Assert.Empty(_w.InsertedCampaigns);
    }

    [Fact]
    public void Insert_ShouldRefuseAccessBeforeThePlan_WhenStrangerUsesBrandA()
    {
        _w.Plans[Owner] = PlanCatalog.Free;
        Usage(Owner, 1);

        Assert.Throws<NotFoundException>(() => _w.CampaignService().Insert(NewCampaign(BrandA), Stranger));
    }
}
