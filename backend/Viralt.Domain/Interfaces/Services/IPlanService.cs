using Viralt.DTO.Billing;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Effective plan of an account (feature 017, research R3): <c>users.plan_key</c> while it is
/// <c>free</c> or <c>plan_renews_at + Payments:GraceDays</c> is in the future; otherwise the free plan
/// (the account falls back on its own when a renewal is not paid, no job needed). Cached in memory for
/// 30 s per user and invalidated when a payment or plan change is applied.
/// </summary>
public interface IPlanService
{
    /// <summary>Effective plan of <paramref name="userId"/> (unknown user → free).</summary>
    PlanDefinition GetEffectivePlan(long userId);

    /// <summary>Async version of <see cref="GetEffectivePlan"/> (authentication handlers).</summary>
    Task<PlanDefinition> GetEffectivePlanAsync(long userId);

    /// <summary>Effective plans of several users, one query for the ones not cached (GraphQL DataLoader).</summary>
    Task<IReadOnlyDictionary<long, PlanDefinition>> GetEffectivePlansAsync(IReadOnlyCollection<long> userIds);

    /// <summary>Drops the cached plan of <paramref name="userId"/> (payment applied, plan changed).</summary>
    void Invalidate(long userId);
}
