using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Applies the payments (feature 017, skill <c>pagamento-asaas</c> "Aplicação do pagamento"). Rules:
/// <list type="bullet">
/// <item>the charge is always read again at the provider (<c>GET payments/{id}</c>): the body of a notice is never trusted;</item>
/// <item>status <c>CONFIRMED</c>/<c>RECEIVED</c> <b>and</b> amount equal to <see cref="Order.Amount"/> release the
/// plan; a different amount moves the order to <c>review</c> and releases nothing;</item>
/// <item>the plan is applied once: <c>TryMarkApplied</c> (conditional UPDATE on <c>applied_at</c>) inside a
/// transaction with the subscription and <c>users.plan_key/plan_renews_at</c>, so the webhook, the polling and
/// the reconciliation of several replicas never apply it twice;</item>
/// <item>status transitions are conditional (final states never go back);</item>
/// <item>the cache of the effective plan is invalidated whenever the plan changes;</item>
/// <item>logs carry only ids, status and amounts (never card data, CPF/CNPJ or e-mail).</item>
/// </list>
/// </summary>
public class PaymentApplyService : IPaymentApplyService
{
    private readonly IAsaasAppService _gateway;
    private readonly IOrderRepository<Order> _orders;
    private readonly ISubscriptionRepository<Subscription> _subscriptions;
    private readonly IUserRepository<User> _users;
    private readonly ISavedCardRepository<UserSavedCard> _savedCards;
    private readonly IPlanService _planService;
    private readonly IEmailNotificationService _emails;
    private readonly IUnitOfWork _unitOfWork;
    private readonly PaymentSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<PaymentApplyService> _logger;

    public PaymentApplyService(
        IAsaasAppService gateway,
        IOrderRepository<Order> orders,
        ISubscriptionRepository<Subscription> subscriptions,
        IUserRepository<User> users,
        ISavedCardRepository<UserSavedCard> savedCards,
        IPlanService planService,
        IEmailNotificationService emails,
        IUnitOfWork unitOfWork = null,
        IOptions<PaymentSettings> settings = null,
        TimeProvider timeProvider = null,
        ILogger<PaymentApplyService> logger = null)
    {
        _gateway = gateway;
        _orders = orders;
        _subscriptions = subscriptions;
        _users = users;
        _savedCards = savedCards;
        _planService = planService;
        _emails = emails;
        _unitOfWork = unitOfWork;
        _settings = settings?.Value ?? new PaymentSettings();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
    }

