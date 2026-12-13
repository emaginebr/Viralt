using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Billing;
using Viralt.DTO.Campaign;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T015 (feature 017, FR-002, research R4) — task types of the plan in <see cref="CampaignEntryService"/>:
/// on the free plan the Instagram actions above "visit profile" (2 follow, 53 like, 54 comment, 55 tag
/// friends, 56 share, 57 publish) are refused with 403 <c>PLAN_LIMIT_REACHED</c> (<c>limit: social</c>,
/// <c>requiredPlan: basic</c>); visit profile (52) and the link types stay allowed. The plan checked is the
/// campaign owner's. An update keeping the type of an existing task is allowed after a downgrade; changing
/// the type to a blocked one is refused.
/// </summary>
public class CampaignEntryPlanLimitTests
{
    private const long Owner = 1;
    private const long CampaignId = 30;
    private const long EntryId = 55;

    private readonly Mock<ICampaignEntryRepository<CampaignEntry>> _entryRepo = new();
    private readonly Mock<ICampaignRepository<Campaign>> _campaignRepo = new();

    public CampaignEntryPlanLimitTests()
    {
        _campaignRepo.Setup(r => r.GetById(CampaignId))
            .Returns(new Campaign { CampaignId = CampaignId, UserId = Owner, Title = "Campanha", Slug = "campanha" });
        _entryRepo.Setup(r => r.Insert(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.Update(It.IsAny<CampaignEntry>())).Returns<CampaignEntry>(e => e);
        _entryRepo.Setup(r => r.ListEntries(CampaignId)).Returns(new List<CampaignEntry>());
    }

    private CampaignEntryService Sut(PlanDefinition plan) =>
        new(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), TestPlans.Limits(plan));

    private static CampaignEntryDefinitionInfo Dto(EntryActionType type, long entryId = 0)
    {
        var dto = new CampaignEntryDefinitionInfo
        {
            EntryId = entryId,
            CampaignId = CampaignId,
            EntryType = (int)type,
            Title = "Tarefa",
            Entries = 3
        };
        if (EntryActionTypes.InstagramTypes.Contains(type))
            dto.TargetUrl = EntryActionTypes.IsInstagramPost(dto.EntryType) ? "https://www.instagram.com/p/C1a2B3c4D5e/" : "@marca";
        else
            dto.TargetUrl = "https://www.example.com/pagina";
        if (type == EntryActionType.InstagramTagFriends)
            dto.MinMentions = 2;
        if (type == EntryActionType.InstagramPublishPost)
            dto.EntryLabel = "#marca";
        if (type == EntryActionType.InstagramComment)
            dto.EntryLabel = "eu quero";
        return dto;
    }

    private void Existing(EntryActionType type) =>
        _entryRepo.Setup(r => r.GetById(EntryId))
            .Returns(new CampaignEntry { EntryId = EntryId, CampaignId = CampaignId, EntryType = (int)type });

    public static IEnumerable<object[]> PaidSocialTypes() => new[]
    {
        EntryActionType.InstagramFollow, EntryActionType.InstagramLike, EntryActionType.InstagramComment,
        EntryActionType.InstagramTagFriends, EntryActionType.InstagramShare, EntryActionType.InstagramPublishPost
    }.Select(t => new object[] { t });

    [Fact]
    public void PaidSocialTypes_ShouldBeExactly2And53To57()
    {
        Assert.Equal(new[] { 2, 53, 54, 55, 56, 57 }, PlanCatalog.PaidSocialEntryTypes.OrderBy(t => t));
    }

