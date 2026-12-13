using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Internal;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T007 (feature 017, FR-002/FR-004/FR-010, research R3) — <see cref="PlanCatalog"/> and
/// <see cref="PlanService"/>: the catalog of the spec, the effective plan (paid while
/// <c>plan_renews_at</c> + tolerance is in the future, otherwise Gratuito), the 30 s cache and its invalidation.
/// </summary>
public class PlanServiceTests
{
    private const long UserA = 7;
    private const long UserB = 8;
    private static readonly DateTimeOffset Start = new(2026, 12, 12, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly FixedTimeProvider _clock = new(Start);
    private readonly TestCacheClock _cacheClock = new(Start);
    private readonly MemoryCache _cache;
    private readonly Dictionary<long, User> _users = new();

    public PlanServiceTests()
    {
        _cache = new MemoryCache(new MemoryCacheOptions { Clock = _cacheClock });
        _userRepo.Setup(r => r.GetByIdAsync(It.IsAny<long>()))
            .ReturnsAsync((long id) => _users.GetValueOrDefault(id));
        _userRepo.Setup(r => r.ListByIdsAsync(It.IsAny<IReadOnlyCollection<long>>()))
            .ReturnsAsync((IReadOnlyCollection<long> ids) => ids.Where(_users.ContainsKey).Select(id => _users[id]).ToList());
    }

    private DateTime Now => _clock.NowUnspecified;

    private PlanService Sut(PaymentSettings settings = null, bool withCache = true) => new(
        _userRepo.Object, withCache ? _cache : null, settings == null ? null : Options.Create(settings), _clock);

    private void SetUser(long userId, string planKey, DateTime? renewsAt) =>
        _users[userId] = new User { UserId = userId, PlanKey = planKey, PlanRenewsAt = renewsAt };

    // ---------------------------------------------------------------- catalog (FR-002/FR-003)

    [Fact]
    public void Catalog_ShouldHaveTheFourPlansOfTheSpec_InOrder()
    {
        Assert.Equal(new[] { "free", "basic", "business", "enterprise" }, PlanCatalog.All.Select(p => p.Key));
        Assert.Equal(new[] { 0, 1, 2, 3 }, PlanCatalog.All.Select(p => p.Order));
        Assert.Equal(new[] { 0.00m, 49.90m, 99.90m, 199.90m }, PlanCatalog.All.Select(p => p.Price));
        Assert.Equal("Gratuito", PlanCatalog.Free.Name);
        Assert.Equal("Enterprise", PlanCatalog.Enterprise.Name);
        Assert.Single(PlanCatalog.All, p => p.Highlight);
        Assert.True(PlanCatalog.Business.Highlight);
    }

    [Theory]
    //          plan                    campaigns brands team  social mcp    badge  paid
    [InlineData(PlanCatalog.FREE,       1,        1,     false, false, false, true,  false)]
    [InlineData(PlanCatalog.BASIC,      10,       3,     true,  true,  false, false, true)]
    [InlineData(PlanCatalog.BUSINESS,   null,     10,    true,  true,  true,  false, true)]
    [InlineData(PlanCatalog.ENTERPRISE, null,     null,  true,  true,  true,  false, true)]
    public void Catalog_ShouldHaveTheLimitsOfTheSpec(string key, int? campaigns, int? brands, bool team,
        bool social, bool mcp, bool badge, bool paid)
    {
        var plan = PlanCatalog.Get(key);

        Assert.Equal(key, plan.Key);
        Assert.Equal(campaigns, plan.MaxCampaigns);
        Assert.Equal(brands, plan.MaxBrands);
        Assert.Equal(team, plan.Team);
        Assert.Equal(social, plan.AllSocialActions);
        Assert.Equal(mcp, plan.Mcp);
        Assert.Equal(badge, plan.ViraltBadge);
        Assert.Equal(paid, plan.IsPaid);
    }

    [Theory]
    [InlineData("BUSINESS", PlanCatalog.BUSINESS)]
    [InlineData(" basic ", PlanCatalog.BASIC)]
    [InlineData("gold", PlanCatalog.FREE)]
    [InlineData("", PlanCatalog.FREE)]
    [InlineData(null, PlanCatalog.FREE)]
    public void Get_ShouldBeCaseInsensitive_AndFallBackToFree(string key, string expected)
    {
        Assert.Equal(expected, PlanCatalog.Get(key).Key);
    }

    [Theory]
    [InlineData("free", true)]
    [InlineData("Enterprise", true)]
    [InlineData("gold", false)]
    [InlineData(null, false)]
    public void Exists_ShouldOnlyAcceptCatalogKeys(string key, bool expected)
    {
        Assert.Equal(expected, PlanCatalog.Exists(key));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(53, true)]
    [InlineData(54, true)]
    [InlineData(55, true)]
    [InlineData(56, true)]
    [InlineData(57, true)]
    [InlineData(52, false)] // visit Instagram profile stays free
    [InlineData(1, false)]
    [InlineData(3, false)]
    [InlineData(5, false)]
    public void RequiresPaidPlan_ShouldListOnlyTheInstagramActionsAboveVisit(int entryType, bool expected)
    {
        Assert.Equal(expected, PlanCatalog.RequiresPaidPlan(entryType));
        Assert.Equal(!expected, PlanCatalog.AllowsEntryType(PlanCatalog.Free, entryType));
        Assert.True(PlanCatalog.AllowsEntryType(PlanCatalog.Basic, entryType));
    }

    // ---------------------------------------------------------------- effective plan + tolerance (FR-004/FR-010)

    [Fact]
    public void GetEffectivePlan_ShouldBeFree_WhenUserIsMissing()
    {
        Assert.Same(PlanCatalog.Free, Sut().GetEffectivePlan(UserA));
    }

    [Fact]
    public void GetEffectivePlan_ShouldBeFree_ForAFreeAccount()
    {
        SetUser(UserA, PlanCatalog.FREE, null);

        Assert.Same(PlanCatalog.Free, Sut().GetEffectivePlan(UserA));
    }

    [Fact]
    public void GetEffectivePlan_ShouldBeFree_WhenPaidPlanHasNoRenewalDate()
    {
        SetUser(UserA, PlanCatalog.BUSINESS, null);

        Assert.Same(PlanCatalog.Free, Sut().GetEffectivePlan(UserA));
    }

    [Fact]
    public void GetEffectivePlan_ShouldBeFree_WhenPlanKeyIsUnknown()
    {
        SetUser(UserA, "gold", Now.AddDays(10));

        Assert.Same(PlanCatalog.Free, Sut().GetEffectivePlan(UserA));
    }

    [Theory]
    [InlineData(10.0, PlanCatalog.BUSINESS)]   // period still paid
    [InlineData(0.0, PlanCatalog.BUSINESS)]    // renews now → tolerance starts
    [InlineData(-6.9, PlanCatalog.BUSINESS)]   // inside the 7-day tolerance
    [InlineData(-7.0, PlanCatalog.FREE)]       // tolerance ended exactly now
    [InlineData(-30.0, PlanCatalog.FREE)]
    public void GetEffectivePlan_ShouldKeepThePaidPlanDuringTheDefaultTolerance(double renewsInDays, string expected)
    {
        SetUser(UserA, PlanCatalog.BUSINESS, Now.AddDays(renewsInDays));

        Assert.Equal(expected, Sut().GetEffectivePlan(UserA).Key);
    }

    [Theory]
    [InlineData(0, -0.5, PlanCatalog.FREE)]
    [InlineData(0, 0.5, PlanCatalog.BASIC)]
    [InlineData(2, -1.5, PlanCatalog.BASIC)]
    [InlineData(2, -2.5, PlanCatalog.FREE)]
    [InlineData(-1, -6.5, PlanCatalog.BASIC)] // negative → default 7 days
    public void GetEffectivePlan_ShouldUseTheConfiguredTolerance(int graceDays, double renewsInDays, string expected)
    {
        SetUser(UserA, PlanCatalog.BASIC, Now.AddDays(renewsInDays));

        var plan = Sut(new PaymentSettings { GraceDays = graceDays }).GetEffectivePlan(UserA);

        Assert.Equal(expected, plan.Key);
    }

    [Fact]
    public void ResolveEffective_ShouldIgnoreTheRenewalDateOfTheFreePlan()
    {
        Assert.Same(PlanCatalog.Free, PlanService.ResolveEffective("free", Now.AddDays(-100), Now, 7));
        Assert.Same(PlanCatalog.Enterprise, PlanService.ResolveEffective("ENTERPRISE", Now.AddDays(1), Now, 0));
        Assert.Same(PlanCatalog.Free, PlanService.ResolveEffective("enterprise", Now.AddDays(-1), Now, -5));
    }

    [Fact]
    public async Task GetEffectivePlanAsync_ShouldApplyTheSameRules()
    {
        SetUser(UserA, PlanCatalog.ENTERPRISE, Now.AddDays(3));
        SetUser(UserB, PlanCatalog.ENTERPRISE, Now.AddDays(-8));

        var sut = Sut();

        Assert.Same(PlanCatalog.Enterprise, await sut.GetEffectivePlanAsync(UserA));
        Assert.Same(PlanCatalog.Free, await sut.GetEffectivePlanAsync(UserB));
    }

    [Fact]
    public async Task GetEffectivePlansAsync_ShouldResolveEachUser_InOneQuery_AndFreeForMissing()
    {
        SetUser(UserA, PlanCatalog.BASIC, Now.AddDays(3));
        SetUser(UserB, PlanCatalog.BUSINESS, Now.AddDays(-30));

        var result = await Sut().GetEffectivePlansAsync(new long[] { UserA, UserB, 99, UserA });

        Assert.Equal(3, result.Count);
        Assert.Same(PlanCatalog.Basic, result[UserA]);
        Assert.Same(PlanCatalog.Free, result[UserB]);
        Assert.Same(PlanCatalog.Free, result[99]);
        _userRepo.Verify(r => r.ListByIdsAsync(It.IsAny<IReadOnlyCollection<long>>()), Times.Once);
        _userRepo.Verify(r => r.GetByIdAsync(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task GetEffectivePlansAsync_ShouldReturnEmpty_ForNoUsers()
    {
        Assert.Empty(await Sut().GetEffectivePlansAsync(Array.Empty<long>()));
        Assert.Empty(await Sut().GetEffectivePlansAsync(null));
        _userRepo.Verify(r => r.ListByIdsAsync(It.IsAny<IReadOnlyCollection<long>>()), Times.Never);
    }

    [Fact]
    public async Task GetEffectivePlansAsync_ShouldOnlyQueryTheUsersNotCached()
    {
        SetUser(UserA, PlanCatalog.BASIC, Now.AddDays(3));
        SetUser(UserB, PlanCatalog.BUSINESS, Now.AddDays(3));
        var sut = Sut();
        sut.GetEffectivePlan(UserA);

        IReadOnlyCollection<long> asked = null;
        _userRepo.Setup(r => r.ListByIdsAsync(It.IsAny<IReadOnlyCollection<long>>()))
            .Callback((IReadOnlyCollection<long> ids) => asked = ids)
            .ReturnsAsync((IReadOnlyCollection<long> ids) => ids.Select(id => _users[id]).ToList());

        var result = await sut.GetEffectivePlansAsync(new[] { UserA, UserB });

        Assert.Equal(new[] { UserB }, asked);
        Assert.Same(PlanCatalog.Basic, result[UserA]);
        Assert.Same(PlanCatalog.Business, result[UserB]);
    }

    // ---------------------------------------------------------------- cache 30 s (research R3)

    [Fact]
    public void Cache_ShouldLast30Seconds()
    {
        Assert.Equal(TimeSpan.FromSeconds(30), PlanService.CACHE_DURATION);
        Assert.Equal("effective-plan:7", PlanService.CacheKey(7));
    }

    [Fact]
    public void GetEffectivePlan_ShouldReadTheUserOnce_WithinTheCacheWindow()
    {
        SetUser(UserA, PlanCatalog.BUSINESS, Now.AddDays(10));
        var sut = Sut();

        sut.GetEffectivePlan(UserA);
        _users[UserA].PlanKey = PlanCatalog.FREE; // changed in the DB, cache still valid
        _cacheClock.Advance(TimeSpan.FromSeconds(29));
        var second = sut.GetEffectivePlan(UserA);

        Assert.Same(PlanCatalog.Business, second);
        _userRepo.Verify(r => r.GetByIdAsync(UserA), Times.Once);
    }

    [Fact]
    public async Task GetEffectivePlan_ShouldReloadAfter30Seconds()
    {
        SetUser(UserA, PlanCatalog.BUSINESS, Now.AddDays(10));
        var sut = Sut();

        sut.GetEffectivePlan(UserA);
        _users[UserA].PlanKey = PlanCatalog.FREE;
        _cacheClock.Advance(TimeSpan.FromSeconds(31));

        Assert.Same(PlanCatalog.Free, await sut.GetEffectivePlanAsync(UserA));
        _userRepo.Verify(r => r.GetByIdAsync(UserA), Times.Exactly(2));
    }

    [Fact]
    public void Cache_ShouldBeSharedBetweenInstances_LikeTheScopedServicesOfTheApi()
    {
        SetUser(UserA, PlanCatalog.BASIC, Now.AddDays(10));

        Sut().GetEffectivePlan(UserA);
        Sut().GetEffectivePlan(UserA);

        _userRepo.Verify(r => r.GetByIdAsync(UserA), Times.Once);
    }

    [Fact]
    public void Invalidate_ShouldForceTheNextReadFromTheDatabase_OnlyForThatUser()
    {
        SetUser(UserA, PlanCatalog.FREE, null);
        SetUser(UserB, PlanCatalog.BASIC, Now.AddDays(10));
        var sut = Sut();
        sut.GetEffectivePlan(UserA);
        sut.GetEffectivePlan(UserB);

        _users[UserA].PlanKey = PlanCatalog.ENTERPRISE;
        _users[UserA].PlanRenewsAt = Now.AddDays(30);
        sut.Invalidate(UserA);

        Assert.Same(PlanCatalog.Enterprise, sut.GetEffectivePlan(UserA));
        Assert.Same(PlanCatalog.Basic, sut.GetEffectivePlan(UserB));
        _userRepo.Verify(r => r.GetByIdAsync(UserA), Times.Exactly(2));
        _userRepo.Verify(r => r.GetByIdAsync(UserB), Times.Once);
    }

    [Fact]
    public void WithoutCache_ShouldReadEveryTime_AndInvalidateShouldBeHarmless()
    {
        SetUser(UserA, PlanCatalog.BASIC, Now.AddDays(10));
        var sut = Sut(withCache: false);

        sut.GetEffectivePlan(UserA);
        sut.GetEffectivePlan(UserA);
        sut.Invalidate(UserA);

        _userRepo.Verify(r => r.GetByIdAsync(UserA), Times.Exactly(2));
    }

    [Fact]
    public void Cache_ShouldAlsoKeepTheFreePlanOfAMissingUser()
    {
        var sut = Sut();

        sut.GetEffectivePlan(99);
        sut.GetEffectivePlan(99);

        _userRepo.Verify(r => r.GetByIdAsync(99), Times.Once);
    }

    /// <summary>Clock of the <see cref="MemoryCache"/> (its expiration does not use <see cref="TimeProvider"/>).</summary>
    private sealed class TestCacheClock : ISystemClock
    {
        private DateTimeOffset _now;

        public TestCacheClock(DateTimeOffset now) => _now = now;

        public DateTimeOffset UtcNow => _now;

        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }
}
