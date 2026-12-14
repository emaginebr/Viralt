using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T006 (feature 019, contracts/api-billing-changes.md) — a renewal generated in advance by the provider is the
/// next charge, not a pending payment: <c>pendingOrderId</c> skips renewals due beyond
/// <c>Payments:RenewalNoticeDays</c>, <c>nextDueDate</c>/<c>nextChargeAmount</c>/<c>nextChargeOrderId</c> come
/// from it, and <c>upcoming</c>/<c>canCancel</c> are exposed on orders and checkouts.
/// </summary>
public class BillingEarlyRenewalTests
{
    private const string IP = "203.0.113.10";
    private readonly BillingWorld _w = new();

    private Order AddRenewal(Subscription subscription, DateTime? dueDate, decimal? amount = null,
        string method = PaymentMethods.PIX, OrderPaymentStatus status = OrderPaymentStatus.Pending)
    {
        var order = _w.AddPendingOrder(subscription.UserId, subscription.PlanKey, method, "pay_renewal_" + dueDate?.Ticks,
            subscription.SubscriptionId, Order.KIND_RENEWAL, amount);
        order.DueDate = dueDate;
        order.PaymentStatus = status;
        return order;
    }

    // ------------------------------------------------------------------ GET subscription

    [Fact]
    public async Task GetSubscription_RenewalDueBeyondTheWindow_ShouldBeTheNextCharge_NotAPendingPayment()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(20));
        var due = _w.Now.AddDays(18);
        var renewal = AddRenewal(subscription, due, amount: 97.50m);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Null(info.PendingOrderId);
        Assert.Equal(renewal.OrderId, info.NextChargeOrderId);
        Assert.Equal(due, info.NextDueDate);
        Assert.Equal(97.50m, info.NextChargeAmount);
    }

    [Fact]
    public async Task GetSubscription_RenewalJustAfterTheWindowEdge_ShouldStillBeUpcoming()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(20));
        AddRenewal(subscription, _w.Now.AddDays(5).AddMinutes(1));

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Null(info.PendingOrderId);
        Assert.NotNull(info.NextChargeOrderId);
    }

    [Theory]
    [InlineData(5)]   // exactly now + 5 days: inside the window
    [InlineData(3)]   // inside the window
    [InlineData(0)]   // due today
    [InlineData(-2)]  // overdue
    public async Task GetSubscription_RenewalInsideTheWindowOrOverdue_ShouldBeThePendingOrder(int dueInDays)
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(20));
        var due = _w.Now.AddDays(dueInDays);
        var renewal = AddRenewal(subscription, due);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(renewal.OrderId, info.PendingOrderId);
        // Still the order that pays the next monthly charge.
        Assert.Equal(renewal.OrderId, info.NextChargeOrderId);
        Assert.Equal(due, info.NextDueDate);
    }

    [Fact]
    public async Task GetSubscription_RenewalWithoutDueDate_ShouldBeThePendingOrder_AndTheDateComesFromTheSubscription()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(20);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        var renewal = AddRenewal(subscription, null);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(renewal.OrderId, info.PendingOrderId);
        Assert.Equal(end, info.NextDueDate);
    }

    [Fact]
    public async Task GetSubscription_WithCancelAtPeriodEnd_ShouldHaveNoNextCharge()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(20));
        subscription.CancelAtPeriodEnd = true;
        AddRenewal(subscription, _w.Now.AddDays(18));

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.True(info.CancelAtPeriodEnd);
        Assert.Null(info.NextDueDate);
        Assert.Null(info.NextChargeAmount);
        Assert.Null(info.NextChargeOrderId);
        Assert.Null(info.PendingOrderId);
    }

    [Fact]
    public async Task GetSubscription_WithoutRenewal_ShouldKeepTheNextChargeFromTheSubscription()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(20);
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(end, info.NextDueDate);
        Assert.Equal(99.90m, info.NextChargeAmount);
        Assert.Null(info.NextChargeOrderId);
        Assert.Null(info.PendingOrderId);
    }

    [Fact]
    public async Task GetSubscription_RenewalOfAnotherSubscription_ShouldNotBeTheNextCharge()
    {
        _w.AddUser();
        var old = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(-40), status: SubscriptionStatus.Canceled,
            gatewayId: "sub_old");
        var end = _w.Now.AddDays(20);
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        AddRenewal(old, _w.Now.AddDays(18));

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(PlanCatalog.BUSINESS, info.PlanKey);
        Assert.Null(info.NextChargeOrderId);
        Assert.Equal(end, info.NextDueDate);
        Assert.Equal(99.90m, info.NextChargeAmount);
    }

    [Fact]
    public async Task GetSubscription_PendingFirstCharge_ShouldStayThePendingOrder()
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, subscriptionId: subscription.SubscriptionId);
        order.DueDate = _w.Now.AddDays(30);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(order.OrderId, info.PendingOrderId);
        Assert.Null(info.NextChargeOrderId);
    }

    [Fact]
    public async Task GetSubscription_PendingUpgradeAndUpcomingRenewal_ShouldPointToTheUpgrade()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(20));
        var renewal = AddRenewal(subscription, _w.Now.AddDays(18));
        var upgrade = _w.AddPendingOrder(1, PlanCatalog.BUSINESS, PaymentMethods.PIX, "pay_upgrade", kind: Order.KIND_UPGRADE);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(upgrade.OrderId, info.PendingOrderId);
        Assert.Equal(renewal.OrderId, info.NextChargeOrderId);
    }

    // ------------------------------------------------------------------ RenewalNoticeDays

    [Theory]
    [InlineData(-1)]
    [InlineData(-30)]
    public void RenewalNoticeDays_Negative_ShouldFallBackToFive(int value)
    {
        var settings = new PaymentSettings { RenewalNoticeDays = value };

        Assert.Equal(PaymentSettings.DEFAULT_RENEWAL_NOTICE_DAYS, settings.EffectiveRenewalNoticeDays);
        Assert.Equal(5, settings.EffectiveRenewalNoticeDays);
    }

    [Fact]
    public void RenewalNoticeDays_Default_ShouldBeFive_AndZeroIsAccepted()
    {
        Assert.Equal(5, new PaymentSettings().EffectiveRenewalNoticeDays);
        Assert.Equal(0, new PaymentSettings { RenewalNoticeDays = 0 }.EffectiveRenewalNoticeDays);
    }

    [Fact]
    public async Task GetSubscription_NegativeNoticeDays_ShouldUseTheFiveDayWindow()
    {
        _w.Settings.RenewalNoticeDays = -3;
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(20));
        var inWindow = AddRenewal(subscription, _w.Now.AddDays(4));

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(inWindow.OrderId, info.PendingOrderId);
        Assert.True(_w.Billing.IsUpcomingRenewal(inWindow, _w.Now.AddDays(-2)));
        Assert.False(_w.Billing.IsUpcomingRenewal(inWindow, _w.Now));
    }

    [Fact]
    public async Task GetSubscription_CustomNoticeDays_ShouldMoveTheWindow()
    {
        _w.Settings.RenewalNoticeDays = 10;
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(20));
        var renewal = AddRenewal(subscription, _w.Now.AddDays(8));

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(renewal.OrderId, info.PendingOrderId);
    }

    // ------------------------------------------------------------------ upcoming / canCancel

    [Theory]
    [InlineData(Order.KIND_SUBSCRIPTION, OrderPaymentStatus.Pending, true)]
    [InlineData(Order.KIND_UPGRADE, OrderPaymentStatus.Pending, true)]
    [InlineData(Order.KIND_RENEWAL, OrderPaymentStatus.Pending, false)]
    [InlineData(Order.KIND_SUBSCRIPTION, OrderPaymentStatus.Paid, false)]
    [InlineData(Order.KIND_UPGRADE, OrderPaymentStatus.Canceled, false)]
    [InlineData(Order.KIND_SUBSCRIPTION, OrderPaymentStatus.Refused, false)]
    public void CanCancel_ShouldDependOnKindAndStatus(string kind, OrderPaymentStatus status, bool expected)
    {
        var order = new Order { Kind = kind, PaymentStatus = status };

        Assert.Equal(expected, BillingService.CanCancel(order));
    }

    [Theory]
    [InlineData(PaymentMethods.PIX)]
    [InlineData(PaymentMethods.BOLETO)]
    [InlineData(PaymentMethods.CREDIT_CARD)]
    public void CanCancel_PendingNonRenewal_ShouldNotDependOnTheMethod(string method)
    {
        Assert.True(BillingService.CanCancel(new Order { Kind = Order.KIND_UPGRADE, PaymentStatus = OrderPaymentStatus.Pending, PaymentMethod = method }));
        Assert.False(BillingService.CanCancel(new Order { Kind = Order.KIND_RENEWAL, PaymentStatus = OrderPaymentStatus.Pending, PaymentMethod = method }));
    }

    [Fact]
    public void IsUpcomingRenewal_ShouldOnlyHoldForPendingRenewalsBeyondTheWindow()
    {
        var now = _w.Now;
        var later = now.AddDays(10);

        Assert.True(_w.Billing.IsUpcomingRenewal(new Order { Kind = Order.KIND_RENEWAL, PaymentStatus = OrderPaymentStatus.Pending, DueDate = later }, now));
        Assert.False(_w.Billing.IsUpcomingRenewal(new Order { Kind = Order.KIND_RENEWAL, PaymentStatus = OrderPaymentStatus.Paid, DueDate = later }, now));
        Assert.False(_w.Billing.IsUpcomingRenewal(new Order { Kind = Order.KIND_SUBSCRIPTION, PaymentStatus = OrderPaymentStatus.Pending, DueDate = later }, now));
        Assert.False(_w.Billing.IsUpcomingRenewal(new Order { Kind = Order.KIND_UPGRADE, PaymentStatus = OrderPaymentStatus.Pending, DueDate = later }, now));
        Assert.False(_w.Billing.IsUpcomingRenewal(new Order { Kind = Order.KIND_RENEWAL, PaymentStatus = OrderPaymentStatus.Pending, DueDate = null }, now));
        Assert.False(_w.Billing.IsUpcomingRenewal(new Order { Kind = Order.KIND_RENEWAL, PaymentStatus = OrderPaymentStatus.Pending, DueDate = now.AddDays(5) }, now));
        Assert.False(_w.Billing.IsUpcomingRenewal(null, now));
    }

    [Fact]
    public async Task ListOrders_ShouldExposeUpcomingAndCanCancelPerOrder()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(20));
        var upcoming = AddRenewal(subscription, _w.Now.AddDays(18));
        var dueSoon = AddRenewal(subscription, _w.Now.AddDays(2), method: PaymentMethods.BOLETO);
        var upgrade = _w.AddPendingOrder(1, PlanCatalog.BUSINESS, PaymentMethods.CREDIT_CARD, "pay_upgrade", kind: Order.KIND_UPGRADE);
        var paidRenewal = AddRenewal(subscription, _w.Now.AddDays(25), status: OrderPaymentStatus.Paid);

        var result = await _w.Billing.ListOrdersAsync(1, 0, 20);
        var byId = result.Items.ToDictionary(o => o.OrderId);

        Assert.True(byId[upcoming.OrderId].Upcoming);
        Assert.False(byId[upcoming.OrderId].CanCancel);
        Assert.False(byId[dueSoon.OrderId].Upcoming);
        Assert.False(byId[dueSoon.OrderId].CanCancel);
        Assert.False(byId[upgrade.OrderId].Upcoming);
        Assert.True(byId[upgrade.OrderId].CanCancel);
        Assert.False(byId[paidRenewal.OrderId].Upcoming);
        Assert.False(byId[paidRenewal.OrderId].CanCancel);
        // The paid first order of the subscription.
        var paidFirst = result.Items.Single(o => o.Kind == Order.KIND_SUBSCRIPTION);
        Assert.False(paidFirst.Upcoming);
        Assert.False(paidFirst.CanCancel);
    }

    [Theory]
    [InlineData(18, true)]
    [InlineData(2, false)]
    [InlineData(-1, false)]
    public async Task GetOrderPayment_Renewal_ShouldExposeKindUpcomingAndNoCancel(int dueInDays, bool upcoming)
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(20));
        var renewal = AddRenewal(subscription, _w.Now.AddDays(dueInDays));
        renewal.StatusCheckedAt = _w.Now; // no provider poll in this test

        var checkout = await _w.Billing.GetOrderPaymentAsync(1, renewal.OrderId);

        Assert.Equal(Order.KIND_RENEWAL, checkout.Kind);
        Assert.Equal(upcoming, checkout.Upcoming);
        Assert.False(checkout.CanCancel);
    }

    [Theory]
    [InlineData(Order.KIND_SUBSCRIPTION, PaymentMethods.PIX)]
    [InlineData(Order.KIND_UPGRADE, PaymentMethods.BOLETO)]
    [InlineData(Order.KIND_UPGRADE, PaymentMethods.CREDIT_CARD)]
    public async Task GetOrderPayment_PendingNonRenewal_ShouldBeCancelable(string kind, string method)
    {
        _w.AddUser();
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, method, kind: kind);
        order.DueDate = _w.Now.AddDays(30);
        order.StatusCheckedAt = _w.Now;

        var checkout = await _w.Billing.GetOrderPaymentAsync(1, order.OrderId);

        Assert.Equal(kind, checkout.Kind);
        Assert.False(checkout.Upcoming);
        Assert.True(checkout.CanCancel);
    }

    [Fact]
    public async Task GetOrderPayment_PaidOrder_ShouldNotBeCancelable()
    {
        _w.AddUser();
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        order.PaymentStatus = OrderPaymentStatus.Paid;

        var checkout = await _w.Billing.GetOrderPaymentAsync(1, order.OrderId);

        Assert.Equal(Order.KIND_SUBSCRIPTION, checkout.Kind);
        Assert.False(checkout.Upcoming);
        Assert.False(checkout.CanCancel);
    }

    // ------------------------------------------------------------------ cancel order / subscribe

    [Theory]
    [InlineData(18)]
    [InlineData(2)]
    public async Task CancelOrder_Renewal_ShouldStillBeRefusedWithCancelRenewal(int dueInDays)
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(20));
        var renewal = AddRenewal(subscription, _w.Now.AddDays(dueInDays));

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _w.Billing.CancelOrderAsync(1, renewal.OrderId));

        Assert.Equal(BillingMessages.CANCEL_RENEWAL, ex.Message);
        Assert.Equal(OrderPaymentStatus.Pending, renewal.PaymentStatus);
    }

    [Fact]
    public async Task CancelOrder_PaidRenewal_ShouldStillAnswerCancelRenewal()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(20));
        var renewal = AddRenewal(subscription, _w.Now.AddDays(18), status: OrderPaymentStatus.Paid);

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _w.Billing.CancelOrderAsync(1, renewal.OrderId));

        Assert.Equal(BillingMessages.CANCEL_RENEWAL, ex.Message);
    }

    [Theory]
    [InlineData(18)]  // upcoming
    [InlineData(2)]   // inside the window
    public async Task Subscribe_UpgradeWithAPendingRenewal_ShouldNotBeBlocked(int dueInDays)
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(15));
        var renewal = AddRenewal(subscription, _w.Now.AddDays(dueInDays));
        _w.ProviderCreatesSubscription(value: 76.62m);

        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(PlanCatalog.BUSINESS), IP);

        Assert.Equal(CheckoutStatuses.PENDING, checkout.Status);
        Assert.Equal(Order.KIND_UPGRADE, checkout.Kind);
        Assert.True(checkout.CanCancel);
        Assert.False(checkout.Upcoming);
        Assert.Contains(_w.Orders.Store.Values, o => o.Kind == Order.KIND_UPGRADE && o.PaymentStatus == OrderPaymentStatus.Pending);
        Assert.NotEqual(renewal.OrderId, checkout.OrderId);
    }
}