    public async Task<string> ProcessAsync(Order order, string eventName = null, CancellationToken cancellationToken = default)
    {
        if (order == null || string.IsNullOrWhiteSpace(order.GatewayPaymentId))
            return PaymentEvent.RESULT_IGNORED;

        var now = DbClock.UtcNow(_timeProvider);
        var payment = await _gateway.GetPaymentAsync(order.GatewayPaymentId, cancellationToken);
        await TouchCheckedAsync(order, now);

        if (payment == null || payment.Deleted)
        {
            if (await TransitionAsync(order, OrderPaymentStatus.Pending, OrderPaymentStatus.Canceled, now))
                await OnUnpaidAsync(order, now, cancellationToken);
            return PaymentEvent.RESULT_IGNORED;
        }

        // The refusals of the card exist only as events (the charge itself stays PENDING).
        if (eventName is AsaasWebhookEvents.PAYMENT_CREDIT_CARD_CAPTURE_REFUSED or AsaasWebhookEvents.PAYMENT_REPROVED_BY_RISK_ANALYSIS)
        {
            if (await TransitionAsync(order, OrderPaymentStatus.Pending, OrderPaymentStatus.Refused, now))
                await OnUnpaidAsync(order, now, cancellationToken);
            return PaymentEvent.RESULT_IGNORED;
        }

        switch (payment.Status)
        {
            case AsaasPaymentStatus.CONFIRMED:
            case AsaasPaymentStatus.RECEIVED:
            case AsaasPaymentStatus.RECEIVED_IN_CASH:
                if (payment.Value != order.Amount)
                {
                    if (await TransitionAsync(order, OrderPaymentStatus.Pending, OrderPaymentStatus.Review, now))
                        _logger?.LogWarning("Pagamento com valor divergente: pedido {OrderId}, esperado {Expected}, recebido {Received}; em revisão.",
                            order.OrderId, order.Amount, payment.Value);
                    return PaymentEvent.RESULT_AMOUNT_MISMATCH;
                }
                return await MarkPaidAndApplyAsync(order, payment, now, cancellationToken);

            case AsaasPaymentStatus.OVERDUE:
                if (order.Kind == Order.KIND_RENEWAL)
                {
                    await MarkSubscriptionOverdueAsync(order, now);
                    return PaymentEvent.RESULT_IGNORED;
                }
                if (await TransitionAsync(order, OrderPaymentStatus.Pending, OrderPaymentStatus.Expired, now))
                    await OnUnpaidAsync(order, now, cancellationToken);
                return PaymentEvent.RESULT_IGNORED;

            case AsaasPaymentStatus.REFUNDED:
            case AsaasPaymentStatus.REFUND_REQUESTED:
            case AsaasPaymentStatus.REFUND_IN_PROGRESS:
            case AsaasPaymentStatus.CHARGEBACK_REQUESTED:
            case AsaasPaymentStatus.CHARGEBACK_DISPUTE:
            case AsaasPaymentStatus.AWAITING_CHARGEBACK_REVERSAL:
                await RefundAsync(order, now, cancellationToken);
                return PaymentEvent.RESULT_IGNORED;

            default:
                // PENDING, AWAITING_RISK_ANALYSIS…: nothing to do yet.
                return PaymentEvent.RESULT_IGNORED;
        }
    }

    public async Task<bool> ApplyDueAsync(Order order, CancellationToken cancellationToken = default)
    {
        if (order == null || order.PaymentStatus != OrderPaymentStatus.Paid || order.AppliedAt.HasValue)
            return false;
        var now = DbClock.UtcNow(_timeProvider);
        if (order.ApplyAt.HasValue && order.ApplyAt.Value > now)
            return false;
        return await ApplyAsync(order, now, cancellationToken) == PaymentEvent.RESULT_APPLIED;
    }

