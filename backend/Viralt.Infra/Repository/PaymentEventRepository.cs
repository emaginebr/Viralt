using Microsoft.EntityFrameworkCore;
using Npgsql;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Infra.Repository;

public class PaymentEventRepository : IPaymentEventRepository<PaymentEvent>
{
    private readonly ViraltContext _context;

    public PaymentEventRepository(ViraltContext context)
    {
        _context = context;
    }

    public async Task<bool> TryInsertAsync(PaymentEvent model)
    {
        _context.PaymentEvents.Add(model);
        try
        {
            await _context.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Same gateway_event_id already recorded: the notice is a duplicate (idempotent webhook).
            _context.Entry(model).State = EntityState.Detached;
            return false;
        }
    }

    public async Task MarkProcessedAsync(long paymentEventId, string result, DateTime now)
    {
        await _context.PaymentEvents
            .Where(x => x.PaymentEventId == paymentEventId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Result, result)
                .SetProperty(x => x.ProcessedAt, now));
    }
}
