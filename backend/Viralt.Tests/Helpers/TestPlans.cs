using Moq;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// Feature 017 — plan doubles for the services that now depend on <see cref="IPlanService"/> /
/// <see cref="IPlanLimitService"/>. <see cref="Unlimited"/> keeps the intent of the tests written before the
/// plans (everything allowed); <see cref="Service"/> / <see cref="Limits"/> give a fixed plan per user.
/// </summary>
public static class TestPlans
{
    /// <summary><see cref="IPlanService"/> answering <paramref name="plan"/> for every user.</summary>
    public static IPlanService Service(PlanDefinition plan) => ServiceMock(_ => plan).Object;

    /// <summary><see cref="IPlanService"/> answering a plan per user (missing → Free).</summary>
    public static IPlanService Service(IReadOnlyDictionary<long, PlanDefinition> plans) =>
        ServiceMock(id => plans.TryGetValue(id, out var p) ? p : PlanCatalog.Free).Object;

    public static Mock<IPlanService> ServiceMock(Func<long, PlanDefinition> planOf)
    {
        var mock = new Mock<IPlanService>();
        mock.Setup(s => s.GetEffectivePlan(It.IsAny<long>())).Returns((long id) => planOf(id));
        mock.Setup(s => s.GetEffectivePlanAsync(It.IsAny<long>())).ReturnsAsync((long id) => planOf(id));
        mock.Setup(s => s.GetEffectivePlansAsync(It.IsAny<IReadOnlyCollection<long>>()))
            .ReturnsAsync((IReadOnlyCollection<long> ids) =>
                (IReadOnlyDictionary<long, PlanDefinition>)ids.Distinct().ToDictionary(id => id, planOf));
        return mock;
    }

    /// <summary>Real <see cref="PlanLimitService"/> over the Enterprise plan: nothing is limited.</summary>
    public static IPlanLimitService Unlimited() => Limits(PlanCatalog.Enterprise);

    /// <summary>
    /// Real <see cref="PlanLimitService"/> with a fixed plan; usage comes from the given counters
    /// (campaigns / brands / members per owner, default 0).
    /// </summary>
    public static IPlanLimitService Limits(PlanDefinition plan, int campaigns = 0, int brands = 0, int members = 0) =>
        Limits(Service(plan), campaigns, brands, members);

    public static IPlanLimitService Limits(IPlanService planService, int campaigns = 0, int brands = 0, int members = 0)
    {
        var campaignRepo = new Mock<ICampaignRepository<Campaign>>();
        campaignRepo.Setup(r => r.CountByUser(It.IsAny<long>())).Returns(campaigns);
        var brandRepo = new Mock<IBrandRepository<Brand>>();
        brandRepo.Setup(r => r.CountByUser(It.IsAny<long>())).Returns(brands);
        var memberRepo = new Mock<ITeamMemberRepository<TeamMember>>();
        memberRepo.Setup(r => r.CountByOwner(It.IsAny<long>())).Returns(members);
        return new PlanLimitService(planService, campaignRepo.Object, brandRepo.Object, memberRepo.Object);
    }

    /// <summary>Real <see cref="PlanLimitService"/> counting over the given repositories (tests that own them).</summary>
    public static IPlanLimitService Limits(
        PlanDefinition plan,
        ICampaignRepository<Campaign> campaignRepository,
        IBrandRepository<Brand> brandRepository,
        ITeamMemberRepository<TeamMember> memberRepository = null) =>
        new PlanLimitService(Service(plan), campaignRepository, brandRepository,
            memberRepository ?? new Mock<ITeamMemberRepository<TeamMember>>().Object);
}
