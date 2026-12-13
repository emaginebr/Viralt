using Viralt.Domain.Utils;
using Moq;
using Viralt.Domain.Models;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T024 (feature 017, skill <c>pagamento-asaas</c> "Aplicação do pagamento") — the plan is released only after
/// re-reading the charge at the provider (<c>GET payments/{id}</c>) with status CONFIRMED/RECEIVED and the exact
/// amount; a different amount goes to <c>review</c>; <c>TryMarkApplied</c> makes the application idempotent.
/// </summary>
public class PaymentApplyServiceTests
{
    private readonly BillingWorld _w = new();

    private Order PendingPixOrder(string planKey = PlanCatalog.BASIC)
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, planKey, PaymentMethods.PIX);
        return _w.AddPendingOrder(1, planKey, PaymentMethods.PIX, subscriptionId: subscription.SubscriptionId);
    }

    [Theory]
    [InlineData(AsaasPaymentStatus.CONFIRMED)]
    [InlineData(AsaasPaymentStatus.RECEIVED)]
    [InlineData(AsaasPaymentStatus.RECEIVED_IN_CASH)]
    public async Task Process_ShouldApplyThePlan_WhenTheProviderConfirmsTheExactAmount(string status)
    {
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, status, 49.90m);

        var result = await _w.Apply.ProcessAsync(order);

        Assert.Equal(PaymentEvent.RESULT_APPLIED, result);
        Assert.Equal(OrderPaymentStatus.Paid, order.PaymentStatus);
        Assert.NotNull(order.AppliedAt);
        var user = _w.Users.Get(1);
        Assert.Equal(PlanCatalog.BASIC, user.PlanKey);
        // The period ends at 23:59:59 (America/Sao_Paulo) of the day "today + 30".
        var expectedEnd = PlanPeriod.Compute(_w.Now, null, _w.Settings.EffectivePlanPeriodDays).End;
        Assert.Equal(expectedEnd, user.PlanRenewsAt);
        Assert.True(user.PlanRenewsAt > _w.Now.AddDays(_w.Settings.EffectivePlanPeriodDays - 1));
        var subscription = _w.Subscriptions.Store[order.SubscriptionId!.Value];
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.Equal(user.PlanRenewsAt, subscription.CurrentPeriodEnd);
        _w.Gateway.Verify(g => g.GetPaymentAsync(order.GatewayPaymentId, It.IsAny<CancellationToken>()), Times.Once);
        _w.Emails.Verify(e => e.SendPaymentConfirmedAsync(It.IsAny<User>(), order, "Basic", user.PlanRenewsAt), Times.Once);
        _w.PlanService.Verify(p => p.Invalidate(1), Times.AtLeastOnce);
    }

    [Theory]
    [InlineData(AsaasPaymentStatus.PENDING)]
    [InlineData(AsaasPaymentStatus.AWAITING_RISK_ANALYSIS)]
    public async Task Process_ShouldReleaseNothing_WhileTheProviderHasNotConfirmed(string status)
    {
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, status, 49.90m);

        Assert.Equal(PaymentEvent.RESULT_IGNORED, await _w.Apply.ProcessAsync(order, "PAYMENT_CONFIRMED"));

        Assert.Equal(OrderPaymentStatus.Pending, order.PaymentStatus);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        Assert.Equal(_w.Now, order.StatusCheckedAt);
    }

    [Fact]
    public async Task Process_ShouldTrustOnlyTheProvider_NotTheNotice()
    {
        // The notice says "confirmed", but the provider says the charge does not exist (forged notice).
        var order = PendingPixOrder();
        _w.Gateway.Setup(g => g.GetPaymentAsync(order.GatewayPaymentId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AsaasPaymentInfo)null);

        Assert.Equal(PaymentEvent.RESULT_IGNORED, await _w.Apply.ProcessAsync(order, "PAYMENT_RECEIVED"));

        Assert.Equal(OrderPaymentStatus.Canceled, order.PaymentStatus);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        _w.Emails.Verify(e => e.SendPaymentConfirmedAsync(It.IsAny<User>(), It.IsAny<Order>(), It.IsAny<string>(), It.IsAny<DateTime?>()), Times.Never);
    }

    [Theory]
    [InlineData(1.00)]
    [InlineData(49.89)]
    [InlineData(99.90)]
    public async Task Process_ShouldMoveToReview_WhenTheAmountDiffers(double paid)
    {
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.RECEIVED, (decimal)paid);

        var result = await _w.Apply.ProcessAsync(order);

        Assert.Equal(PaymentEvent.RESULT_AMOUNT_MISMATCH, result);
        Assert.Equal(OrderPaymentStatus.Review, order.PaymentStatus);
        Assert.Null(order.AppliedAt);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        Assert.Contains(_w.ApplyLog.Entries, e => e.Message.Contains("divergente"));
        Assert.Empty(_w.EmailCalls);
    }

    [Fact]
    public async Task Process_ShouldApplyOnce_WhenCalledAgain()
    {
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.CONFIRMED, 49.90m);

        Assert.Equal(PaymentEvent.RESULT_APPLIED, await _w.Apply.ProcessAsync(order));
        var renewsAt = _w.Users.Get(1).PlanRenewsAt;
        _w.Clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Equal(PaymentEvent.RESULT_IGNORED, await _w.Apply.ProcessAsync(order));

        Assert.Equal(renewsAt, _w.Users.Get(1).PlanRenewsAt);
        _w.Emails.Verify(e => e.SendPaymentConfirmedAsync(It.IsAny<User>(), It.IsAny<Order>(), It.IsAny<string>(), It.IsAny<DateTime?>()), Times.Once);
    }

    [Fact]
    public async Task Apply_ShouldNotRepeatTheEffects_WhenTryMarkAppliedLosesTheRace()
    {
        // Another replica already marked the order applied between the read and the conditional UPDATE.
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.CONFIRMED, 49.90m);
        _w.Orders.FailNextMarkApplied = true;

        var result = await _w.Apply.ProcessAsync(order);

        Assert.NotEqual(PaymentEvent.RESULT_APPLIED, result);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        Assert.Empty(_w.EmailCalls);
    }

    [Fact]
    public async Task ApplyDue_ShouldIgnore_OrdersNotPaidOrAlreadyApplied()
    {
        var order = PendingPixOrder();

        Assert.False(await _w.Apply.ApplyDueAsync(order));
        order.PaymentStatus = OrderPaymentStatus.Paid;
        order.AppliedAt = _w.Now;
        Assert.False(await _w.Apply.ApplyDueAsync(order));
        Assert.False(await _w.Apply.ApplyDueAsync(null));
    }

    [Theory]
    [InlineData(AsaasWebhookEvents.PAYMENT_CREDIT_CARD_CAPTURE_REFUSED)]
    [InlineData(AsaasWebhookEvents.PAYMENT_REPROVED_BY_RISK_ANALYSIS)]
    public async Task Process_ShouldRefuse_OnCardRefusalEvents(string eventName)
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, PlanCatalog.BASIC, PaymentMethods.CREDIT_CARD);
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.CREDIT_CARD, subscriptionId: subscription.SubscriptionId);
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.PENDING, 49.90m, AsaasBillingType.CREDIT_CARD);

        await _w.Apply.ProcessAsync(order, eventName);

        Assert.Equal(OrderPaymentStatus.Refused, order.PaymentStatus);
        Assert.Equal(SubscriptionStatus.Failed, subscription.Status);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
    }

    [Fact]
    public async Task Process_ShouldExpireTheFirstOrder_WhenOverdue()
    {
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.OVERDUE, 49.90m);

        await _w.Apply.ProcessAsync(order, AsaasWebhookEvents.PAYMENT_OVERDUE);

        Assert.Equal(OrderPaymentStatus.Expired, order.PaymentStatus);
        Assert.Equal(SubscriptionStatus.Failed, _w.Subscriptions.Store[order.SubscriptionId!.Value].Status);
    }

    [Fact]
    public async Task Process_ShouldNotReopen_AFinalOrder()
    {
        var order = PendingPixOrder();
        order.PaymentStatus = OrderPaymentStatus.Canceled;
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.CONFIRMED, 49.90m);

        Assert.Equal(PaymentEvent.RESULT_IGNORED, await _w.Apply.ProcessAsync(order));

        Assert.Equal(OrderPaymentStatus.Canceled, order.PaymentStatus);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
    }

    [Fact]
    public async Task Process_ShouldRevertThePlan_WhenAnAppliedPaymentIsRefunded()
    {
        var order = PendingPixOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.CONFIRMED, 49.90m);
        await _w.Apply.ProcessAsync(order);
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.REFUNDED, 49.90m);

        await _w.Apply.ProcessAsync(order, "PAYMENT_REFUNDED");

        Assert.Equal(OrderPaymentStatus.Refunded, order.PaymentStatus);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        Assert.Equal(SubscriptionStatus.Canceled, _w.Subscriptions.Store[order.SubscriptionId!.Value].Status);
    }

    [Fact]
    public async Task Process_Upgrade_ShouldReplaceTheSubscriptionInForce()
    {
        _w.AddUser();
        var old = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(15), gatewayId: "sub_old");
        var upgrade = _w.AddPendingSubscription(1, PlanCatalog.BUSINESS, PaymentMethods.PIX);
        var order = _w.AddPendingOrder(1, PlanCatalog.BUSINESS, PaymentMethods.PIX, subscriptionId: upgrade.SubscriptionId,
            kind: Order.KIND_UPGRADE, amount: 74.95m);
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.CONFIRMED, 74.95m);

        Assert.Equal(PaymentEvent.RESULT_APPLIED, await _w.Apply.ProcessAsync(order));

        Assert.Equal(SubscriptionStatus.Replaced, old.Status);
        Assert.Equal(SubscriptionStatus.Active, upgrade.Status);
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        _w.Gateway.Verify(g => g.DeleteSubscriptionAsync("sub_old", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Process_RenewalPaidOnTime_ShouldExtendFromThePreviousEnd()
    {
        _w.AddUser();
        var periodEnd = _w.Now.AddDays(3);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, periodEnd);
        var renewal = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, "pay_renewal",
            subscription.SubscriptionId, Order.KIND_RENEWAL);
        _w.PaymentAtProvider("pay_renewal", AsaasPaymentStatus.RECEIVED, 49.90m);

        Assert.Equal(PaymentEvent.RESULT_APPLIED, await _w.Apply.ProcessAsync(renewal));

        // Paid on time: the new period starts where the previous one ends (no day lost).
        Assert.Equal(PlanPeriod.Compute(_w.Now, periodEnd, _w.Settings.EffectivePlanPeriodDays).End, _w.Users.Get(1).PlanRenewsAt);
        Assert.True(_w.Users.Get(1).PlanRenewsAt > periodEnd.AddDays(_w.Settings.EffectivePlanPeriodDays - 1));
        Assert.Equal(periodEnd, subscription.CurrentPeriodStart);
    }

    [Fact]
    public async Task Process_RenewalWithScheduledDowngrade_ShouldApplyOnlyAtTheEndOfThePeriod()
    {
        _w.AddUser();
        var periodEnd = _w.Now.AddDays(3);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, periodEnd);
        subscription.ScheduledPlanKey = PlanCatalog.BASIC;
        var renewal = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, "pay_renewal",
            subscription.SubscriptionId, Order.KIND_RENEWAL);
        _w.PaymentAtProvider("pay_renewal", AsaasPaymentStatus.RECEIVED, 49.90m);

        await _w.Apply.ProcessAsync(renewal);

        Assert.Equal(periodEnd, renewal.ApplyAt);
        Assert.Null(renewal.AppliedAt);
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
    }

    [Fact]
    public async Task Process_RenewalOverdue_ShouldKeepThePlan_AndSendTheFirstNoticeOnce()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(-1));
        var renewal = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.BOLETO, "pay_renewal",
            subscription.SubscriptionId, Order.KIND_RENEWAL);
        _w.PaymentAtProvider("pay_renewal", AsaasPaymentStatus.OVERDUE, 49.90m, AsaasBillingType.BOLETO);

        await _w.Apply.ProcessAsync(renewal, AsaasWebhookEvents.PAYMENT_OVERDUE);
        await _w.Apply.ProcessAsync(renewal, AsaasWebhookEvents.PAYMENT_OVERDUE);

        Assert.Equal(SubscriptionStatus.Overdue, subscription.Status);
        Assert.Equal(OrderPaymentStatus.Pending, renewal.PaymentStatus);
        Assert.Equal(PlanCatalog.BASIC, _w.Users.Get(1).PlanKey);
        _w.Emails.Verify(e => e.SendPaymentOverdueAsync(It.IsAny<User>(), "Basic", 49.90m, It.IsAny<DateTime?>(), false), Times.Once);
    }
}
