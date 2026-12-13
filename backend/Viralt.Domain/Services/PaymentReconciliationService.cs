using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Steps of the payment reconciliation (feature 017, skill <c>pagamento-asaas</c> "Conciliação"). Every
/// effect is guarded by the database: <c>TryMarkApplied</c>, conditional status transitions,
/// <c>TryResetExpiredPlan</c> (one "plan-downgraded" e-mail) and <c>TryAdvanceOverdueNotice</c> (one
/// reminder), so several replicas and restarts never repeat an e-mail nor a plan change.
/// </summary>
public class PaymentReconciliationService : IPaymentReconciliationService
{
    /// <summary>Pending orders are read again at the provider after this age.</summary>
    public static readonly TimeSpan PENDING_MIN_AGE = TimeSpan.FromMinutes(5);

    private readonly IAsaasAppService _gateway;
    private readonly IOrderRepository<Order> _orders;
    private readonly ISubscriptionRepository<Subscription> _subscriptions;
    private readonly IUserRepository<User> _users;
    private readonly IPaymentApplyService _apply;
    private readonly IPlanService _planService;
    private readonly IEmailNotificationService _emails;
    private readonly AsaasSettings _gatewaySettings;
    private readonly PaymentSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentReconciliationService> _logger;

    public PaymentReconciliationService(
        IAsaasAppService gateway,
        IOrderRepository<Order> orders,
        ISubscriptionRepository<Subscription> subscriptions,
        IUserRepository<User> users,
        IPaymentApplyService apply,
        IPlanService planService,
        IEmailNotificationService emails,
        IOptions<AsaasSettings> gatewaySettings = null,
        IOptions<PaymentSettings> settings = null,
        TimeProvider timeProvider = null,
        ILogger<PaymentReconciliationService> logger = null)
    {
        _gateway = gateway;
        _orders = orders;
        _subscriptions = subscriptions;
        _users = users;
        _apply = apply;
        _planService = planService;
        _emails = emails;
        _gatewaySettings = gatewaySettings?.Value ?? new AsaasSettings();
        _settings = settings?.Value ?? new PaymentSettings();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
    }

    public bool PaymentsEnabled => _gatewaySettings.IsConfigured;

    private DateTime Now() => DbClock.UtcNow(_timeProvider);

    public async Task<List<long>> ListPendingOrderIdsAsync(int take) =>
        (await _orders.ListPendingAsync(Now() - PENDING_MIN_AGE, take)).Select(o => o.OrderId).ToList();

    public async Task ReconcileOrderAsync(long orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orders.GetByIdAsync(orderId);
        if (order == null || order.PaymentStatus != OrderPaymentStatus.Pending || !PaymentsEnabled)
            return;

        if (string.IsNullOrWhiteSpace(order.GatewayPaymentId))
        {
            // First charge of a subscription not linked yet: look for it at the provider.
            if (!order.SubscriptionId.HasValue)
                return;
            var subscription = await _subscriptions.GetByIdAsync(order.SubscriptionId.Value);
            if (string.IsNullOrWhiteSpace(subscription?.GatewaySubscriptionId))
                return;
            var charges = await _gateway.ListSubscriptionPaymentsAsync(subscription.GatewaySubscriptionId, cancellationToken);
            var first = charges.Where(c => !c.Deleted && !string.IsNullOrWhiteSpace(c.Id))
                .OrderBy(c => c.DueDate, StringComparer.Ordinal).FirstOrDefault();
            if (first == null)
                return;
            order = await _apply.EnsureSubscriptionOrderAsync(subscription, first, cancellationToken);
            if (order == null || string.IsNullOrWhiteSpace(order.GatewayPaymentId))
                return;
        }

        await _apply.ProcessAsync(order, null, cancellationToken);
    }

    public async Task<List<long>> ListDueToApplyOrderIdsAsync(int take) =>
        (await _orders.ListDueToApplyAsync(Now(), take)).Select(o => o.OrderId).ToList();

    public async Task ApplyDueOrderAsync(long orderId, CancellationToken cancellationToken = default)
    {
        var order = await _orders.GetByIdAsync(orderId);
        if (order != null)
            await _apply.ApplyDueAsync(order, cancellationToken);
    }

    public async Task<List<long>> ListEndedCanceledSubscriptionIdsAsync() =>
        (await _subscriptions.ListPeriodEndedAsync(Now()))
            .Where(s => s.CancelAtPeriodEnd)
            .Select(s => s.SubscriptionId)
            .ToList();

    public async Task<List<long>> ListExpiredPlanUserIdsAsync(int take) =>
        await _users.ListExpiredPaidPlanUserIdsAsync(Now().AddDays(-_settings.EffectiveGraceDays), take);

    public async Task FinishCanceledSubscriptionAsync(long subscriptionId, CancellationToken cancellationToken = default)
    {
        var subscription = await _subscriptions.GetByIdAsync(subscriptionId);
        if (subscription == null || !subscription.CancelAtPeriodEnd || !subscription.IsInForce)
            return;
        var now = Now();
        if (subscription.CurrentPeriodEnd.HasValue && subscription.CurrentPeriodEnd.Value > now)
            return;

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.EndsAt ??= now;
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);

