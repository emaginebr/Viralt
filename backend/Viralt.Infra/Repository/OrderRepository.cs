using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class OrderRepository : IOrderRepository<Order>
{
    private readonly ViraltContext _context;

    public OrderRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<Order> GetByIdAsync(long orderId) =>
        await _context.Orders.FirstOrDefaultAsync(x => x.OrderId == orderId);

    public async Task<Order> GetByGatewayPaymentIdAsync(string gatewayPaymentId)
    {
        if (string.IsNullOrWhiteSpace(gatewayPaymentId))
            return null;
        return await _context.Orders.FirstOrDefaultAsync(x => x.GatewayPaymentId == gatewayPaymentId);
    }

    public async Task<List<Order>> ListByUserAsync(long userId, int skip, int take) =>
        await _context.Orders
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.OrderId)
            .Skip(Math.Max(0, skip))
            .Take(Math.Max(0, take) + 1)
            .ToListAsync();

    public async Task<Order> GetPendingByUserAsync(long userId, string kind) =>
        await _context.Orders
            .Where(x => x.UserId == userId && x.Kind == kind && x.PaymentStatus == OrderPaymentStatus.Pending)
            .OrderByDescending(x => x.OrderId)
            .FirstOrDefaultAsync();

    public async Task<List<Order>> ListPendingAsync(DateTime createdBefore, int take) =>
        await _context.Orders
            .Where(x => x.PaymentStatus == OrderPaymentStatus.Pending && x.CreatedAt <= createdBefore)
            .OrderBy(x => x.CreatedAt)
            .Take(take)
            .ToListAsync();

    public async Task<List<Order>> ListDueToApplyAsync(DateTime now, int take) =>
        await _context.Orders
            .Where(x => x.ApplyAt != null && x.AppliedAt == null && x.ApplyAt <= now
                        && x.PaymentStatus == OrderPaymentStatus.Paid)
            .OrderBy(x => x.ApplyAt)
            .Take(take)
            .ToListAsync();

    public async Task<Order> InsertAsync(Order model)
    {
        _context.Orders.Add(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<Order> UpdateAsync(Order model)
    {
        // Tracked instance: only the changed columns are written, so a stale copy never reverts the
        // conditional updates (applied_at, payment_status) made by another request or replica.
        if (_context.Entry(model).State == EntityState.Detached)
            _context.Orders.Update(model);
        await _context.SaveChangesAsync();
        return model;
    }

    public async Task<bool> TryMarkAppliedAsync(long orderId, DateTime now)
    {
        var rows = await _context.Orders
            .Where(x => x.OrderId == orderId && x.AppliedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.AppliedAt, now)
                .SetProperty(x => x.UpdatedAt, now));
        return rows == 1;
    }

    public async Task<List<Order>> ListPendingBySubscriptionAsync(long subscriptionId) =>
        await _context.Orders
            .Where(x => x.SubscriptionId == subscriptionId && x.PaymentStatus == OrderPaymentStatus.Pending)
            .OrderBy(x => x.OrderId)
            .ToListAsync();

    public async Task ReloadAsync(Order model)
    {
        if (model != null && _context.Entry(model).State != EntityState.Detached)
            await _context.Entry(model).ReloadAsync();
    }

    public async Task ClearAppliedAsync(long orderId, DateTime now)
    {
        await _context.Orders
            .Where(x => x.OrderId == orderId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.AppliedAt, (DateTime?)null)
                .SetProperty(x => x.UpdatedAt, now));
    }

    public async Task<bool> TryTransitionStatusAsync(long orderId, short expected, short next, DateTime now)
    {
        var from = (OrderPaymentStatus)expected;
        var to = (OrderPaymentStatus)next;
        var rows = await _context.Orders
            .Where(x => x.OrderId == orderId && x.PaymentStatus == from)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.PaymentStatus, to)
                .SetProperty(x => x.UpdatedAt, now));
        return rows == 1;
    }
}