    public async Task<Order> EnsureSubscriptionOrderAsync(Subscription subscription, AsaasPaymentInfo payment, CancellationToken cancellationToken = default)
    {
        if (subscription == null || payment == null || string.IsNullOrWhiteSpace(payment.Id) || payment.Deleted)
            return null;

        var existing = await _orders.GetByGatewayPaymentIdAsync(payment.Id);
        if (existing != null)
            return existing;

        var now = DbClock.UtcNow(_timeProvider);
        var method = MethodOf(payment.BillingType) ?? subscription.PaymentMethod;

        // First charge of a subscription (or upgrade) created before the provider generated it.
        var first = (await _orders.ListPendingBySubscriptionAsync(subscription.SubscriptionId))
            .FirstOrDefault(o => string.IsNullOrWhiteSpace(o.GatewayPaymentId) && o.Kind != Order.KIND_RENEWAL);
        if (first != null)
        {
            first.GatewayPaymentId = payment.Id;
            first.DueDate = DueDateOf(payment) ?? first.DueDate;
            first.UpdatedAt = now;
            await FillChargeDataAsync(first, cancellationToken);
            await _orders.UpdateAsync(first);
            return first;
        }

        if (subscription.Status is not (SubscriptionStatus.Active or SubscriptionStatus.Overdue))
            return null;

        // Renewal: the amount says which plan it pays (scheduled downgrade, current plan or neither → review).
        var scheduled = PlanCatalog.Find(subscription.ScheduledPlanKey);
        var current = PlanCatalog.Get(subscription.PlanKey);
        string planKey;
        var status = OrderPaymentStatus.Pending;
        if (scheduled != null && scheduled.Price == payment.Value)
            planKey = scheduled.Key;
        else if (current.Price == payment.Value || subscription.Value == payment.Value)
            planKey = current.Key;
        else
        {
            planKey = current.Key;
            status = OrderPaymentStatus.Review;
            _logger?.LogWarning("Cobrança de renovação com valor fora dos planos: assinatura {SubscriptionId}, valor {Value}; em revisão.",
                subscription.SubscriptionId, payment.Value);
        }

        var order = new Order
        {
            UserId = subscription.UserId,
            SubscriptionId = subscription.SubscriptionId,
            Kind = Order.KIND_RENEWAL,
            PlanKey = planKey,
            BillingCycle = Subscription.CYCLE_MONTHLY,
            ListAmount = payment.Value,
            ProrationCredit = 0m,
            Amount = payment.Value,
            PaymentMethod = method,
            PaymentStatus = status,
            GatewayPaymentId = payment.Id,
            CardBrand = method == PaymentMethods.CREDIT_CARD ? subscription.CardBrand : null,
            CardLast4 = method == PaymentMethods.CREDIT_CARD ? subscription.CardLast4 : null,
            DueDate = DueDateOf(payment),
            CreatedAt = now,
            UpdatedAt = now
        };
        try
        {
            await FillChargeDataAsync(order, cancellationToken);
            await _orders.InsertAsync(order);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Unique indexes: the same charge (concurrent notice) or another pending renewal of the account.
            var again = await _orders.GetByGatewayPaymentIdAsync(payment.Id);
            if (again != null)
                return again;
            _logger?.LogWarning(ex, "Não foi possível registrar a cobrança de renovação da assinatura {SubscriptionId}.", subscription.SubscriptionId);
            return null;
        }

        if (status == OrderPaymentStatus.Pending && method is PaymentMethods.PIX or PaymentMethods.BOLETO)
        {
            var user = await _users.GetByIdAsync(order.UserId);
            if (user != null)
                await _emails.SendPaymentPendingAsync(user, order, PlanCatalog.Get(order.PlanKey).Name);
        }
        return order;
    }

    private async Task<string> MarkPaidAndApplyAsync(Order order, AsaasPaymentInfo payment, DateTime now, CancellationToken cancellationToken)
    {
        if (order.PaymentStatus != OrderPaymentStatus.Paid
            && !await TransitionAsync(order, OrderPaymentStatus.Pending, OrderPaymentStatus.Paid, now))
        {
            if (order.PaymentStatus != OrderPaymentStatus.Paid)
                return PaymentEvent.RESULT_IGNORED;
        }

        if (!order.PaidAt.HasValue)
        {
            order.PaidAt = now;
            if (order.PaymentMethod == PaymentMethods.CREDIT_CARD && payment.CreditCard != null)
            {
                order.CardBrand ??= Trim(payment.CreditCard.CreditCardBrand, 20);
                order.CardLast4 ??= Last4(payment.CreditCard.CreditCardNumber);
            }
            order.UpdatedAt = now;
            await _orders.UpdateAsync(order);
        }

        if (order.AppliedAt.HasValue)
            return PaymentEvent.RESULT_IGNORED;

        // Renewal with a scheduled downgrade paid before the due date: applied at the end of the period.
        if (order.Kind == Order.KIND_RENEWAL && order.SubscriptionId.HasValue)
        {
            var subscription = await _subscriptions.GetByIdAsync(order.SubscriptionId.Value);
            if (subscription?.CurrentPeriodEnd is { } periodEnd && periodEnd > now
                && !string.Equals(order.PlanKey, subscription.PlanKey, StringComparison.OrdinalIgnoreCase))
            {
                if (!order.ApplyAt.HasValue)
                {
                    order.ApplyAt = periodEnd;
                    order.UpdatedAt = now;
                    await _orders.UpdateAsync(order);
                }
                return PaymentEvent.RESULT_APPLIED;
            }
        }

        return await ApplyAsync(order, now, cancellationToken);
    }