        // Canceled: no tolerance, the plan ends with the paid period.
        await ResetPlanAsync(subscription.UserId, now);
    }

    public async Task ExpirePlanAsync(long userId, CancellationToken cancellationToken = default)
    {
        var now = Now();
        var subscription = await _subscriptions.GetInForceByUserAsync(userId);
        // Without a subscription charging, the plan ends with the coverage; otherwise after the tolerance.
        var cutoff = subscription == null || subscription.CancelAtPeriodEnd ? now : now.AddDays(-_settings.EffectiveGraceDays);
        await ResetPlanAsync(userId, cutoff);
    }

    private async Task ResetPlanAsync(long userId, DateTime cutoff)
    {
        var user = await _users.GetByIdAsync(userId);
        if (user == null || string.Equals(user.PlanKey, PlanCatalog.FREE, StringComparison.OrdinalIgnoreCase))
            return;
        var previous = PlanCatalog.Get(user.PlanKey);
        if (!await _users.TryResetExpiredPlanAsync(userId, user.PlanKey, cutoff))
            return;

        _planService.Invalidate(userId);
        _logger?.LogInformation("Conta {UserId} voltou ao plano gratuito (fim da cobertura do plano {PlanKey}).", userId, previous.Key);
        await _emails.SendPlanDowngradedAsync(user, previous.Name);
    }

    public async Task<List<long>> ListInForceSubscriptionIdsAsync(int take) =>
        (await _subscriptions.ListInForceAsync(take)).Select(s => s.SubscriptionId).ToList();

    public async Task ReconcileSubscriptionDailyAsync(long subscriptionId, CancellationToken cancellationToken = default)
    {
        var subscription = await _subscriptions.GetByIdAsync(subscriptionId);
        if (subscription == null || !subscription.IsInForce)
            return;
        var now = Now();

        if (PaymentsEnabled && !subscription.CancelAtPeriodEnd && !string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
        {
            // 1) Open charges of the provider without an order (missed notice).
            var charges = await _gateway.ListSubscriptionPaymentsAsync(subscription.GatewaySubscriptionId, cancellationToken);
            foreach (var charge in charges.Where(c => !c.Deleted
                         && c.Status is AsaasPaymentStatus.PENDING or AsaasPaymentStatus.OVERDUE or AsaasPaymentStatus.AWAITING_RISK_ANALYSIS))
                await _apply.EnsureSubscriptionOrderAsync(subscription, charge, cancellationToken);

            // 2) Next due date and value of the provider (only with no renewal open, which moves them).
            var openRenewal = (await _orders.ListPendingBySubscriptionAsync(subscription.SubscriptionId)).Any();
            if (!openRenewal && subscription.Status == SubscriptionStatus.Active && subscription.CurrentPeriodEnd.HasValue)
                await RealignGatewayAsync(subscription, cancellationToken);
        }

        // 3) Second overdue notice (counted by the database: one e-mail).
        if (subscription.Status == SubscriptionStatus.Overdue && subscription.OverdueSince.HasValue
            && subscription.OverdueNotices == 1
            && subscription.OverdueSince.Value.AddDays(Math.Max(1, _settings.OverdueSecondNoticeDays)) <= now
            && await _subscriptions.TryAdvanceOverdueNoticeAsync(subscription.SubscriptionId, 1, now))
        {
            var user = await _users.GetByIdAsync(subscription.UserId);
            var renewal = (await _orders.ListPendingBySubscriptionAsync(subscription.SubscriptionId)).FirstOrDefault();
            if (user != null)
                await _emails.SendPaymentOverdueAsync(user, PlanCatalog.Get(subscription.PlanKey).Name,
                    renewal?.Amount ?? subscription.Value, user.PlanRenewsAt?.AddDays(_settings.EffectiveGraceDays), reminder: true);
        }
    }

    private async Task RealignGatewayAsync(Subscription subscription, CancellationToken cancellationToken)
    {
        var remote = await _gateway.GetSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken);
        if (remote == null || remote.Deleted)
            return;

        var expectedDate = PlanPeriod.ToProviderDate(PlanPeriod.LocalDate(subscription.CurrentPeriodEnd.Value));
        var expectedValue = PlanCatalog.Find(subscription.ScheduledPlanKey)?.Price ?? subscription.Value;
        if (string.Equals(remote.NextDueDate, expectedDate, StringComparison.Ordinal) && remote.Value == expectedValue)
            return;

        await _gateway.UpdateSubscriptionAsync(subscription.GatewaySubscriptionId, new AsaasSubscriptionUpdateRequest
        {
            NextDueDate = expectedDate,
            Value = expectedValue,
            UpdatePendingPayments = false
        }, cancellationToken);
        _logger?.LogInformation("Próxima cobrança realinhada no provedor: assinatura {SubscriptionId}.", subscription.SubscriptionId);
    }
}
