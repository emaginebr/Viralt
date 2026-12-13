namespace Viralt.Infra.Interfaces.AppServices;

/// <summary>
/// Lock against the double click of the checkout (feature 017, skill <c>pagamento-asaas</c> "Limitações
/// conhecidas"): valid across every API replica (PostgreSQL advisory lock). One lock per account.
/// </summary>
public interface IPaymentLockAppService
{
    /// <summary>
    /// Tries to take the billing lock of <paramref name="userId"/> without waiting. Returns the handle to
    /// dispose (releases the lock) or <c>null</c> when another request holds it.
    /// </summary>
    Task<IAsyncDisposable> TryAcquireAsync(long userId, CancellationToken cancellationToken = default);
}