    /// <summary>Releases the plan of a paid order, once (TryMarkApplied in the same transaction as the effects).</summary>
    private async Task<string> ApplyAsync(Order order, DateTime now, CancellationToken cancellationToken)
    {
        var user = await _users.GetByIdAsync(order.UserId);
        if (user == null)
            return PaymentEvent.RESULT_IGNORED;

        var subscription = order.SubscriptionId.HasValue ? await _subscriptions.GetByIdAsync(order.SubscriptionId.Value) : null;
        var plan = PlanCatalog.Get(order.PlanKey);
        var periodDays = _settings.EffectivePlanPeriodDays;

        // Renewal paid on time continues the period; first charge and upgrade start at the confirmation.
        DateTime? previousEnd = order.Kind == Order.KIND_RENEWAL ? (subscription?.CurrentPeriodEnd ?? user.PlanRenewsAt) : null;
        var period = PlanPeriod.Compute(now, previousEnd, periodDays);

        Subscription replaced = null;
        using (var transaction = _unitOfWork?.BeginTransaction())
        {
            if (!await _orders.TryMarkAppliedAsync(order.OrderId, now))
            {
                transaction?.Rollback();
                return PaymentEvent.RESULT_IGNORED;
            }

            if (subscription != null)
            {
                if (order.Kind != Order.KIND_RENEWAL)
                {
                    var inForce = await _subscriptions.GetInForceByUserAsync(user.UserId);
                    if (inForce != null && inForce.SubscriptionId != subscription.SubscriptionId)
                    {
                        // Unique "one subscription in force per account": the old one leaves before the new one enters.
                        inForce.Status = SubscriptionStatus.Replaced;
                        inForce.ScheduledPlanKey = null;
                        inForce.CancelAtPeriodEnd = false;
                        inForce.EndsAt = now;
                        inForce.UpdatedAt = now;
                        await _subscriptions.UpdateAsync(inForce);
                        replaced = inForce;
                    }
                }
                else if (!string.Equals(subscription.PlanKey, order.PlanKey, StringComparison.OrdinalIgnoreCase))
                {
                    // Scheduled downgrade reached with the renewal of the new plan.
                    subscription.PlanKey = plan.Key;
                    subscription.ScheduledPlanKey = null;
                }

                subscription.Status = SubscriptionStatus.Active;
                subscription.Value = plan.Price;
                subscription.CurrentPeriodStart = period.Start;
                subscription.CurrentPeriodEnd = period.End;
                subscription.NextDueDate = period.End;
                subscription.OverdueSince = null;
                subscription.OverdueNotices = 0;
                if (order.PaymentMethod == PaymentMethods.CREDIT_CARD && !string.IsNullOrWhiteSpace(order.CardLast4))
                {
                    subscription.CardBrand = order.CardBrand;
                    subscription.CardLast4 = order.CardLast4;
                }
                subscription.UpdatedAt = now;
                await _subscriptions.UpdateAsync(subscription);
            }

            await _users.SetPlanAsync(user.UserId, plan.Key, period.End);
            transaction?.Commit();
        }

        _planService?.Invalidate(user.UserId);
        _logger?.LogInformation("Pagamento aplicado: pedido {OrderId}, usuário {UserId}, plano {PlanKey}.", order.OrderId, user.UserId, plan.Key);

        if (replaced != null)
            await RetireReplacedAsync(replaced, now, cancellationToken);
        if (subscription != null)
            await RepositionAsync(subscription, period, cancellationToken);

        user.PlanKey = plan.Key;
        user.PlanRenewsAt = period.End;
        await _emails.SendPaymentConfirmedAsync(user, order, plan.Name, period.End);
        return PaymentEvent.RESULT_APPLIED;
    }

