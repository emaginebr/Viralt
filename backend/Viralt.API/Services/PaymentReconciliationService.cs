using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Viralt.Domain.Interfaces.Services;

namespace Viralt.API.Services;

/// <summary>
/// Background reconciliation of the payments (feature 017, skill <c>pagamento-asaas</c> "Conciliação"),
/// modeled on <see cref="AccessTokenExpiryNoticeService"/>: first run 1 min after the start, then every
/// 10 minutes (pending orders read again at the provider, scheduled renewals applied, ended plans back to
/// free) and once a day from 06:00 UTC (provider charges without an order, next due date and value
/// re-applied, second overdue notice). Each item runs in its own DI scope with its own error handling;
/// the database guards every effect, so several replicas never repeat a plan change or an e-mail.
/// </summary>
public class PaymentReconciliationService : BackgroundService
{
    public static readonly TimeSpan FIRST_RUN_DELAY = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan INTERVAL = TimeSpan.FromMinutes(10);
    public const int DAILY_HOUR_UTC = 6;
    public const int BATCH_SIZE = 200;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentReconciliationService> _logger;
    private DateOnly? _lastDailyRun;

    public PaymentReconciliationService(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider = null,
        ILogger<PaymentReconciliationService> logger = null)
    {
        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<PaymentReconciliationService>.Instance;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FIRST_RUN_DELAY, _timeProvider, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(INTERVAL, _timeProvider);
        do
        {
            try
            {
                await RunFrequentAsync(stoppingToken);
                var now = _timeProvider.GetUtcNow();
                var today = DateOnly.FromDateTime(now.UtcDateTime);
                if (now.Hour >= DAILY_HOUR_UTC && _lastDailyRun != today)
                {
                    await RunDailyAsync(stoppingToken);
                    _lastDailyRun = today;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // Never stops the API (database down...): tries again in the next round.
                _logger.LogError(ex, "Falha na conciliação dos pagamentos.");
            }
        }
        while (await WaitNextAsync(timer, stoppingToken));
    }

    /// <summary>Round of every 10 minutes. Returns the number of items handled without error.</summary>
    public async Task<int> RunFrequentAsync(CancellationToken cancellationToken = default)
    {
        var handled = 0;
        var enabled = await ReadAsync(s => Task.FromResult(s.PaymentsEnabled));
        if (enabled)
        {
            handled += await ForEachAsync(await ReadAsync(s => s.ListPendingOrderIdsAsync(BATCH_SIZE)),
                (s, id, ct) => s.ReconcileOrderAsync(id, ct), "pedido pendente", cancellationToken);
        }
        handled += await ForEachAsync(await ReadAsync(s => s.ListDueToApplyOrderIdsAsync(BATCH_SIZE)),
            (s, id, ct) => s.ApplyDueOrderAsync(id, ct), "renovação agendada", cancellationToken);
        handled += await ForEachAsync(await ReadAsync(s => s.ListEndedCanceledSubscriptionIdsAsync()),
            (s, id, ct) => s.FinishCanceledSubscriptionAsync(id, ct), "assinatura cancelada", cancellationToken);
        handled += await ForEachAsync(await ReadAsync(s => s.ListExpiredPlanUserIdsAsync(BATCH_SIZE)),
            (s, id, ct) => s.ExpirePlanAsync(id, ct), "plano vencido", cancellationToken);
        return handled;
    }

    /// <summary>Daily round of the subscriptions in force.</summary>
    public async Task<int> RunDailyAsync(CancellationToken cancellationToken = default) =>
        await ForEachAsync(await ReadAsync(s => s.ListInForceSubscriptionIdsAsync(int.MaxValue)),
            (s, id, ct) => s.ReconcileSubscriptionDailyAsync(id, ct), "assinatura", cancellationToken);

    private async Task<T> ReadAsync<T>(Func<IPaymentReconciliationService, Task<T>> read)
    {
        using var scope = _scopeFactory.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<IPaymentReconciliationService>());
    }

    private async Task<int> ForEachAsync(IEnumerable<long> ids,
        Func<IPaymentReconciliationService, long, CancellationToken, Task> step, string label, CancellationToken cancellationToken)
    {
        var handled = 0;
        foreach (var id in ids)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var scope = _scopeFactory.CreateScope();
                await step(scope.ServiceProvider.GetRequiredService<IPaymentReconciliationService>(), id, cancellationToken);
                handled++;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha na conciliação ({Label} {Id}); tenta de novo na próxima rodada.", label, id);
            }
        }
        return handled;
    }

    private static async Task<bool> WaitNextAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
