using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T028 (feature 017, contracts/api-billing.md) — subscription / preview / plan / cancel / orders of
/// <see cref="BillingService"/> and the reconciliation of <see cref="PaymentReconciliationService"/>:
/// scheduled change, cancellation at the end of the period, first and second overdue notice, back to Free
/// after the tolerance with the <c>plan-downgraded</c> e-mail, and the return when the account pays.
/// </summary>
public class BillingPlanAndReconciliationTests
{
    private readonly BillingWorld _w = new();

    // ------------------------------------------------------------------ subscription / preview

    [Fact]
    public async Task GetSubscription_FreeAccount_ShouldAnswerFreeWithoutStatus()
    {
        _w.AddUser();

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(PlanCatalog.FREE, info.PlanKey);
        Assert.Null(info.Status);
        Assert.Null(info.NextDueDate);
        Assert.False(info.CancelAtPeriodEnd);
    }

    [Fact]
    public async Task GetSubscription_ActiveAccount_ShouldAnswerTheNextChargeAndMethod()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(20);
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(PlanCatalog.BUSINESS, info.PlanKey);
        Assert.Equal(SubscriptionStatuses.ACTIVE, info.Status);
        Assert.Equal(end, info.NextDueDate);
        Assert.Equal(PaymentMethods.PIX, info.PaymentMethod);
        Assert.False(info.Overdue);
    }

    [Fact]
    public async Task GetSubscription_PendingFirstPayment_ShouldPointToThePendingOrder()
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, subscriptionId: subscription.SubscriptionId);

        var info = await _w.Billing.GetSubscriptionAsync(1);

        Assert.Equal(SubscriptionStatuses.PENDING, info.Status);
        Assert.Equal(order.OrderId, info.PendingOrderId);
        Assert.Equal(PlanCatalog.FREE, info.PlanKey);
    }

    [Fact]
    public async Task Preview_SamePlan_ShouldAnswerSame_AndCheaperPlanDowngradeAtTheEndOfThePeriod()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(10);
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);

        var same = await _w.Billing.PreviewAsync(1, PlanCatalog.BUSINESS);
        var down = await _w.Billing.PreviewAsync(1, PlanCatalog.BASIC);

        Assert.Equal(PlanChangeKinds.SAME, same.ChangeKind);
        Assert.Equal(PlanChangeKinds.DOWNGRADE, down.ChangeKind);
        Assert.Equal(0m, down.TotalAmount);
        Assert.Equal(end, down.EffectiveAt);
        Assert.Equal(49.90m, down.NextChargeAmount);
    }

    [Fact]
    public async Task Preview_UnknownPlan_ShouldBeRefused()
    {
        _w.AddUser();

        await Assert.ThrowsAsync<DomainValidationException>(() => _w.Billing.PreviewAsync(1, "gold"));
    }

    // ------------------------------------------------------------------ PUT plan

    [Fact]
    public async Task ChangePlan_ToAMoreExpensivePlan_ShouldAnswer402PaymentRequired()
    {
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(10));

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.ChangePlanAsync(1, PlanCatalog.BUSINESS));

        Assert.Equal(402, ex.StatusCode);
        Assert.Equal(BillingCodes.PAYMENT_REQUIRED, ex.Code);
        Assert.Equal(PlanCatalog.BUSINESS, ex.PlanKey);
    }

    [Fact]
    public async Task ChangePlan_FreeAccountToPaid_ShouldAnswer402PaymentRequired()
    {
        _w.AddUser();

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.ChangePlanAsync(1, PlanCatalog.BASIC));

        Assert.Equal(BillingCodes.PAYMENT_REQUIRED, ex.Code);
    }

    [Fact]
    public async Task ChangePlan_Downgrade_ShouldScheduleIt_KeepThePlan_AndChangeTheNextChargeAtTheProvider()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(10));

        var message = await _w.Billing.ChangePlanAsync(1, PlanCatalog.BASIC);

        Assert.Equal(BillingMessages.DOWNGRADE_SCHEDULED, message);
        Assert.Equal(PlanCatalog.BASIC, subscription.ScheduledPlanKey);
        Assert.Equal(PlanCatalog.BUSINESS, subscription.PlanKey);
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        _w.Gateway.Verify(g => g.UpdateSubscriptionAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID,
            It.Is<AsaasSubscriptionUpdateRequest>(r => r.Value == 49.90m && r.UpdatePendingPayments == false), It.IsAny<CancellationToken>()));
        var info = await _w.Billing.GetSubscriptionAsync(1);
        Assert.Equal(PlanCatalog.BASIC, info.ScheduledPlanKey);
    }

    [Fact]
    public async Task ChangePlan_BackToTheCurrentPlan_ShouldUndoTheScheduledChange()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(10));
        await _w.Billing.ChangePlanAsync(1, PlanCatalog.BASIC);

        var message = await _w.Billing.ChangePlanAsync(1, PlanCatalog.BUSINESS);

        Assert.Equal(BillingMessages.CHANGE_UNDONE, message);
        Assert.Null(subscription.ScheduledPlanKey);
        _w.Gateway.Verify(g => g.UpdateSubscriptionAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID,
            It.Is<AsaasSubscriptionUpdateRequest>(r => r.Value == 99.90m), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task ChangePlan_SamePlanWithoutPendingChange_ShouldAnswerNothingToUndo()
    {
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(10));

        Assert.Equal(BillingMessages.NOTHING_TO_UNDO, await _w.Billing.ChangePlanAsync(1, PlanCatalog.BUSINESS));
    }

    [Fact]
    public async Task ChangePlan_ToFree_ShouldCancelAtTheEndOfThePeriod()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(10);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);

        var message = await _w.Billing.ChangePlanAsync(1, PlanCatalog.FREE);

        Assert.Equal(BillingMessages.SUBSCRIPTION_CANCELED, message);
        Assert.True(subscription.CancelAtPeriodEnd);
        Assert.Equal(end, subscription.EndsAt);
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
    }

    // ------------------------------------------------------------------ DELETE subscription

    [Fact]
    public async Task Cancel_ShouldKeepThePlanUntilTheEndOfThePaidPeriod_DeleteAtTheProvider_AndSendTheEmail()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(10);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        var renewal = _w.AddPendingOrder(1, PlanCatalog.BUSINESS, PaymentMethods.PIX, "pay_renewal",
            subscription.SubscriptionId, Order.KIND_RENEWAL);

        var message = await _w.Billing.CancelSubscriptionAsync(1);

        Assert.Equal(BillingMessages.SUBSCRIPTION_CANCELED, message);
        Assert.True(subscription.CancelAtPeriodEnd);
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.Equal(end, subscription.EndsAt);
        Assert.Equal(OrderPaymentStatus.Canceled, renewal.PaymentStatus);
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        _w.Gateway.Verify(g => g.DeleteSubscriptionAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID, It.IsAny<CancellationToken>()));
        _w.Emails.Verify(e => e.SendSubscriptionCanceledAsync(It.IsAny<User>(), "Business", end), Times.Once);
        Assert.Equal(BillingMessages.ALREADY_CANCELED, await _w.Billing.CancelSubscriptionAsync(1));
    }

    [Fact]
    public async Task Cancel_WithTheCoverageAlreadyOver_ShouldReturnToFreeRightAway()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(-2), status: SubscriptionStatus.Overdue);

        await _w.Billing.CancelSubscriptionAsync(1);

        Assert.Equal(SubscriptionStatus.Canceled, subscription.Status);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        _w.Emails.Verify(e => e.SendSubscriptionCanceledAsync(It.IsAny<User>(), "Business", null), Times.Once);
    }

    [Fact]
    public async Task Cancel_PendingFirstPayment_ShouldCancelThePendingSubscription()
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, subscriptionId: subscription.SubscriptionId);

        var message = await _w.Billing.CancelSubscriptionAsync(1);

        Assert.Equal(BillingMessages.PENDING_SUBSCRIPTION_CANCELED, message);
        Assert.Equal(SubscriptionStatus.Failed, subscription.Status);
        Assert.Equal(OrderPaymentStatus.Canceled, order.PaymentStatus);
    }

    [Fact]
    public async Task Cancel_WithoutSubscription_ShouldBeRefused()
    {
        _w.AddUser();

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _w.Billing.CancelSubscriptionAsync(1));

        Assert.Equal(BillingMessages.NO_SUBSCRIPTION, ex.Message);
    }

    [Fact]
    public async Task KeepSubscription_AfterCancel_ShouldRestoreItAtTheProvider()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(10));
        await _w.Billing.CancelSubscriptionAsync(1);
        _w.Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasSubscriptionInfo { Id = "sub_restored", Value = 99.90m, Status = "ACTIVE" });

        var message = await _w.Billing.ChangePlanAsync(1, PlanCatalog.BUSINESS);

        Assert.Equal(BillingMessages.CANCEL_UNDONE, message);
        Assert.False(subscription.CancelAtPeriodEnd);
        Assert.Null(subscription.EndsAt);
        Assert.Equal("sub_restored", subscription.GatewaySubscriptionId);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r =>
            r.Value == 99.90m && r.Customer == BillingWorld.CUSTOMER_ID), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task KeepSubscription_PixWithoutProviderCustomer_ShouldRecreateTheCustomer()
    {
        // A CPF/CNPJ change drops the provider customer; "manter assinatura" must still work for PIX/boleto.
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(10));
        await _w.Billing.CancelSubscriptionAsync(1);
        _w.Gateway.Setup(g => g.FindCustomerByCpfCnpjAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((AsaasCustomerInfo)null);
        _w.Gateway.Setup(g => g.CreateCustomerAsync(It.IsAny<AsaasCustomerRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasCustomerInfo { Id = BillingWorld.CUSTOMER_ID });
        _w.Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasSubscriptionInfo { Id = "sub_restored", Value = 99.90m, Status = "ACTIVE" });

        var message = await _w.Billing.ChangePlanAsync(1, PlanCatalog.BUSINESS);

        Assert.Equal(BillingMessages.CANCEL_UNDONE, message);
        Assert.Equal("sub_restored", subscription.GatewaySubscriptionId);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r =>
            r.Customer == BillingWorld.CUSTOMER_ID), It.IsAny<CancellationToken>()), Times.Once);
    }

    // ------------------------------------------------------------------ orders

    [Fact]
    public async Task ListOrders_ShouldPageTheOwnOrders_NewestFirst()
    {
        _w.AddUser();
        _w.AddUser(2);
        for (var i = 0; i < 3; i++)
        {
            _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, $"pay_{i}").PaymentStatus = OrderPaymentStatus.Expired;
            _w.Clock.Advance(TimeSpan.FromMinutes(1));
        }
        _w.AddPendingOrder(2, PlanCatalog.BASIC, PaymentMethods.PIX, "pay_other");

        var page1 = await _w.Billing.ListOrdersAsync(1, 0, 2);
        var page2 = await _w.Billing.ListOrdersAsync(1, 2, 2);

        Assert.Equal(2, page1.Items.Count);
        Assert.True(page1.HasMore);
        Assert.Single(page2.Items);
        Assert.False(page2.HasMore);
        Assert.True(page1.Items[0].CreatedAt >= page1.Items[1].CreatedAt);
        Assert.All(page1.Items.Concat(page2.Items), o => Assert.Equal(CheckoutStatuses.EXPIRED, o.Status));
    }

    [Fact]
    public async Task GetOrderPayment_OfAnotherAccount_ShouldBeNotFound()
    {
        _w.AddUser();
        _w.AddUser(2);
        var order = _w.AddPendingOrder(2, PlanCatalog.BASIC, PaymentMethods.PIX);

        await Assert.ThrowsAsync<NotFoundException>(() => _w.Billing.GetOrderPaymentAsync(1, order.OrderId));
    }

    [Fact]
    public async Task CancelOrder_NotPending_ShouldBeRefused()
    {
        _w.AddUser();
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        order.PaymentStatus = OrderPaymentStatus.Paid;

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _w.Billing.CancelOrderAsync(1, order.OrderId));

        Assert.Equal(BillingMessages.CANCEL_NOT_PENDING, ex.Message);
    }

    // ------------------------------------------------------------------ reconciliation

    [Fact]
    public async Task Reconcile_PendingOrderPaidWithoutNotice_ShouldApplyThePlan()
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        var order = _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, subscriptionId: subscription.SubscriptionId);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.RECEIVED, 49.90m);

        var ids = await _w.Reconciliation.ListPendingOrderIdsAsync(50);
        foreach (var id in ids)
            await _w.Reconciliation.ReconcileOrderAsync(id);

        Assert.Contains(order.OrderId, ids);
        Assert.Equal(OrderPaymentStatus.Paid, order.PaymentStatus);
        Assert.Equal(PlanCatalog.BASIC, _w.Users.Get(1).PlanKey);
    }

    [Fact]
    public async Task Reconcile_ScheduledDowngradePaidEarly_ShouldApplyOnlyAtTheEndOfThePeriod()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(3);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        await _w.Billing.ChangePlanAsync(1, PlanCatalog.BASIC);
        var charge = new AsaasPaymentInfo
        {
            Id = "pay_renewal", Status = AsaasPaymentStatus.PENDING, Value = 49.90m, BillingType = AsaasBillingType.PIX,
            Subscription = BillingWorld.GATEWAY_SUBSCRIPTION_ID, DueDate = BillingWorld.PlanPeriodDate(end)
        };
        var renewal = await _w.Apply.EnsureSubscriptionOrderAsync(subscription, charge);
        Assert.Equal(PlanCatalog.BASIC, renewal.PlanKey);
        _w.PaymentAtProvider("pay_renewal", AsaasPaymentStatus.RECEIVED, 49.90m);

        await _w.Apply.ProcessAsync(renewal);

        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);   // still the paid plan
        Assert.Equal(end, renewal.ApplyAt);
        Assert.Empty(await _w.Reconciliation.ListDueToApplyOrderIdsAsync(50));

        _w.Clock.Advance(TimeSpan.FromDays(3) + TimeSpan.FromMinutes(1));
        foreach (var id in await _w.Reconciliation.ListDueToApplyOrderIdsAsync(50))
            await _w.Reconciliation.ApplyDueOrderAsync(id);

        Assert.Equal(PlanCatalog.BASIC, _w.Users.Get(1).PlanKey);
        Assert.Equal(PlanCatalog.BASIC, subscription.PlanKey);
        Assert.Null(subscription.ScheduledPlanKey);
        Assert.True(_w.Users.Get(1).PlanRenewsAt > end);
    }

    [Fact]
    public async Task Reconcile_CanceledSubscription_ShouldEndWithThePeriod_AndSendPlanDowngraded()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(2);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        await _w.Billing.CancelSubscriptionAsync(1);
        Assert.Empty(await _w.Reconciliation.ListEndedCanceledSubscriptionIdsAsync());

        _w.Clock.Advance(TimeSpan.FromDays(2) + TimeSpan.FromMinutes(1));
        var ended = await _w.Reconciliation.ListEndedCanceledSubscriptionIdsAsync();
        foreach (var id in ended)
            await _w.Reconciliation.FinishCanceledSubscriptionAsync(id);
        foreach (var id in ended)
            await _w.Reconciliation.FinishCanceledSubscriptionAsync(id); // second replica: no effect

        Assert.Equal(new[] { subscription.SubscriptionId }, ended);
        Assert.Equal(SubscriptionStatus.Canceled, subscription.Status);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        _w.Emails.Verify(e => e.SendPlanDowngradedAsync(It.IsAny<User>(), "Business"), Times.Once);
    }

    [Fact]
    public async Task Reconcile_Overdue_FirstNotice_SecondNotice_FreeAfterTolerance_AndReturnWhenPaid()
    {
        _w.AddUser();
        var end = _w.Now;
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        var renewal = _w.AddPendingOrder(1, PlanCatalog.BUSINESS, PaymentMethods.PIX, "pay_renewal",
            subscription.SubscriptionId, Order.KIND_RENEWAL);

        // Day 0: the renewal is overdue → subscription Overdue, plan kept, first notice (once).
        _w.Clock.Advance(TimeSpan.FromHours(1));
        _w.PaymentAtProvider("pay_renewal", AsaasPaymentStatus.OVERDUE, 99.90m);
        await _w.Apply.ProcessAsync(renewal);
        await _w.Apply.ProcessAsync(renewal);
        Assert.Equal(SubscriptionStatus.Overdue, subscription.Status);
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        Assert.Equal(OrderPaymentStatus.Pending, renewal.PaymentStatus);
        _w.Emails.Verify(e => e.SendPaymentOverdueAsync(It.IsAny<User>(), "Business", 99.90m, It.IsAny<DateTime?>(), false), Times.Once);

        // Before OverdueSecondNoticeDays: no reminder.
        _w.Gateway.Setup(g => g.ListSubscriptionPaymentsAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AsaasPaymentInfo>());
        await _w.Reconciliation.ReconcileSubscriptionDailyAsync(subscription.SubscriptionId);
        _w.Emails.Verify(e => e.SendPaymentOverdueAsync(It.IsAny<User>(), It.IsAny<string>(), It.IsAny<decimal>(), It.IsAny<DateTime?>(), true), Times.Never);

        // Day 3: second notice (once, even with two runs).
        _w.Clock.Advance(TimeSpan.FromDays(_w.Settings.OverdueSecondNoticeDays));
        await _w.Reconciliation.ReconcileSubscriptionDailyAsync(subscription.SubscriptionId);
        await _w.Reconciliation.ReconcileSubscriptionDailyAsync(subscription.SubscriptionId);
        _w.Emails.Verify(e => e.SendPaymentOverdueAsync(It.IsAny<User>(), "Business", 99.90m, It.IsAny<DateTime?>(), true), Times.Once);
        Assert.Equal(2, subscription.OverdueNotices);

        // Still within the tolerance: nothing expires.
        Assert.Empty(await _w.Reconciliation.ListExpiredPlanUserIdsAsync(50));

        // After GraceDays: back to Free with "plan-downgraded" (once).
        _w.Clock.Advance(TimeSpan.FromDays(_w.Settings.EffectiveGraceDays));
        var expired = await _w.Reconciliation.ListExpiredPlanUserIdsAsync(50);
        Assert.Equal(new long[] { 1 }, expired);
        await _w.Reconciliation.ExpirePlanAsync(1);
        await _w.Reconciliation.ExpirePlanAsync(1);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        _w.Emails.Verify(e => e.SendPlanDowngradedAsync(It.IsAny<User>(), "Business"), Times.Once);
        Assert.Contains(_w.EmailCalls, c => c.StartsWith("plan-downgraded"));

        // The account pays the overdue renewal: the plan comes back with a new period from today.
        _w.PaymentAtProvider("pay_renewal", AsaasPaymentStatus.RECEIVED, 99.90m);
        Assert.Equal(PaymentEvent.RESULT_APPLIED, await _w.Apply.ProcessAsync(renewal));
        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        Assert.Equal(SubscriptionStatus.Active, subscription.Status);
        Assert.Equal(0, subscription.OverdueNotices);
        Assert.Null(subscription.OverdueSince);
        Assert.True(_w.Users.Get(1).PlanRenewsAt > _w.Now.AddDays(_w.Settings.EffectivePlanPeriodDays - 1));
    }

    [Fact]
    public async Task ExpirePlan_WithinTheCoverage_ShouldDoNothing()
    {
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(5));

        await _w.Reconciliation.ExpirePlanAsync(1);

        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        _w.Emails.Verify(e => e.SendPlanDowngradedAsync(It.IsAny<User>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ReconcileDaily_MissedRenewalNotice_ShouldCreateTheRenewalOrder_WithThePendingEmail()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(1));
        _w.Gateway.Setup(g => g.ListSubscriptionPaymentsAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AsaasPaymentInfo>
            {
                new() { Id = "pay_missed", Status = AsaasPaymentStatus.PENDING, Value = 99.90m, BillingType = AsaasBillingType.PIX,
                    Subscription = BillingWorld.GATEWAY_SUBSCRIPTION_ID, DueDate = BillingWorld.PlanPeriodDate(_w.Now.AddDays(1)) }
            });

        await _w.Reconciliation.ReconcileSubscriptionDailyAsync(subscription.SubscriptionId);
        await _w.Reconciliation.ReconcileSubscriptionDailyAsync(subscription.SubscriptionId);

        var renewal = Assert.Single(_w.Orders.Store.Values, o => o.Kind == Order.KIND_RENEWAL);
        Assert.Equal("pay_missed", renewal.GatewayPaymentId);
        _w.Emails.Verify(e => e.SendPaymentPendingAsync(It.IsAny<User>(), It.IsAny<Order>(), "Business"), Times.Once);
    }

    [Fact]
    public async Task ReconcileDaily_ProviderOutOfLine_ShouldRealignNextDueDateAndValue()
    {
        _w.AddUser();
        var end = _w.Now.AddDays(10);
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, end);
        _w.Gateway.Setup(g => g.ListSubscriptionPaymentsAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<AsaasPaymentInfo>());
        _w.Gateway.Setup(g => g.GetSubscriptionAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasSubscriptionInfo { Id = BillingWorld.GATEWAY_SUBSCRIPTION_ID, Value = 76.62m, NextDueDate = "2027-02-01" });

        await _w.Reconciliation.ReconcileSubscriptionDailyAsync(subscription.SubscriptionId);

        _w.Gateway.Verify(g => g.UpdateSubscriptionAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID,
            It.Is<AsaasSubscriptionUpdateRequest>(r => r.Value == 99.90m && r.NextDueDate != "2027-02-01"), It.IsAny<CancellationToken>()), Times.Once);
    }
}