    /// <summary>
    /// Next charge of the provider = last covered day (30-day period) with the full value of the plan (the
    /// upgrade discount is only for the first charge). Failure only logs: the daily routine re-applies.
    /// </summary>
    private async Task RepositionAsync(Subscription subscription, PlanPeriodResult period, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
            return;
        try
        {
            await _gateway.UpdateSubscriptionAsync(subscription.GatewaySubscriptionId, new AsaasSubscriptionUpdateRequest
            {
                NextDueDate = PlanPeriod.ToProviderDate(period.DueDate),
                Value = subscription.Value,
                UpdatePendingPayments = true
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Não foi possível reposicionar a próxima cobrança da assinatura {SubscriptionId}.", subscription.SubscriptionId);
        }
    }

    /// <summary>The replaced subscription stops being charged (provider subscription deleted, pending renewals canceled).</summary>
    private async Task RetireReplacedAsync(Subscription replaced, DateTime now, CancellationToken cancellationToken)
    {
        foreach (var pending in await _orders.ListPendingBySubscriptionAsync(replaced.SubscriptionId))
            await TransitionAsync(pending, OrderPaymentStatus.Pending, OrderPaymentStatus.Canceled, now);

        if (string.IsNullOrWhiteSpace(replaced.GatewaySubscriptionId))
            return;
        try
        {
            await _gateway.DeleteSubscriptionAsync(replaced.GatewaySubscriptionId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Não foi possível encerrar no provedor a assinatura substituída {SubscriptionId}.", replaced.SubscriptionId);
        }
    }

    /// <summary>Renewal overdue: subscription Overdue (plan kept during the tolerance) + first notice, once.</summary>
    private async Task MarkSubscriptionOverdueAsync(Order order, DateTime now)
    {
        if (!order.SubscriptionId.HasValue)
            return;
        var subscription = await _subscriptions.GetByIdAsync(order.SubscriptionId.Value);
        if (subscription == null || !subscription.IsInForce)
            return;

        if (subscription.Status == SubscriptionStatus.Active)
        {
            subscription.Status = SubscriptionStatus.Overdue;
            subscription.OverdueSince ??= now;
            subscription.UpdatedAt = now;
            await _subscriptions.UpdateAsync(subscription);
        }

        if (subscription.OverdueNotices == 0 && await _subscriptions.TryAdvanceOverdueNoticeAsync(subscription.SubscriptionId, 0, now))
        {
            var user = await _users.GetByIdAsync(subscription.UserId);
            if (user != null)
                await _emails.SendPaymentOverdueAsync(user, PlanCatalog.Get(subscription.PlanKey).Name, order.Amount,
                    GraceUntil(user.PlanRenewsAt), reminder: false);
        }
    }

    /// <summary>Refund or chargeback: the order is refunded and what is left of the plan is taken back.</summary>
    private async Task RefundAsync(Order order, DateTime now, CancellationToken cancellationToken)
    {
        var wasPaid = order.PaymentStatus == OrderPaymentStatus.Paid;
        if (!await TransitionAsync(order, OrderPaymentStatus.Paid, OrderPaymentStatus.Refunded, now)
            && !await TransitionAsync(order, OrderPaymentStatus.Pending, OrderPaymentStatus.Refunded, now))
            return;

        _logger?.LogWarning("Pagamento estornado: pedido {OrderId}, usuário {UserId}.", order.OrderId, order.UserId);
        if (!wasPaid || !order.AppliedAt.HasValue)
            return;

        var user = await _users.GetByIdAsync(order.UserId);
        if (user == null)
            return;

        if (order.SubscriptionId.HasValue)
        {
            var subscription = await _subscriptions.GetByIdAsync(order.SubscriptionId.Value);
            if (subscription != null && subscription.IsInForce)
            {
                subscription.Status = SubscriptionStatus.Canceled;
                subscription.CanceledAt = now;
                subscription.EndsAt = now;
                subscription.ScheduledPlanKey = null;
                subscription.UpdatedAt = now;
                await _subscriptions.UpdateAsync(subscription);
                if (!string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
                {
                    try { await _gateway.DeleteSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken); }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger?.LogWarning(ex, "Não foi possível encerrar no provedor a assinatura estornada {SubscriptionId}.", subscription.SubscriptionId);
                    }
                }
            }
        }

        if (string.Equals(user.PlanKey, order.PlanKey, StringComparison.OrdinalIgnoreCase))
        {
            await _users.SetPlanAsync(user.UserId, PlanCatalog.FREE, null);
            _planService?.Invalidate(user.UserId);
        }
    }

    /// <summary>
    /// Charge ended without payment: the first charge fails its subscription; the card saved by this order
    /// is removed when it is still the same card (skill "Quando o cartão é apagado").
    /// </summary>
    private async Task OnUnpaidAsync(Order order, DateTime now, CancellationToken cancellationToken)
    {
        if (order.SavedCardOnOrder)
        {
            var card = await _savedCards.GetByUserAsync(order.UserId);
            if (card != null && card.UpdatedAt <= order.CreatedAt.AddMinutes(5)
                && string.Equals(card.Last4, order.CardLast4, StringComparison.Ordinal)
                && string.Equals(card.Brand, order.CardBrand, StringComparison.OrdinalIgnoreCase))
                await _savedCards.DeleteByUserAsync(order.UserId);
        }

        if (order.Kind == Order.KIND_RENEWAL || !order.SubscriptionId.HasValue)
            return;
        var subscription = await _subscriptions.GetByIdAsync(order.SubscriptionId.Value);
        if (subscription == null || subscription.Status != SubscriptionStatus.Pending)
            return;

        subscription.Status = SubscriptionStatus.Failed;
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);
        if (string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
            return;
        try
        {
            await _gateway.DeleteSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Não foi possível encerrar no provedor a assinatura sem pagamento {SubscriptionId}.", subscription.SubscriptionId);
        }
    }

    /// <summary>PIX QR Code / boleto digitable line of the order (failures only log: the polling fills them later).</summary>
    public async Task FillChargeDataAsync(Order order, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(order.GatewayPaymentId))
            return;
        try
        {
            if (order.PaymentMethod == PaymentMethods.PIX && string.IsNullOrWhiteSpace(order.PixPayload))
            {
                var pix = await _gateway.GetPixQrCodeAsync(order.GatewayPaymentId, cancellationToken);
                order.PixPayload = pix?.Payload;
                order.PixQrImage = pix?.EncodedImage;
            }
            else if (order.PaymentMethod == PaymentMethods.BOLETO && string.IsNullOrWhiteSpace(order.BoletoDigitableLine))
            {
                var boleto = await _gateway.GetBoletoAsync(order.GatewayPaymentId, cancellationToken);
                order.BoletoDigitableLine = Trim(boleto?.IdentificationField, 100);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Não foi possível ler os dados de pagamento do pedido {OrderId}.", order.OrderId);
        }
    }

    private async Task<bool> TransitionAsync(Order order, OrderPaymentStatus expected, OrderPaymentStatus next, DateTime now)
    {
        if (order.PaymentStatus != expected)
            return false;
        if (!await _orders.TryTransitionStatusAsync(order.OrderId, (short)expected, (short)next, now))
        {
            await _orders.ReloadAsync(order);
            return false;
        }
        order.PaymentStatus = next;
        order.UpdatedAt = now;
        return true;
    }

    private async Task TouchCheckedAsync(Order order, DateTime now)
    {
        order.StatusCheckedAt = now;
        await _orders.UpdateAsync(order);
    }

    private DateTime? GraceUntil(DateTime? planRenewsAt) =>
        planRenewsAt?.AddDays(_settings.EffectiveGraceDays);

    internal static string MethodOf(string billingType) => billingType switch
    {
        AsaasBillingType.PIX => PaymentMethods.PIX,
        AsaasBillingType.BOLETO => PaymentMethods.BOLETO,
        AsaasBillingType.CREDIT_CARD => PaymentMethods.CREDIT_CARD,
        _ => null
    };

    internal static DateTime? DueDateOf(AsaasPaymentInfo payment)
    {
        var date = PlanPeriod.ParseProviderDate(payment?.DueDate);
        return date.HasValue ? PlanPeriod.EndOfLocalDayUtc(date.Value) : null;
    }

    private static string Last4(string number)
    {
        if (string.IsNullOrWhiteSpace(number))
            return null;
        var digits = new string(number.Where(char.IsDigit).ToArray());
        return digits.Length >= 4 ? digits[^4..] : null;
    }

    private static string Trim(string value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length > max ? value[..max] : value);
}