    [Theory]
    [MemberData(nameof(PaidSocialTypes))]
    public void Insert_ShouldThrowPlanLimitSocial_OnTheFreePlan(EntryActionType type)
    {
        var ex = Assert.Throws<PlanLimitException>(() => Sut(PlanCatalog.Free).Insert(Dto(type), Owner));

        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
        Assert.Equal(PlanLimitKinds.SOCIAL, ex.Limit);
        Assert.Equal(PlanCatalog.BASIC, ex.RequiredPlan);
        Assert.Equal(PlanLimitService.MSG_SOCIAL, ex.Message);
        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Theory]
    [InlineData(EntryActionType.InstagramVisitProfile)]
    [InlineData(EntryActionType.VisitPage)]
    [InlineData(EntryActionType.YouTube)]
    public void Insert_ShouldAllowVisitProfileAndLinks_OnTheFreePlan(EntryActionType type)
    {
        Sut(PlanCatalog.Free).Insert(Dto(type), Owner);

        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Once);
    }

    [Theory]
    [MemberData(nameof(PaidSocialTypes))]
    public void Insert_ShouldAllowEveryInstagramAction_OnBasic(EntryActionType type)
    {
        Sut(PlanCatalog.Basic).Insert(Dto(type), Owner);

        _entryRepo.Verify(r => r.Insert(It.IsAny<CampaignEntry>()), Times.Once);
    }

    [Theory]
    [MemberData(nameof(PaidSocialTypes))]
    public void Update_ShouldAllowKeepingABlockedType_AfterADowngrade(EntryActionType type)
    {
        Existing(type);

        Sut(PlanCatalog.Free).Update(Dto(type, EntryId), Owner);

        _entryRepo.Verify(r => r.Update(It.Is<CampaignEntry>(e => e.EntryId == EntryId)), Times.Once);
    }

    [Theory]
    [MemberData(nameof(PaidSocialTypes))]
    public void Update_ShouldThrowPlanLimit_WhenChangingToABlockedType_OnTheFreePlan(EntryActionType type)
    {
        Existing(EntryActionType.InstagramVisitProfile);

        var ex = Assert.Throws<PlanLimitException>(() => Sut(PlanCatalog.Free).Update(Dto(type, EntryId), Owner));

        Assert.Equal(PlanLimitKinds.SOCIAL, ex.Limit);
        _entryRepo.Verify(r => r.Update(It.IsAny<CampaignEntry>()), Times.Never);
    }

    [Fact]
    public void Update_ShouldThrowPlanLimit_WhenChangingBetweenTwoBlockedTypes_OnTheFreePlan()
    {
        Existing(EntryActionType.InstagramLike);

        Assert.Throws<PlanLimitException>(() => Sut(PlanCatalog.Free).Update(Dto(EntryActionType.InstagramShare, EntryId), Owner));
    }

    [Fact]
    public void Insert_ShouldCheckThePlanOfTheCampaignOwner()
    {
        const long member = 9;
        var plans = TestPlans.ServiceMock(id => id == Owner ? PlanCatalog.Free : PlanCatalog.Enterprise);
        var limits = new PlanLimitService(plans.Object, _campaignRepo.Object,
            new Mock<IBrandRepository<Brand>>().Object, new Mock<ITeamMemberRepository<TeamMember>>().Object);
        var access = new Mock<Viralt.Domain.Interfaces.Services.IAccessService>();
        access.Setup(a => a.RequireCampaign(CampaignId, member, It.IsAny<Viralt.DTO.Access.AccessLevel>(), It.IsAny<Func<Exception>>()))
            .Returns(_campaignRepo.Object.GetById(CampaignId));
        access.Setup(a => a.RequireCampaign(CampaignId, member, It.IsAny<Viralt.DTO.Access.AccessLevel>()))
            .Returns(_campaignRepo.Object.GetById(CampaignId));
        var sut = new CampaignEntryService(_entryRepo.Object, _campaignRepo.Object, new CampaignEntryValidator(), limits,
            null, access.Object);

        Assert.Throws<PlanLimitException>(() => sut.Insert(Dto(EntryActionType.InstagramLike), member));

        plans.Verify(p => p.GetEffectivePlan(Owner), Times.AtLeastOnce);
        plans.Verify(p => p.GetEffectivePlan(member), Times.Never);
    }
}
