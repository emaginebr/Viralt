using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <inheritdoc cref="IPlanService"/>
public class PlanService : IPlanService
{
    /// <summary>How long the effective plan of a user is cached (research R3).</summary>
    public static readonly TimeSpan CACHE_DURATION = TimeSpan.FromSeconds(30);

    private readonly IUserRepository<User> _userRepository;
    private readonly IMemoryCache _cache;
    private readonly PaymentSettings _settings;
    private readonly TimeProvider _timeProvider;

    public PlanService(
        IUserRepository<User> userRepository,
        IMemoryCache cache = null,
        IOptions<PaymentSettings> settings = null,
        TimeProvider timeProvider = null)
    {
        _userRepository = userRepository;
        _cache = cache;
        _settings = settings?.Value ?? new PaymentSettings();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public static string CacheKey(long userId) => $"effective-plan:{userId}";

    /// <summary>
    /// Effective plan rule (pure): the plan key while it is free or the paid coverage plus the tolerance
    /// is still in the future; otherwise the free plan. A paid key without <c>plan_renews_at</c> has no
    /// coverage → free.
    /// </summary>
    public static PlanDefinition ResolveEffective(string planKey, DateTime? planRenewsAt, DateTime now, int graceDays)
    {
        var plan = PlanCatalog.Get(planKey);
        if (!plan.IsPaid)
            return plan;
        if (planRenewsAt is DateTime renewsAt && renewsAt.AddDays(Math.Max(0, graceDays)) > now)
            return plan;
        return PlanCatalog.Free;
    }

    public PlanDefinition GetEffectivePlan(long userId)
    {
        if (TryGetCached(userId, out var cached))
            return cached;
        var user = _userRepository.GetByIdAsync(userId).GetAwaiter().GetResult();
        return Store(userId, Resolve(user));
    }

    public async Task<PlanDefinition> GetEffectivePlanAsync(long userId)
    {
        if (TryGetCached(userId, out var cached))
            return cached;
        var user = await _userRepository.GetByIdAsync(userId);
        return Store(userId, Resolve(user));
    }

    public async Task<IReadOnlyDictionary<long, PlanDefinition>> GetEffectivePlansAsync(IReadOnlyCollection<long> userIds)
    {
        var result = new Dictionary<long, PlanDefinition>();
        if (userIds == null || userIds.Count == 0)
            return result;

        var missing = new List<long>();
        foreach (var userId in userIds.Distinct())
        {
            if (TryGetCached(userId, out var cached))
                result[userId] = cached;
            else
                missing.Add(userId);
        }

        if (missing.Count > 0)
        {
            var users = (await _userRepository.ListByIdsAsync(missing)).ToDictionary(u => u.UserId);
            foreach (var userId in missing)
                result[userId] = Store(userId, Resolve(users.GetValueOrDefault(userId)));
        }
        return result;
    }

    public void Invalidate(long userId) => _cache?.Remove(CacheKey(userId));

    private PlanDefinition Resolve(User user) =>
        user == null
            ? PlanCatalog.Free
            : ResolveEffective(user.PlanKey, user.PlanRenewsAt, DbClock.UtcNow(_timeProvider), _settings.EffectiveGraceDays);

    private bool TryGetCached(long userId, out PlanDefinition plan)
    {
        plan = null;
        return _cache != null && _cache.TryGetValue(CacheKey(userId), out plan) && plan != null;
    }

    private PlanDefinition Store(long userId, PlanDefinition plan)
    {
        _cache?.Set(CacheKey(userId), plan, CACHE_DURATION);
        return plan;
    }
}
