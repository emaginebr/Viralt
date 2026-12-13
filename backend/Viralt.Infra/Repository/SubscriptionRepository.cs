using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class SubscriptionRepository : ISubscriptionRepository<Subscription>
{
    private readonly ViraltContext _context;

    public SubscriptionRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<Subscription> GetByIdAsync(long subscriptionId) =>
        await _context.Subscriptions.FirstOrDefaultAsync(x => x.SubscriptionId == subscriptionId);

    public async Task<Subscription> GetInForceByUserAsync(long userId) =>
        await _context.Subscriptions
            .Where(x => x.UserId == userId && (x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Overdue))
            .OrderByDescending(x => x.SubscriptionId)
            .FirstOrDefaultAsync();

    public async Task<Subscription> GetLatestByUserAsync(long userId) =>
        await _context.Subscriptions
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.SubscriptionId)
            .FirstOrDefaultAsync();

    public async Task<Subscription> GetByGatewayIdAsync(string gatewaySubscriptionId)
    {
        if (string.IsNullOrWhiteSpace(gatewaySubscriptionId))
            return null;
        return await _context.Subscriptions.FirstOrDefaultAsync(x => x.GatewaySubscriptionId == gatewaySubscriptionId);
    }

    public async Task<List<Subscription>> ListPeriodEndedAsync(DateTime now) =>
        await _context.Subscriptions
            .Where(x => (x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Overdue)
                        && x.CurrentPeriodEnd != null && x.CurrentPeriodEnd <= now)
            .OrderBy(x => x.CurrentPeriodEnd)
            .ToListAsync();

    public async Task<Subscription> InsertAsync(Subscription model)
    {
        _context.Subscriptions.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<Subscription> GetPendingByUserAsync(long userId) =>
        await _context.Subscriptions
            .Where(x => x.UserId == userId && x.Status == SubscriptionStatus.Pending)
            .OrderByDescending(x => x.SubscriptionId)
            .FirstOrDefaultAsync();

    public async Task<List<Subscription>> ListInForceAsync(int take) =>
        await _context.Subscriptions
            .Where(x => (x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Overdue)
                        && x.GatewaySubscriptionId != null)
            .OrderBy(x => x.SubscriptionId)
            .Take(take)
            .ToListAsync();

    public async Task ReloadAsync(Subscription model)
    {
        if (model != null && _context.Entry(model).State != EntityState.Detached)
            await _context.Entry(model).ReloadAsync();
    }

    public async Task<bool> TryAdvanceOverdueNoticeAsync(long subscriptionId, short expected, DateTime now)
    {
        var next = (short)(expected + 1);
        var rows = await _context.Subscriptions
            .Where(x => x.SubscriptionId == subscriptionId && x.OverdueNotices == expected)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.OverdueNotices, next)
                .SetProperty(x => x.UpdatedAt, now));
        return rows == 1;
    }

    public async Task<Subscription> UpdateAsync(Subscription model)
    {
        // Tracked instance: only the changed columns are written (see OrderRepository.UpdateAsync).
        if (_context.Entry(model).State == EntityState.Detached)
            _context.Subscriptions.Update(model);
        await _context.SaveChangesAsync();
        return model;
    }
}
