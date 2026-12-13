using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class UserRepository : IUserRepository<User>
{
    private readonly ViraltContext _context;

    public UserRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<User> GetByIdAsync(long userId)
    {
        return await _context.Users.FindAsync(userId);
    }

    public async Task<User> GetByEmailAsync(string email)
    {
        return await _context.Users.FirstOrDefaultAsync(x => x.Email == email);
    }

    public async Task<bool> ExistsEmailAsync(string email, long? exceptUserId = null)
    {
        return await _context.Users.AnyAsync(x =>
            x.Email == email && (!exceptUserId.HasValue || x.UserId != exceptUserId.Value));
    }

    public async Task<List<User>> ListByIdsAsync(IReadOnlyCollection<long> userIds)
    {
        if (userIds == null || userIds.Count == 0)
            return new List<User>();
        var ids = userIds.Distinct().ToList();
        return await _context.Users.AsNoTracking().Where(x => ids.Contains(x.UserId)).ToListAsync();
    }

    public async Task<User> InsertAsync(User model)
    {
        _context.Users.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<List<long>> ListExpiredPaidPlanUserIdsAsync(DateTime cutoff, int take) =>
        await _context.Users
            .AsNoTracking()
            .Where(x => x.PlanKey != "free" && (x.PlanRenewsAt == null || x.PlanRenewsAt < cutoff))
            .OrderBy(x => x.UserId)
            .Select(x => x.UserId)
            .Take(take)
            .ToListAsync();

    public async Task<bool> TryResetExpiredPlanAsync(long userId, string expectedPlanKey, DateTime cutoff)
    {
        var rows = await _context.Users
            .Where(x => x.UserId == userId && x.PlanKey == expectedPlanKey
                        && (x.PlanRenewsAt == null || x.PlanRenewsAt < cutoff))
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.PlanKey, "free")
                .SetProperty(x => x.PlanRenewsAt, (DateTime?)null));
        if (rows == 1)
            SyncTracked(userId, "free", null);
        return rows == 1;
    }

    public async Task SetPlanAsync(long userId, string planKey, DateTime? planRenewsAt)
    {
        await _context.Users
            .Where(x => x.UserId == userId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.PlanKey, planKey)
                .SetProperty(x => x.PlanRenewsAt, planRenewsAt));
        SyncTracked(userId, planKey, planRenewsAt);
    }

    /// <summary>Keeps a tracked instance in step with the bulk update (a later UpdateAsync would revert it).</summary>
    private void SyncTracked(long userId, string planKey, DateTime? planRenewsAt)
    {
        var tracked = _context.Users.Local.FirstOrDefault(x => x.UserId == userId);
        if (tracked == null)
            return;
        tracked.PlanKey = planKey;
        tracked.PlanRenewsAt = planRenewsAt;
        _context.Entry(tracked).Property(x => x.PlanKey).OriginalValue = planKey;
        _context.Entry(tracked).Property(x => x.PlanRenewsAt).OriginalValue = planRenewsAt;
    }

    public async Task<User> UpdateAsync(User model)
    {
        var existing = await _context.Users.FindAsync(model.UserId)
            ?? throw new KeyNotFoundException($"User {model.UserId} not found.");

        if (!ReferenceEquals(existing, model))
            _context.Entry(existing).CurrentValues.SetValues(model);
        await _context.SaveChangesAsync();
        return existing;
    }
}
