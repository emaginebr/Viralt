using FluentValidation;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.Domain.Validators;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Plans, subscription and payments of the account (feature 017, skill <c>pagamento-asaas</c>,
/// specs/017-asaas-plans/contracts/api-billing.md). Security rules:
/// <list type="bullet">
/// <item>card number and CVV only travel to the provider inside the request and are discarded; only the
/// provider token, encrypted with <see cref="ISecretProtector"/> (AES-GCM), the brand and the last 4 digits stay;</item>
/// <item>amounts are always computed on the server (proportional credit of the upgrade included);</item>
/// <item>the plan is released only by <see cref="IPaymentApplyService"/> (provider read again, amount checked);</item>
/// <item>one billing action at a time per account (<see cref="IPaymentLockAppService"/>, every replica) plus the
/// unique index "one pending order per account and kind";</item>
/// <item>fixed messages (<see cref="BillingMessages"/>): the provider name, its ids and messages never reach the user;</item>
/// <item>logs carry ids and status only.</item>
/// </list>
/// </summary>
public class BillingService : IBillingService
{
    public const int DEFAULT_TAKE = 20;
    public const int MAX_TAKE = 100;
    /// <summary>Polling: the provider is read for an order pending for more than this…</summary>
    public static readonly TimeSpan POLL_MIN_AGE = TimeSpan.FromMinutes(1);
    /// <summary>…at most once per this interval (<c>status_checked_at</c>).</summary>
    public static readonly TimeSpan POLL_INTERVAL = TimeSpan.FromSeconds(30);
    public const string BOLETO_PDF_PATH = "/api/Billing/orders/{0}/boleto.pdf";
    public const string PIX_IMAGE_PREFIX = "data:image/png;base64,";

    private readonly IAsaasAppService _gateway;
    private readonly IUserRepository<User> _users;
    private readonly ISubscriptionRepository<Subscription> _subscriptions;
    private readonly IOrderRepository<Order> _orders;
    private readonly ISavedCardRepository<UserSavedCard> _savedCards;
    private readonly IPlanService _planService;
    private readonly IPlanLimitService _planLimits;
    private readonly IPaymentApplyService _apply;
    private readonly IPaymentLockAppService _lock;
    private readonly ISecretProtector _protector;
    private readonly IEmailNotificationService _emails;
    private readonly IValidator<SubscribeInfo> _subscribeValidator;
    private readonly IValidator<UpdateSubscriptionCardInfo> _cardValidator;
    private readonly IValidator<BillingProfileInfo> _profileValidator;
    private readonly AsaasSettings _gatewaySettings;
    private readonly PaymentSettings _settings;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BillingService> _logger;

    public BillingService(
        IAsaasAppService gateway,
        IUserRepository<User> users,
        ISubscriptionRepository<Subscription> subscriptions,
        IOrderRepository<Order> orders,
        ISavedCardRepository<UserSavedCard> savedCards,
        IPlanService planService,
        IPlanLimitService planLimits,
        IPaymentApplyService apply,
        IPaymentLockAppService paymentLock,
        ISecretProtector protector,
        IEmailNotificationService emails,
        IValidator<SubscribeInfo> subscribeValidator,
        IValidator<UpdateSubscriptionCardInfo> cardValidator,
        IValidator<BillingProfileInfo> profileValidator,
        IOptions<AsaasSettings> gatewaySettings,
        IOptions<PaymentSettings> settings,
        TimeProvider timeProvider = null,
        ILogger<BillingService> logger = null)
    {
        _gateway = gateway;
        _users = users;
        _subscriptions = subscriptions;
        _orders = orders;
        _savedCards = savedCards;
        _planService = planService;
        _planLimits = planLimits;
        _apply = apply;
        _lock = paymentLock;
        _protector = protector;
        _emails = emails;
        _subscribeValidator = subscribeValidator;
        _cardValidator = cardValidator;
        _profileValidator = profileValidator;
        _gatewaySettings = gatewaySettings?.Value ?? new AsaasSettings();
        _settings = settings?.Value ?? new PaymentSettings();
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger;
    }

    public bool PaymentsEnabled => _gatewaySettings.IsConfigured;

    private DateTime Now() => DbClock.UtcNow(_timeProvider);
    private int PeriodDays => _settings.EffectivePlanPeriodDays;

    #region Read

    public async Task<SubscriptionInfo> GetSubscriptionAsync(long userId)
    {
        var user = await RequireUserAsync(userId);
        var plan = await _planService.GetEffectivePlanAsync(userId);
        var subscription = await _subscriptions.GetInForceByUserAsync(userId);
        var pendingSubscription = subscription == null ? await _subscriptions.GetPendingByUserAsync(userId) : null;
        var now = Now();
        // A renewal due beyond the notice window is the next charge, not a pending payment (feature 019).
        var pendingOrder = await GetPendingOrderAsync(userId, now);
        var renewal = subscription == null ? null : await _orders.GetPendingByUserAsync(userId, Order.KIND_RENEWAL);
        if (renewal != null && renewal.SubscriptionId != subscription.SubscriptionId)
            renewal = null;
        var card = await _savedCards.GetByUserAsync(userId);

        var current = subscription ?? pendingSubscription;
        var scheduled = PlanCatalog.Find(subscription?.ScheduledPlanKey);
        var charging = subscription != null && !subscription.CancelAtPeriodEnd;
        var nextCharge = charging ? renewal : null;

        return new SubscriptionInfo
        {
            PlanKey = plan.Key,
            PlanName = plan.Name,
            PlanRenewsAt = plan.IsPaid ? user.PlanRenewsAt : null,
            Status = current == null ? null : StatusOf(current.Status),
            BillingCycle = current?.BillingCycle,
            NextDueDate = nextCharge != null && nextCharge.DueDate.HasValue
                ? nextCharge.DueDate
                : charging ? subscription.NextDueDate ?? subscription.CurrentPeriodEnd : null,
            NextChargeAmount = nextCharge != null
                ? nextCharge.Amount
                : charging ? (scheduled?.Price ?? subscription.Value) : null,
            PaymentMethod = current?.PaymentMethod,
            Card = ToCardInfo(card),
            ScheduledPlanKey = subscription?.ScheduledPlanKey,
            CancelAtPeriodEnd = subscription?.CancelAtPeriodEnd ?? false,
            Overdue = subscription?.Status == SubscriptionStatus.Overdue,
            PendingOrderId = pendingOrder?.OrderId,
            NextChargeOrderId = nextCharge?.OrderId,
            Usage = _planLimits.GetUsage(userId),
            Limits = PlanLimitsInfo.From(plan)
        };
    }

    public async Task<PlanPreviewInfo> PreviewAsync(long userId, string planKey)
    {
        var target = PlanCatalog.Find(planKey) ?? throw new DomainValidationException(PaymentRules.MSG_PLAN);
        var user = await RequireUserAsync(userId);
        var current = await _planService.GetEffectivePlanAsync(userId);
        var subscription = await _subscriptions.GetInForceByUserAsync(userId);
        var now = Now();

        if (string.Equals(target.Key, current.Key, StringComparison.OrdinalIgnoreCase))
            return new PlanPreviewInfo
            {
                PlanKey = target.Key,
                ChangeKind = PlanChangeKinds.SAME,
                ListAmount = target.Price,
                NextChargeAmount = subscription != null && !subscription.CancelAtPeriodEnd ? subscription.Value : null,
                NextChargeDate = subscription != null && !subscription.CancelAtPeriodEnd ? subscription.NextDueDate : null
            };

        if (target.Price > current.Price)
        {
            var quote = await QuoteAsync(user, subscription, target, now);
            return new PlanPreviewInfo
            {
                PlanKey = target.Key,
                ChangeKind = PlanChangeKinds.UPGRADE,
                ListAmount = target.Price,
                ProrationCredit = quote.Credit,
                ProrationDays = quote.Days,
                TotalAmount = quote.Total,
                MinimumApplied = quote.MinimumApplied,
                EffectiveAt = now,
                NextChargeAmount = target.Price,
                NextChargeDate = PlanPeriod.Compute(now, null, PeriodDays).End
            };
        }

        return new PlanPreviewInfo
        {
            PlanKey = target.Key,
            ChangeKind = PlanChangeKinds.DOWNGRADE,
            ListAmount = target.Price,
            TotalAmount = 0m,
            EffectiveAt = user.PlanRenewsAt ?? now,
            NextChargeAmount = target.IsPaid ? target.Price : null,
            NextChargeDate = target.IsPaid ? user.PlanRenewsAt : null
        };
    }

    public async Task<BillingProfileInfo> GetProfileAsync(long userId)
    {
        var user = await RequireUserAsync(userId);
        return ToProfile(user);
    }

    public async Task<SavedCardInfo> GetSavedCardAsync(long userId) =>
        ToCardInfo(await _savedCards.GetByUserAsync(userId));

    public async Task<OrderListResult> ListOrdersAsync(long userId, int skip, int take)
    {
        skip = Math.Max(0, skip);
        take = take <= 0 ? DEFAULT_TAKE : Math.Min(take, MAX_TAKE);
        var page = await _orders.ListByUserAsync(userId, skip, take + 1);
        var now = Now();
        return new OrderListResult
        {
            Sucesso = true,
            Items = page.Take(take).Select(o => new OrderInfo
            {
                OrderId = o.OrderId,
                Kind = o.Kind,
                PlanKey = o.PlanKey,
                Amount = o.Amount,
                PaymentMethod = o.PaymentMethod,
                Status = StatusOf(o.PaymentStatus),
                DueDate = o.DueDate,
                PaidAt = o.PaidAt,
                CreatedAt = o.CreatedAt,
                Upcoming = IsUpcomingRenewal(o, now),
                CanCancel = CanCancel(o)
            }).ToList(),
            HasMore = page.Count > take
        };
    }

    public async Task<PaymentCheckoutInfo> GetOrderPaymentAsync(long userId, long orderId, CancellationToken cancellationToken = default)
    {
        var order = await RequireOrderAsync(userId, orderId);
        if (order.PaymentStatus == OrderPaymentStatus.Pending && PaymentsEnabled)
        {
            var now = Now();
            var due = order.StatusCheckedAt == null || now - order.StatusCheckedAt.Value >= POLL_INTERVAL;
            try
            {
                if (string.IsNullOrWhiteSpace(order.GatewayPaymentId))
                {
                    // First charge of the subscription not generated yet: look for it (throttled).
                    if (due && order.SubscriptionId.HasValue)
                        await AttachFirstChargeAsync(order, now, cancellationToken);
                }
                else
                {
                    if (string.IsNullOrWhiteSpace(order.PixPayload) && string.IsNullOrWhiteSpace(order.BoletoDigitableLine))
                    {
                        await _apply.FillChargeDataAsync(order, cancellationToken);
                        await _orders.UpdateAsync(order);
                    }
                    if (due && now - order.CreatedAt >= POLL_MIN_AGE)
                        await _apply.ProcessAsync(order, null, cancellationToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The screen keeps polling; the reconciliation also reads the provider.
                _logger?.LogWarning(ex, "Falha ao atualizar a situação do pedido {OrderId}.", order.OrderId);
            }
        }
        return ToCheckout(order);
    }

    public async Task<byte[]> GetBoletoPdfAsync(long userId, long orderId, CancellationToken cancellationToken = default)
    {
        var order = await RequireOrderAsync(userId, orderId);
        if (order.PaymentMethod != PaymentMethods.BOLETO)
            throw new DomainValidationException(BillingMessages.NOT_BOLETO);
        if (string.IsNullOrWhiteSpace(order.GatewayPaymentId))
            throw new NotFoundException(BillingMessages.ORDER_NOT_FOUND);
        EnsureEnabled();
        try
        {
            return await _gateway.DownloadBoletoPdfAsync(order.GatewayPaymentId, cancellationToken)
                   ?? throw new NotFoundException(BillingMessages.ORDER_NOT_FOUND);
        }
        catch (AsaasException ex)
        {
            throw MapGatewayError(ex, card: false, savedCard: false, order: null);
        }
    }

    #endregion

    #region Subscribe / upgrade

    public async Task<PaymentCheckoutInfo> SubscribeAsync(long userId, SubscribeInfo input, string remoteIp, CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        Validate(_subscribeValidator, input);

        var target = PlanCatalog.Find(input.PlanKey) ?? throw new DomainValidationException(PaymentRules.MSG_PLAN);
        if (!target.IsPaid)
            throw new DomainValidationException(BillingMessages.FREE_PLAN_NOT_PAYABLE);
        var payment = input.Payment;
        var method = payment.Method.Trim().ToLowerInvariant();
        var isCard = method == PaymentMethods.CREDIT_CARD;

        await using var held = await AcquireAsync(userId, cancellationToken);

        var user = await RequireUserAsync(userId);
        var inForce = await _subscriptions.GetInForceByUserAsync(userId);
        if (inForce != null && string.Equals(inForce.PlanKey, target.Key, StringComparison.OrdinalIgnoreCase))
            throw new DomainValidationException(BillingMessages.SAME_PLAN);
        if (inForce != null && target.Price <= PlanCatalog.Get(inForce.PlanKey).Price)
            throw new DomainValidationException(BillingMessages.DOWNGRADE_USE_PLAN);

        var kind = inForce != null ? Order.KIND_UPGRADE : Order.KIND_SUBSCRIPTION;
        var pending = await GetPendingOrderAsync(userId, null, Order.KIND_SUBSCRIPTION, Order.KIND_UPGRADE);
        if (pending != null)
        {
            if (!isCard && string.Equals(pending.PlanKey, target.Key, StringComparison.OrdinalIgnoreCase) && pending.PaymentMethod == method)
                throw new BillingException(409, BillingCodes.PAYMENT_PENDING, BillingMessages.PAYMENT_PENDING) { Payment = ToCheckout(pending) };
            throw new BillingException(409, BillingCodes.SUBSCRIPTION_PENDING, BillingMessages.SUBSCRIPTION_PENDING) { PendingOrderId = pending.OrderId };
        }

        // Saved card: checked before anything is created (400 saved_card_unavailable).
        UserSavedCard savedCard = null;
        string savedToken = null;
        if (isCard && payment.UseSavedCard)
            (savedCard, savedToken) = await RequireSavedCardAsync(userId, user.GatewayCustomerId);

        var customerId = await EnsureCustomerAsync(user, isCard ? payment.CreditCardHolder : null, cancellationToken);
        if (savedCard != null && !string.Equals(savedCard.GatewayCustomerId, customerId, StringComparison.Ordinal))
        {
            await _savedCards.DeleteByUserAsync(userId);
            throw new BillingException(400, BillingCodes.SAVED_CARD_UNAVAILABLE, BillingMessages.NO_SAVED_CARD);
        }

        var now = Now();
        var quote = await QuoteAsync(user, inForce, target, now);
        // Due date: boleto today + BoletoDueDays; PIX valid for PixExpirationHours; card today.
        var dueDate = method switch
        {
            PaymentMethods.BOLETO => PlanPeriod.LocalDate(now).AddDays(Math.Max(1, _settings.BoletoDueDays)),
            PaymentMethods.PIX => PlanPeriod.LocalDate(now.AddHours(Math.Max(1, _settings.PixExpirationHours))),
            _ => PlanPeriod.LocalDate(now)
        };

        var subscription = await _subscriptions.InsertAsync(new Subscription
        {
            UserId = userId,
            PlanKey = target.Key,
            BillingCycle = Subscription.CYCLE_MONTHLY,
            Value = target.Price,
            PaymentMethod = method,
            Status = SubscriptionStatus.Pending,
            CardBrand = savedCard?.Brand,
            CardLast4 = savedCard?.Last4,
            CreatedAt = now,
            UpdatedAt = now
        });

        Order order;
        try
        {
            order = await _orders.InsertAsync(new Order
            {
                UserId = userId,
                SubscriptionId = subscription.SubscriptionId,
                Kind = kind,
                PlanKey = target.Key,
                BillingCycle = Subscription.CYCLE_MONTHLY,
                ListAmount = target.Price,
                ProrationCredit = quote.Credit,
                Amount = quote.Total,
                PaymentMethod = method,
                PaymentStatus = OrderPaymentStatus.Pending,
                PaidWithSavedCard = savedCard != null,
                CardBrand = savedCard?.Brand,
                CardLast4 = savedCard?.Last4 ?? (isCard ? Last4(payment.CreditCard?.Number) : null),
                DueDate = PlanPeriod.EndOfLocalDayUtc(dueDate),
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not BillingException)
        {
            // Unique "one pending order per account and kind": another replica won the race.
            _logger?.LogWarning(ex, "Pedido pendente concorrente para o usuário {UserId}.", userId);
            subscription.Status = SubscriptionStatus.Failed;
            subscription.UpdatedAt = now;
            await _subscriptions.UpdateAsync(subscription);
            throw new BillingException(409, BillingCodes.SUBSCRIPTION_PENDING, BillingMessages.IN_PROGRESS);
        }

        // Consent to save the card: tokenize first (failures never block the purchase).
        bool? cardSaved = null;
        AsaasCreditCardResult tokenized = null;
        if (isCard && payment.SaveCard && savedCard == null)
        {
            tokenized = await TryTokenizeAsync(customerId, payment.CreditCard, payment.CreditCardHolder, remoteIp, cancellationToken);
            cardSaved = false;
        }
        var chargeToken = savedToken ?? tokenized?.CreditCardToken;

        var request = new AsaasSubscriptionRequest
        {
            Customer = customerId,
            BillingType = BillingTypeOf(method),
            Value = quote.Total,
            NextDueDate = PlanPeriod.ToProviderDate(dueDate),
            Cycle = AsaasSubscriptionCycle.MONTHLY,
            Description = $"Viralt - plano {target.Name}",
            ExternalReference = $"subscription:{subscription.SubscriptionId}",
            RemoteIp = isCard ? remoteIp : null
        };
        if (isCard)
        {
            if (!string.IsNullOrWhiteSpace(chargeToken))
                request.CreditCardToken = chargeToken;
            else
            {
                request.CreditCard = ToGatewayCard(payment.CreditCard);
                request.CreditCardHolderInfo = ToGatewayHolder(payment.CreditCardHolder);
            }
        }

        AsaasSubscriptionInfo created;
        try
        {
            created = await _gateway.CreateSubscriptionAsync(request, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var refused = ex is AsaasException { IsCardRefused: true } && isCard;
            await CloseUnchargedAsync(order, subscription, refused ? OrderPaymentStatus.Refused : OrderPaymentStatus.Canceled, now);
            _logger?.LogWarning("Assinatura não criada: pedido {OrderId}, usuário {UserId}, recusa {Refused}.", order.OrderId, userId, refused);
            throw ex is AsaasException gatewayError
                ? MapGatewayError(gatewayError, isCard, savedCard != null, order)
                : BillingException.Unavailable(BillingMessages.UNEXPECTED);
        }

        subscription.GatewaySubscriptionId = created.Id;
        if (isCard)
        {
            subscription.CardBrand ??= Trim(tokenized?.CreditCardBrand ?? created.CreditCard?.CreditCardBrand, 20);
            subscription.CardLast4 ??= Last4(tokenized?.CreditCardNumber ?? created.CreditCard?.CreditCardNumber) ?? order.CardLast4;
            order.CardBrand ??= subscription.CardBrand;
            order.CardLast4 = subscription.CardLast4 ?? order.CardLast4;
        }
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);

        // The charge was accepted (approved or pending): now the card may be kept.
        if (tokenized != null && !string.IsNullOrWhiteSpace(tokenized.CreditCardToken))
            cardSaved = await TrySaveCardAsync(userId, customerId, tokenized, now);
        if (cardSaved == true)
            order.SavedCardOnOrder = true;

        await AttachFirstChargeAsync(order, now, cancellationToken, created.Id);

        var info = ToCheckout(order);
        info.CardSaved = cardSaved;
        info.CardSavedMessage = cardSaved switch
        {
            true => BillingMessages.CARD_SAVED,
            false => BillingMessages.CARD_NOT_SAVED,
            _ => null
        };
        return info;
    }

    /// <summary>
    /// Server-side quote (skill "Upgrade"): credit = amount paid × remaining days ÷ period days (truncated),
    /// zero without a paid order in force or with the account overdue; total = max(price − credit, minimum).
    /// </summary>
    private async Task<(decimal Credit, int Days, decimal Total, bool MinimumApplied)> QuoteAsync(
        User user, Subscription inForce, PlanDefinition target, DateTime now)
    {
        var credit = 0m;
        var days = 0;
        var frozen = inForce == null || inForce.Status != SubscriptionStatus.Active
                     || !user.PlanRenewsAt.HasValue || user.PlanRenewsAt.Value <= now;
        if (!frozen)
        {
            var paid = (await _orders.ListByUserAsync(user.UserId, 0, 50))
                .FirstOrDefault(o => o.SubscriptionId == inForce.SubscriptionId
                                     && o.PaymentStatus == OrderPaymentStatus.Paid && o.AppliedAt.HasValue);
            if (paid != null)
            {
                days = PlanPeriod.RemainingDays(now, inForce.CurrentPeriodEnd, PeriodDays);
                credit = PlanPeriod.ProrationCredit(paid.Amount, days, PeriodDays);
            }
        }

        var minimum = _settings.EffectiveMinimumChargeBrl;
        var raw = target.Price - credit;
        var total = Math.Max(raw, minimum);
        return (credit, days, decimal.Round(total, 2, MidpointRounding.AwayFromZero), raw < minimum);
    }

    #endregion

    #region Plan change / cancel

    public async Task<string> ChangePlanAsync(long userId, string planKey, CancellationToken cancellationToken = default)
    {
        var target = PlanCatalog.Find(planKey) ?? throw new DomainValidationException(PaymentRules.MSG_PLAN);
        await using var held = await AcquireAsync(userId, cancellationToken);

        var user = await RequireUserAsync(userId);
        var subscription = await _subscriptions.GetInForceByUserAsync(userId);
        if (subscription == null)
        {
            if (target.IsPaid)
                throw new BillingException(402, BillingCodes.PAYMENT_REQUIRED, BillingMessages.UPGRADE_REQUIRES_PAYMENT) { PlanKey = target.Key };
            var pendingSubscription = await _subscriptions.GetPendingByUserAsync(userId);
            if (pendingSubscription == null)
                return BillingMessages.NOTHING_TO_UNDO;
            await CancelPendingSubscriptionAsync(pendingSubscription, cancellationToken);
            return BillingMessages.PENDING_SUBSCRIPTION_CANCELED;
        }

        var current = PlanCatalog.Get(subscription.PlanKey);
        var now = Now();

        if (string.Equals(target.Key, current.Key, StringComparison.OrdinalIgnoreCase))
        {
            // "Desfazer" / "Manter assinatura".
            if (subscription.CancelAtPeriodEnd)
            {
                await RestoreGatewaySubscriptionAsync(user, subscription, current, cancellationToken);
                subscription.CancelAtPeriodEnd = false;
                subscription.CanceledAt = null;
                subscription.EndsAt = null;
                subscription.ScheduledPlanKey = null;
                subscription.UpdatedAt = now;
                await _subscriptions.UpdateAsync(subscription);
                _planService.Invalidate(userId);
                return BillingMessages.CANCEL_UNDONE;
            }
            if (!string.IsNullOrWhiteSpace(subscription.ScheduledPlanKey))
            {
                await UpdateGatewayValueAsync(subscription, current.Price, updatePending: true, cancellationToken);
                subscription.ScheduledPlanKey = null;
                subscription.UpdatedAt = now;
                await _subscriptions.UpdateAsync(subscription);
                return BillingMessages.CHANGE_UNDONE;
            }
            return BillingMessages.NOTHING_TO_UNDO;
        }

        if (target.Price > current.Price)
            throw new BillingException(402, BillingCodes.PAYMENT_REQUIRED, BillingMessages.UPGRADE_REQUIRES_PAYMENT) { PlanKey = target.Key };

        if (!target.IsPaid)
            return await CancelInForceAsync(user, subscription, now, cancellationToken);

        // Scheduled downgrade: nothing charged now; the provider charges the new value at the next renewal.
        if (subscription.CancelAtPeriodEnd)
        {
            await RestoreGatewaySubscriptionAsync(user, subscription, target, cancellationToken);
            subscription.CancelAtPeriodEnd = false;
            subscription.CanceledAt = null;
            subscription.EndsAt = null;
        }
        else
            await UpdateGatewayValueAsync(subscription, target.Price, updatePending: false, cancellationToken);
        subscription.ScheduledPlanKey = target.Key;
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);
        _planService.Invalidate(userId);
        return BillingMessages.DOWNGRADE_SCHEDULED;
    }

    public async Task<string> CancelSubscriptionAsync(long userId, CancellationToken cancellationToken = default)
    {
        await using var held = await AcquireAsync(userId, cancellationToken);
        var user = await RequireUserAsync(userId);
        var subscription = await _subscriptions.GetInForceByUserAsync(userId);
        if (subscription == null)
        {
            var pendingSubscription = await _subscriptions.GetPendingByUserAsync(userId)
                                      ?? throw new DomainValidationException(BillingMessages.NO_SUBSCRIPTION);
            await CancelPendingSubscriptionAsync(pendingSubscription, cancellationToken);
            return BillingMessages.PENDING_SUBSCRIPTION_CANCELED;
        }
        if (subscription.CancelAtPeriodEnd)
            return BillingMessages.ALREADY_CANCELED;
        return await CancelInForceAsync(user, subscription, Now(), cancellationToken);
    }

    /// <summary>
    /// Cancellation (skill): the provider subscription is deleted (its pending charges go with it); the plan
    /// lasts until the end of the paid period. With the account already frozen, back to free right away.
    /// </summary>
    private async Task<string> CancelInForceAsync(User user, Subscription subscription, DateTime now, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId) && PaymentsEnabled)
        {
            try
            {
                await _gateway.DeleteSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken);
            }
            catch (AsaasException ex) when (!ex.IsNotFound)
            {
                throw MapGatewayError(ex, card: false, savedCard: false, order: null);
            }
        }
        foreach (var renewal in await _orders.ListPendingBySubscriptionAsync(subscription.SubscriptionId))
            await _orders.TryTransitionStatusAsync(renewal.OrderId, (short)OrderPaymentStatus.Pending, (short)OrderPaymentStatus.Canceled, now);

        var frozen = !user.PlanRenewsAt.HasValue || user.PlanRenewsAt.Value <= now;
        subscription.CancelAtPeriodEnd = true;
        subscription.CanceledAt = now;
        subscription.ScheduledPlanKey = null;
        subscription.EndsAt = frozen ? now : user.PlanRenewsAt;
        if (frozen)
            subscription.Status = SubscriptionStatus.Canceled;
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);

        if (frozen)
            await _users.SetPlanAsync(user.UserId, PlanCatalog.FREE, null);
        _planService.Invalidate(user.UserId);
        _logger?.LogInformation("Assinatura {SubscriptionId} cancelada pelo usuário {UserId}.", subscription.SubscriptionId, user.UserId);

        await _emails.SendSubscriptionCanceledAsync(user, PlanCatalog.Get(subscription.PlanKey).Name, frozen ? null : subscription.EndsAt);
        return BillingMessages.SUBSCRIPTION_CANCELED;
    }

    /// <summary>Subscription waiting for its first payment: canceled at the provider, local Failed, order canceled.</summary>
    private async Task CancelPendingSubscriptionAsync(Subscription subscription, CancellationToken cancellationToken)
    {
        var now = Now();
        if (!string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId) && PaymentsEnabled)
        {
            try { await _gateway.DeleteSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken); }
            catch (AsaasException ex) when (!ex.IsNotFound) { throw MapGatewayError(ex, card: false, savedCard: false, order: null); }
        }
        foreach (var order in await _orders.ListPendingBySubscriptionAsync(subscription.SubscriptionId))
            await _orders.TryTransitionStatusAsync(order.OrderId, (short)OrderPaymentStatus.Pending, (short)OrderPaymentStatus.Canceled, now);
        subscription.Status = SubscriptionStatus.Failed;
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);
    }

    /// <summary>
    /// "Manter assinatura" after a cancellation: the provider subscription was deleted, so a new one is
    /// created for the next due date (PIX/boleto, or the saved card of the same payer).
    /// </summary>
    private async Task RestoreGatewaySubscriptionAsync(User user, Subscription subscription, PlanDefinition plan, CancellationToken cancellationToken)
    {
        EnsureEnabled();
        // PIX/boleto: the customer may have been dropped by a CPF/CNPJ change, so it is recreated.
        // Card: the saved card belongs to the old customer, so without it the user must subscribe again.
        var isCard = subscription.PaymentMethod == PaymentMethods.CREDIT_CARD;
        var customerId = isCard ? user.GatewayCustomerId : await EnsureCustomerAsync(user, null, cancellationToken);
        if (string.IsNullOrWhiteSpace(customerId))
            throw new DomainValidationException(BillingMessages.KEEP_CARD_SUBSCRIPTION);

        var dueDate = PlanPeriod.LocalDate(subscription.CurrentPeriodEnd ?? user.PlanRenewsAt ?? Now());
        var request = new AsaasSubscriptionRequest
        {
            Customer = customerId,
            BillingType = BillingTypeOf(subscription.PaymentMethod),
            Value = plan.Price,
            NextDueDate = PlanPeriod.ToProviderDate(dueDate),
            Cycle = AsaasSubscriptionCycle.MONTHLY,
            Description = $"Viralt - plano {plan.Name}",
            ExternalReference = $"subscription:{subscription.SubscriptionId}"
        };
        if (isCard)
        {
            var card = await _savedCards.GetByUserAsync(user.UserId);
            var token = card != null && string.Equals(card.GatewayCustomerId, customerId, StringComparison.Ordinal)
                ? _protector.Unprotect(card.TokenEncrypted)
                : null;
            if (string.IsNullOrWhiteSpace(token))
                throw new DomainValidationException(BillingMessages.KEEP_CARD_SUBSCRIPTION);
            request.CreditCardToken = token;
            subscription.CardBrand = card.Brand;
            subscription.CardLast4 = card.Last4;
        }

        try
        {
            var created = await _gateway.CreateSubscriptionAsync(request, cancellationToken);
            subscription.GatewaySubscriptionId = created.Id;
        }
        catch (AsaasException ex)
        {
            throw MapGatewayError(ex, card: false, savedCard: false, order: null);
        }
    }

    private async Task UpdateGatewayValueAsync(Subscription subscription, decimal value, bool updatePending, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
            return;
        EnsureEnabled();
        try
        {
            await _gateway.UpdateSubscriptionAsync(subscription.GatewaySubscriptionId,
                new AsaasSubscriptionUpdateRequest { Value = value, UpdatePendingPayments = updatePending }, cancellationToken);
        }
        catch (AsaasException ex)
        {
            throw MapGatewayError(ex, card: false, savedCard: false, order: null);
        }
    }

    #endregion

    #region Card, profile, orders

    public async Task<SavedCardResult> UpdateSubscriptionCardAsync(long userId, UpdateSubscriptionCardInfo input, string remoteIp, CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        Validate(_cardValidator, input);
        await using var held = await AcquireAsync(userId, cancellationToken);

        var subscription = await _subscriptions.GetInForceByUserAsync(userId);
        if (subscription == null || subscription.CancelAtPeriodEnd || subscription.PaymentMethod != PaymentMethods.CREDIT_CARD
            || string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
            throw new DomainValidationException(BillingMessages.CARD_SUBSCRIPTION_ONLY);

        // The card belongs to the payer of the subscription, which may be older than the current one.
        AsaasSubscriptionInfo remote;
        try
        {
            remote = await _gateway.GetSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken)
                     ?? throw BillingException.Unavailable(BillingMessages.UNEXPECTED);
        }
        catch (AsaasException ex)
        {
            throw MapGatewayError(ex, card: false, savedCard: false, order: null);
        }
        var customerId = remote.Customer;
        var user = await RequireUserAsync(userId);
        var now = Now();

        var request = new AsaasSubscriptionCardRequest { RemoteIp = remoteIp };
        string brand = null;
        string last4 = null;
        bool? cardSaved = null;
        AsaasCreditCardResult tokenized = null;

        if (input.UseSavedCard)
        {
            var card = await _savedCards.GetByUserAsync(userId)
                       ?? throw new BillingException(400, BillingCodes.SAVED_CARD_UNAVAILABLE, BillingMessages.NO_SAVED_CARD);
            if (!string.Equals(card.GatewayCustomerId, customerId, StringComparison.Ordinal))
                throw new BillingException(400, BillingCodes.SAVED_CARD_UNAVAILABLE, BillingMessages.SAVED_CARD_OTHER_PAYER);
            var token = _protector.Unprotect(card.TokenEncrypted);
            if (string.IsNullOrWhiteSpace(token))
            {
                await _savedCards.DeleteByUserAsync(userId);
                throw new BillingException(400, BillingCodes.SAVED_CARD_UNAVAILABLE, BillingMessages.NO_SAVED_CARD);
            }
            request.CreditCardToken = token;
            brand = card.Brand;
            last4 = card.Last4;
        }
        else
        {
            if (input.SaveCard)
            {
                cardSaved = false;
                // The saved card must belong to the current payer of the account.
                if (string.Equals(customerId, user.GatewayCustomerId, StringComparison.Ordinal))
                    tokenized = await TryTokenizeAsync(customerId, input.CreditCard, input.CreditCardHolder, remoteIp, cancellationToken);
            }
            if (!string.IsNullOrWhiteSpace(tokenized?.CreditCardToken))
                request.CreditCardToken = tokenized.CreditCardToken;
            else
            {
                request.CreditCard = ToGatewayCard(input.CreditCard);
                request.CreditCardHolderInfo = ToGatewayHolder(input.CreditCardHolder);
            }
            last4 = Last4(input.CreditCard?.Number);
        }

        try
        {
            var updated = await _gateway.UpdateSubscriptionCreditCardAsync(subscription.GatewaySubscriptionId, request, cancellationToken);
            brand = Trim(tokenized?.CreditCardBrand ?? updated?.CreditCard?.CreditCardBrand, 20) ?? brand;
            last4 = Last4(tokenized?.CreditCardNumber ?? updated?.CreditCard?.CreditCardNumber) ?? last4;
        }
        catch (AsaasException ex)
        {
            throw MapGatewayError(ex, card: true, savedCard: input.UseSavedCard, order: null);
        }

        subscription.CardBrand = brand;
        subscription.CardLast4 = last4;
        subscription.UpdatedAt = now;
        await _subscriptions.UpdateAsync(subscription);

        if (tokenized != null && !string.IsNullOrWhiteSpace(tokenized.CreditCardToken))
            cardSaved = await TrySaveCardAsync(userId, customerId, tokenized, now);

        return new SavedCardResult
        {
            Sucesso = true,
            Mensagem = BillingMessages.SUBSCRIPTION_CARD_UPDATED,
            Card = new SavedCardInfo { Brand = brand, Last4 = last4, CreatedAt = now },
            CardSaved = cardSaved,
            CardSavedMessage = cardSaved switch
            {
                true => BillingMessages.CARD_SAVED,
                false => BillingMessages.CARD_NOT_SAVED,
                _ => null
            }
        };
    }

    public async Task<(BillingProfileInfo Profile, string Message)> UpdateProfileAsync(long userId, BillingProfileInfo input)
    {
        Validate(_profileValidator, input);
        var user = await RequireUserAsync(userId);
        var digits = CpfCnpj.Digits(input.CpfCnpj);
        var documentChanged = !string.Equals(digits, user.CpfCnpj, StringComparison.Ordinal);

        user.BillingName = input.Name.Trim();
        var cardRemoved = false;
        if (documentChanged)
        {
            user.CpfCnpj = digits;
            // A new payer means a new customer at the provider; the saved card belongs to the old one.
            user.GatewayCustomerId = null;
            cardRemoved = await _savedCards.DeleteByUserAsync(userId);
        }
        await _users.UpdateAsync(user);
        _logger?.LogInformation("Dados de cobrança atualizados: usuário {UserId}, documento alterado {Changed}.", userId, documentChanged);
        return (ToProfile(user), cardRemoved ? BillingMessages.PROFILE_SAVED_CARD_REMOVED : BillingMessages.PROFILE_SAVED);
    }

    public async Task DeleteSavedCardAsync(long userId) => await _savedCards.DeleteByUserAsync(userId);

    public async Task<PaymentCheckoutInfo> CancelOrderAsync(long userId, long orderId, CancellationToken cancellationToken = default)
    {
        await using var held = await AcquireAsync(userId, cancellationToken);
        var order = await RequireOrderAsync(userId, orderId);
        if (!CanCancel(order))
            throw new DomainValidationException(order.Kind == Order.KIND_RENEWAL
                ? BillingMessages.CANCEL_RENEWAL
                : BillingMessages.CANCEL_NOT_PENDING);

        var subscription = order.SubscriptionId.HasValue ? await _subscriptions.GetByIdAsync(order.SubscriptionId.Value) : null;
        if (PaymentsEnabled)
        {
            try
            {
                // First charge of a subscription: deleting the provider subscription removes its charge.
                if (subscription is { Status: SubscriptionStatus.Pending } && !string.IsNullOrWhiteSpace(subscription.GatewaySubscriptionId))
                    await _gateway.DeleteSubscriptionAsync(subscription.GatewaySubscriptionId, cancellationToken);
                else if (!string.IsNullOrWhiteSpace(order.GatewayPaymentId))
                    await _gateway.DeletePaymentAsync(order.GatewayPaymentId, cancellationToken);
            }
            catch (AsaasException ex) when (!ex.IsNotFound)
            {
                throw MapGatewayError(ex, card: false, savedCard: false, order: null);
            }
        }

        var now = Now();
        await CloseUnchargedAsync(order, subscription, OrderPaymentStatus.Canceled, now);
        return ToCheckout(order);
    }

    #endregion

    #region Helpers

    private void EnsureEnabled()
    {
        if (!PaymentsEnabled)
            throw BillingException.Unavailable();
    }

    private async Task<IAsyncDisposable> AcquireAsync(long userId, CancellationToken cancellationToken) =>
        await _lock.TryAcquireAsync(userId, cancellationToken)
        ?? throw new BillingException(409, BillingCodes.SUBSCRIPTION_PENDING, BillingMessages.IN_PROGRESS);

    private static void Validate<T>(IValidator<T> validator, T input)
    {
        if (input == null)
            throw new DomainValidationException(BillingMessages.INVALID_DATA);
        var result = validator.Validate(input);
        if (result.IsValid)
            return;
        var first = result.Errors[0];
        throw new DomainValidationException(first.ErrorMessage,
            result.Errors.Select(e => e.ErrorMessage).Distinct(), first.ErrorCode);
    }

    private async Task<User> RequireUserAsync(long userId) =>
        await _users.GetByIdAsync(userId) ?? throw new NotFoundException();

    private async Task<Order> RequireOrderAsync(long userId, long orderId)
    {
        var order = await _orders.GetByIdAsync(orderId);
        if (order == null || order.UserId != userId)
            throw new NotFoundException(BillingMessages.ORDER_NOT_FOUND);
        return order;
    }

    /// <summary>
    /// Latest pending order of the given kinds (all kinds when none). With <paramref name="now"/>, renewals due
    /// beyond the notice window (<see cref="IsUpcomingRenewal"/>) are skipped: they are not a pending payment.
    /// </summary>
    private async Task<Order> GetPendingOrderAsync(long userId, DateTime? now, params string[] kinds)
    {
        if (kinds == null || kinds.Length == 0)
            kinds = new[] { Order.KIND_SUBSCRIPTION, Order.KIND_UPGRADE, Order.KIND_RENEWAL };
        Order latest = null;
        foreach (var kind in kinds)
        {
            var order = await _orders.GetPendingByUserAsync(userId, kind);
            if (order == null || (now.HasValue && IsUpcomingRenewal(order, now.Value)))
                continue;
            if (latest == null || order.OrderId > latest.OrderId)
                latest = order;
        }
        return latest;
    }

    /// <summary>
    /// A pending renewal due later than <c>now + Payments:RenewalNoticeDays</c> (feature 019): the provider already
    /// generated the next monthly charge, which is shown as the next charge, never as a pending payment.
    /// </summary>
    public bool IsUpcomingRenewal(Order order, DateTime now) =>
        order != null
        && order.Kind == Order.KIND_RENEWAL
        && order.PaymentStatus == OrderPaymentStatus.Pending
        && order.DueDate.HasValue
        && order.DueDate.Value > now.AddDays(_settings.EffectiveRenewalNoticeDays);

    /// <summary>
    /// Same rule as <see cref="CancelOrderAsync"/>: only a pending order that is not a renewal (a renewal is
    /// stopped by cancelling the subscription). The payment method is not restricted, as before.
    /// </summary>
    public static bool CanCancel(Order order) =>
        order != null
        && order.PaymentStatus == OrderPaymentStatus.Pending
        && order.Kind != Order.KIND_RENEWAL;

    private async Task<(UserSavedCard Card, string Token)> RequireSavedCardAsync(long userId, string currentCustomerId)
    {
        var card = await _savedCards.GetByUserAsync(userId)
                   ?? throw new BillingException(400, BillingCodes.SAVED_CARD_UNAVAILABLE, BillingMessages.NO_SAVED_CARD);
        var token = _protector.Unprotect(card.TokenEncrypted);
        var otherPayer = !string.IsNullOrWhiteSpace(currentCustomerId)
                         && !string.Equals(card.GatewayCustomerId, currentCustomerId, StringComparison.Ordinal);
        if (string.IsNullOrWhiteSpace(token) || otherPayer)
        {
            await _savedCards.DeleteByUserAsync(userId);
            throw new BillingException(400, BillingCodes.SAVED_CARD_UNAVAILABLE, BillingMessages.NO_SAVED_CARD);
        }
        return (card, token);
    }

    /// <summary>
    /// Customer of the payer at the provider: one per account, created on the first payment with
    /// <c>notificationDisabled</c> (the Viralt sends its own e-mails). Without saved payer data, the card
    /// holder fills it; PIX/boleto need <c>PUT api/Billing/profile</c> first.
    /// </summary>
    private async Task<string> EnsureCustomerAsync(User user, PaymentCardHolderInfo holder, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(user.GatewayCustomerId))
            return user.GatewayCustomerId;

        if (!CpfCnpj.IsValid(user.CpfCnpj))
        {
            if (holder == null || !CpfCnpj.IsValid(holder.CpfCnpj))
                throw new BillingException(400, BillingCodes.BILLING_PROFILE_REQUIRED, BillingMessages.PROFILE_REQUIRED);
            user.CpfCnpj = CpfCnpj.Digits(holder.CpfCnpj);
            if (string.IsNullOrWhiteSpace(user.BillingName))
                user.BillingName = holder.Name?.Trim();
        }

        try
        {
            var customer = await _gateway.FindCustomerByCpfCnpjAsync(user.CpfCnpj, cancellationToken);
            if (customer == null || customer.Deleted)
                customer = await _gateway.CreateCustomerAsync(new AsaasCustomerRequest
                {
                    Name = string.IsNullOrWhiteSpace(user.BillingName) ? user.Name : user.BillingName,
                    CpfCnpj = user.CpfCnpj,
                    Email = user.Email,
                    ExternalReference = $"user:{user.UserId}",
                    NotificationDisabled = true
                }, cancellationToken);
            user.GatewayCustomerId = customer.Id;
        }
        catch (AsaasException ex)
        {
            throw MapGatewayError(ex, card: false, savedCard: false, order: null);
        }
        await _users.UpdateAsync(user);
        return user.GatewayCustomerId;
    }

    private async Task<AsaasCreditCardResult> TryTokenizeAsync(string customerId, PaymentCreditCardInfo card, PaymentCardHolderInfo holder,
        string remoteIp, CancellationToken cancellationToken)
    {
        if (!_protector.IsConfigured || string.IsNullOrWhiteSpace(remoteIp) || card == null || holder == null)
            return null;
        try
        {
            var result = await _gateway.TokenizeCreditCardAsync(new AsaasTokenizeCardRequest
            {
                Customer = customerId,
                CreditCard = ToGatewayCard(card),
                CreditCardHolderInfo = ToGatewayHolder(holder),
                RemoteIp = remoteIp
            }, cancellationToken);
            return string.IsNullOrWhiteSpace(result?.CreditCardToken) ? null : result;
        }
        catch (AsaasException ex)
        {
            // Never blocks the purchase: the charge goes on with the typed card.
            _logger?.LogWarning("Tokenização do cartão não concluída: HTTP {Status}.", (int?)ex.StatusCode);
            return null;
        }
    }

    private async Task<bool> TrySaveCardAsync(long userId, string customerId, AsaasCreditCardResult tokenized, DateTime now)
    {
        try
        {
            await _savedCards.UpsertAsync(new UserSavedCard
            {
                UserId = userId,
                GatewayCustomerId = customerId,
                TokenEncrypted = _protector.Protect(tokenized.CreditCardToken),
                Brand = Trim(tokenized.CreditCardBrand, 20),
                Last4 = Last4(tokenized.CreditCardNumber),
                CreatedAt = now,
                UpdatedAt = now
            });
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Não foi possível salvar o cartão do usuário {UserId}.", userId);
            return false;
        }
    }

    /// <summary>
    /// Links the first charge generated by the provider to the order (PIX/boleto data included) and, for a
    /// card, applies it right away when already confirmed. Without the charge yet, the screen polls.
    /// </summary>
    private async Task AttachFirstChargeAsync(Order order, DateTime now, CancellationToken cancellationToken, string gatewaySubscriptionId = null)
    {
        if (gatewaySubscriptionId == null && order.SubscriptionId.HasValue)
            gatewaySubscriptionId = (await _subscriptions.GetByIdAsync(order.SubscriptionId.Value))?.GatewaySubscriptionId;
        if (string.IsNullOrWhiteSpace(gatewaySubscriptionId))
            return;

        List<AsaasPaymentInfo> charges;
        try
        {
            charges = await _gateway.ListSubscriptionPaymentsAsync(gatewaySubscriptionId, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger?.LogWarning(ex, "Não foi possível ler a primeira cobrança do pedido {OrderId}.", order.OrderId);
            charges = new List<AsaasPaymentInfo>();
        }

        var first = charges.Where(c => !c.Deleted && !string.IsNullOrWhiteSpace(c.Id))
            .OrderBy(c => c.DueDate, StringComparer.Ordinal)
            .FirstOrDefault();
        order.StatusCheckedAt = now;
        if (first != null && string.IsNullOrWhiteSpace(order.GatewayPaymentId))
        {
            order.GatewayPaymentId = first.Id;
            order.DueDate = PaymentApplyService.DueDateOf(first) ?? order.DueDate;
            await _apply.FillChargeDataAsync(order, cancellationToken);
        }
        order.UpdatedAt = now;
        await _orders.UpdateAsync(order);

        if (first != null && order.PaymentMethod == PaymentMethods.CREDIT_CARD)
        {
            try
            {
                await _apply.ProcessAsync(order, null, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger?.LogWarning(ex, "Confirmação imediata do pedido {OrderId} adiada para a conciliação.", order.OrderId);
            }
        }
    }

    /// <summary>Order that was never charged (or canceled by the owner) + its pending subscription → Failed.</summary>
    private async Task CloseUnchargedAsync(Order order, Subscription subscription, OrderPaymentStatus status, DateTime now)
    {
        if (await _orders.TryTransitionStatusAsync(order.OrderId, (short)OrderPaymentStatus.Pending, (short)status, now))
        {
            order.PaymentStatus = status;
            order.UpdatedAt = now;
        }
        if (subscription is { Status: SubscriptionStatus.Pending })
        {
            subscription.Status = SubscriptionStatus.Failed;
            subscription.UpdatedAt = now;
            await _subscriptions.UpdateAsync(subscription);
        }
    }

    /// <summary>Provider errors → fixed messages (skill table). The provider text is only logged, never returned.</summary>
    private Exception MapGatewayError(AsaasException ex, bool card, bool savedCard, Order order)
    {
        _logger?.LogWarning("Falha no provedor de pagamento: HTTP {Status}, códigos {Codes}.",
            (int?)ex.StatusCode, string.Join(",", ex.ErrorCodes ?? Array.Empty<string>()));
        if (card && ex.IsCardRefused)
            return new BillingException(402, BillingCodes.PAYMENT_REFUSED,
                savedCard ? BillingMessages.SAVED_CARD_REFUSED : BillingMessages.CARD_REFUSED)
            {
                Payment = order != null ? ToCheckout(order) : null
            };
        if (ex.IsBadRequest)
            return new DomainValidationException(card ? BillingMessages.CARD_INVALID : BillingMessages.CHARGE_INVALID);
        if (ex.IsTransient || ex.IsMisconfigured)
            return BillingException.Unavailable(BillingMessages.PAYMENT_UNAVAILABLE);
        return BillingException.Unavailable(BillingMessages.UNEXPECTED);
    }

    public PaymentCheckoutInfo ToCheckout(Order order) => ToCheckout(order, IsUpcomingRenewal(order, Now()));

    public static PaymentCheckoutInfo ToCheckout(Order order, bool upcoming)
    {
        var status = StatusOf(order.PaymentStatus);
        var pending = order.PaymentStatus == OrderPaymentStatus.Pending;
        var info = new PaymentCheckoutInfo
        {
            OrderId = order.OrderId,
            Status = status,
            Method = order.PaymentMethod,
            Amount = order.Amount,
            ListAmount = order.ListAmount,
            ProrationCredit = order.ProrationCredit,
            DueDate = order.DueDate,
            Message = MessageOf(order),
            Kind = order.Kind,
            Upcoming = upcoming,
            CanCancel = CanCancel(order)
        };
        if (order.PaymentMethod == PaymentMethods.PIX && pending && !string.IsNullOrWhiteSpace(order.PixPayload))
            info.Pix = new CheckoutPixInfo
            {
                QrCodeImage = string.IsNullOrWhiteSpace(order.PixQrImage) ? null : PIX_IMAGE_PREFIX + order.PixQrImage,
                CopyPaste = order.PixPayload,
                ExpiresAt = order.DueDate
            };
        if (order.PaymentMethod == PaymentMethods.BOLETO && !string.IsNullOrWhiteSpace(order.GatewayPaymentId)
            && order.PaymentStatus is OrderPaymentStatus.Pending or OrderPaymentStatus.Paid)
            info.Boleto = new CheckoutBoletoInfo
            {
                DigitableLine = order.BoletoDigitableLine,
                PdfUrl = string.Format(System.Globalization.CultureInfo.InvariantCulture, BOLETO_PDF_PATH, order.OrderId)
            };
        if (order.PaymentMethod == PaymentMethods.CREDIT_CARD && !string.IsNullOrWhiteSpace(order.CardLast4))
            info.Card = new CheckoutCardInfo { Brand = order.CardBrand, Last4 = order.CardLast4 };
        return info;
    }

    private static string MessageOf(Order order) => order.PaymentStatus switch
    {
        OrderPaymentStatus.Paid => BillingMessages.PAID,
        OrderPaymentStatus.Pending when string.IsNullOrWhiteSpace(order.GatewayPaymentId) => BillingMessages.CHARGE_BEING_GENERATED,
        OrderPaymentStatus.Pending => order.PaymentMethod switch
        {
            PaymentMethods.PIX => BillingMessages.PENDING_PIX,
            PaymentMethods.BOLETO => BillingMessages.PENDING_BOLETO,
            _ => BillingMessages.PENDING_CARD
        },
        OrderPaymentStatus.Refused => order.PaidWithSavedCard ? BillingMessages.SAVED_CARD_REFUSED : BillingMessages.CARD_REFUSED,
        OrderPaymentStatus.Expired => BillingMessages.EXPIRED,
        OrderPaymentStatus.Canceled => BillingMessages.CANCELED,
        OrderPaymentStatus.Refunded => BillingMessages.REFUNDED,
        OrderPaymentStatus.Review => BillingMessages.REVIEW,
        _ => null
    };

    public static string StatusOf(OrderPaymentStatus status) => status switch
    {
        OrderPaymentStatus.NotCharged => CheckoutStatuses.NOT_CHARGED,
        OrderPaymentStatus.Pending => CheckoutStatuses.PENDING,
        OrderPaymentStatus.Paid => CheckoutStatuses.PAID,
        OrderPaymentStatus.Refused => CheckoutStatuses.REFUSED,
        OrderPaymentStatus.Expired => CheckoutStatuses.EXPIRED,
        OrderPaymentStatus.Canceled => CheckoutStatuses.CANCELED,
        OrderPaymentStatus.Refunded => CheckoutStatuses.REFUNDED,
        OrderPaymentStatus.Review => CheckoutStatuses.REVIEW,
        _ => CheckoutStatuses.PENDING
    };

    public static string StatusOf(SubscriptionStatus status) => status switch
    {
        SubscriptionStatus.Pending => SubscriptionStatuses.PENDING,
        SubscriptionStatus.Active => SubscriptionStatuses.ACTIVE,
        SubscriptionStatus.Overdue => SubscriptionStatuses.OVERDUE,
        SubscriptionStatus.Canceled => SubscriptionStatuses.CANCELED,
        SubscriptionStatus.Replaced => SubscriptionStatuses.REPLACED,
        _ => SubscriptionStatuses.FAILED
    };

    private static SavedCardInfo ToCardInfo(UserSavedCard card) =>
        card == null ? null : new SavedCardInfo { Brand = card.Brand, Last4 = card.Last4, CreatedAt = card.CreatedAt };

    private static BillingProfileInfo ToProfile(User user) => new()
    {
        Name = string.IsNullOrWhiteSpace(user.BillingName) ? user.Name : user.BillingName,
        CpfCnpj = CpfCnpj.Mask(user.CpfCnpj)
    };

    private static string BillingTypeOf(string method) => method switch
    {
        PaymentMethods.PIX => AsaasBillingType.PIX,
        PaymentMethods.BOLETO => AsaasBillingType.BOLETO,
        _ => AsaasBillingType.CREDIT_CARD
    };

    private static AsaasCreditCardInfo ToGatewayCard(PaymentCreditCardInfo card)
    {
        if (card == null)
            return null;
        var year = Digits(card.ExpiryYear);
        return new AsaasCreditCardInfo
        {
            HolderName = card.HolderName?.Trim(),
            Number = Digits(card.Number),
            ExpiryMonth = Digits(card.ExpiryMonth).PadLeft(2, '0'),
            ExpiryYear = year.Length == 2 ? "20" + year : year,
            Ccv = Digits(card.Ccv)
        };
    }

    private static AsaasCreditCardHolderInfo ToGatewayHolder(PaymentCardHolderInfo holder) => holder == null ? null : new AsaasCreditCardHolderInfo
    {
        Name = holder.Name?.Trim(),
        Email = holder.Email?.Trim(),
        CpfCnpj = CpfCnpj.Digits(holder.CpfCnpj),
        PostalCode = Digits(holder.PostalCode),
        AddressNumber = holder.AddressNumber?.Trim(),
        Phone = Digits(holder.Phone),
        MobilePhone = Digits(holder.Phone)
    };

    private static string Digits(string value) => new((value ?? string.Empty).Where(char.IsDigit).ToArray());

    private static string Last4(string number)
    {
        var digits = Digits(number);
        return digits.Length >= 4 ? digits[^4..] : null;
    }

    private static string Trim(string value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null : (value.Length > max ? value[..max] : value.Trim());

    #endregion
}
