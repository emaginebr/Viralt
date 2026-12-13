using Moq;
using Viralt.Domain.Models;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T024 (feature 017, contracts/api-billing.md "Webhook") — <see cref="Viralt.Domain.Services.PaymentWebhookService"/>:
/// every notice is recorded in <c>payment_events</c> (unique by provider event id → duplicates do nothing),
/// non-payment events and unknown charges are ignored, subscription charges create their order, failures are
/// recorded as <c>error</c> without throwing (the controller always answers 200).
/// </summary>
public class PaymentWebhookServiceTests
{
    private readonly BillingWorld _w = new();

    private static AsaasWebhookEvent Notice(string id, string eventName, string paymentId) => new()
    {
        Id = id,
        Event = eventName,
        Payment = paymentId == null ? null : new AsaasPaymentInfo { Id = paymentId, Status = AsaasPaymentStatus.CONFIRMED, Value = 1m }
    };

    private Order PendingOrder()
    {
        _w.AddUser();
        var subscription = _w.AddPendingSubscription(1, PlanCatalog.BASIC, PaymentMethods.PIX);
        return _w.AddPendingOrder(1, PlanCatalog.BASIC, PaymentMethods.PIX, subscriptionId: subscription.SubscriptionId);
    }

    [Fact]
    public async Task Handle_ShouldRecordTheEvent_AndApply_AfterReadingTheProvider()
    {
        var order = PendingOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.RECEIVED, 49.90m);

        var result = await _w.Webhook.HandleAsync(Notice("evt_1", "PAYMENT_RECEIVED", order.GatewayPaymentId));

        Assert.Equal(PaymentEvent.RESULT_APPLIED, result);
        var recorded = Assert.Single(_w.Events.Store);
        Assert.Equal("evt_1", recorded.GatewayEventId);
        Assert.Equal("PAYMENT_RECEIVED", recorded.Event);
        Assert.Equal(order.GatewayPaymentId, recorded.GatewayPaymentId);
        Assert.Equal(PaymentEvent.RESULT_APPLIED, recorded.Result);
        Assert.NotNull(recorded.ProcessedAt);
        Assert.Equal(PlanCatalog.BASIC, _w.Users.Get(1).PlanKey);
    }

    [Fact]
    public async Task Handle_ShouldBeIdempotent_ForTheSameEventId()
    {
        var order = PendingOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.CONFIRMED, 49.90m);
        var notice = Notice("evt_dup", "PAYMENT_CONFIRMED", order.GatewayPaymentId);

        await _w.Webhook.HandleAsync(notice);
        var second = await _w.Webhook.HandleAsync(notice);

        Assert.Equal(PaymentEvent.RESULT_DUPLICATE, second);
        Assert.Single(_w.Events.Store);
        _w.Gateway.Verify(g => g.GetPaymentAsync(order.GatewayPaymentId, It.IsAny<CancellationToken>()), Times.Once);
        _w.Emails.Verify(e => e.SendPaymentConfirmedAsync(It.IsAny<User>(), It.IsAny<Order>(), It.IsAny<string>(), It.IsAny<DateTime?>()), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldApplyOnce_WhenConfirmedAndReceivedBothArrive()
    {
        var order = PendingOrder();
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.RECEIVED, 49.90m);

        await _w.Webhook.HandleAsync(Notice("evt_a", "PAYMENT_CONFIRMED", order.GatewayPaymentId));
        var second = await _w.Webhook.HandleAsync(Notice("evt_b", "PAYMENT_RECEIVED", order.GatewayPaymentId));

        Assert.Equal(PaymentEvent.RESULT_IGNORED, second);
        Assert.Equal(2, _w.Events.Store.Count);
        _w.Emails.Verify(e => e.SendPaymentConfirmedAsync(It.IsAny<User>(), It.IsAny<Order>(), It.IsAny<string>(), It.IsAny<DateTime?>()), Times.Once);
    }

    [Theory]
    [InlineData("SUBSCRIPTION_CREATED", "pay_1")]
    [InlineData("TRANSFER_DONE", "pay_1")]
    [InlineData("PAYMENT_CONFIRMED", null)]
    [InlineData(null, "pay_1")]
    public async Task Handle_ShouldIgnore_NonPaymentOrIncompleteNotices(string eventName, string paymentId)
    {
        var result = await _w.Webhook.HandleAsync(Notice("evt_x", eventName, paymentId));

        Assert.Equal(PaymentEvent.RESULT_IGNORED, result);
        Assert.Equal(PaymentEvent.RESULT_IGNORED, Assert.Single(_w.Events.Store).Result);
        _w.Gateway.Verify(g => g.GetPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Handle_ShouldIgnore_NoticesWithoutId_WithoutRecording()
    {
        Assert.Equal(PaymentEvent.RESULT_IGNORED, await _w.Webhook.HandleAsync(Notice("", "PAYMENT_CONFIRMED", "pay_1")));
        Assert.Equal(PaymentEvent.RESULT_IGNORED, await _w.Webhook.HandleAsync(null));
        Assert.Equal(PaymentEvent.RESULT_IGNORED,
            await _w.Webhook.HandleAsync(Notice(new string('e', 500), "PAYMENT_CONFIRMED", "pay_1")));
        Assert.Empty(_w.Events.Store);
    }

    [Fact]
    public async Task Handle_ShouldAnswerUnknownPayment_ForChargesOfNoOrderNorSubscription()
    {
        _w.Gateway.Setup(g => g.GetPaymentAsync("pay_foreign", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasPaymentInfo { Id = "pay_foreign", Status = AsaasPaymentStatus.CONFIRMED, Value = 10m });

        var result = await _w.Webhook.HandleAsync(Notice("evt_f", "PAYMENT_CONFIRMED", "pay_foreign"));

        Assert.Equal(PaymentEvent.RESULT_UNKNOWN_PAYMENT, result);
    }

    [Fact]
    public async Task Handle_ShouldCreateTheRenewalOrder_ForANewChargeOfAnActiveSubscription()
    {
        _w.AddUser();
        var subscription = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(2));
        _w.Gateway.Setup(g => g.GetPaymentAsync("pay_renew", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasPaymentInfo
            {
                Id = "pay_renew", Status = AsaasPaymentStatus.PENDING, Value = 49.90m, BillingType = AsaasBillingType.PIX,
                Subscription = BillingWorld.GATEWAY_SUBSCRIPTION_ID, DueDate = BillingWorld.PlanPeriodDate(_w.Now.AddDays(2))
            });
        _w.Gateway.Setup(g => g.GetPixQrCodeAsync("pay_renew", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AsaasPixQrCodeInfo { Payload = "000201pix", EncodedImage = "iVBOR" });

        await _w.Webhook.HandleAsync(Notice("evt_r", AsaasWebhookEvents.PAYMENT_CREATED, "pay_renew"));

        var renewal = _w.Orders.Store.Values.Single(o => o.GatewayPaymentId == "pay_renew");
        Assert.Equal(Order.KIND_RENEWAL, renewal.Kind);
        Assert.Equal(subscription.SubscriptionId, renewal.SubscriptionId);
        Assert.Equal(OrderPaymentStatus.Pending, renewal.PaymentStatus);
        Assert.Equal(49.90m, renewal.Amount);
        _w.Emails.Verify(e => e.SendPaymentPendingAsync(It.IsAny<User>(), renewal, "Basic"), Times.Once);
    }

    [Fact]
    public async Task Handle_ShouldRecordError_AndNotThrow_WhenTheProviderFails()
    {
        var order = PendingOrder();
        _w.Gateway.Setup(g => g.GetPaymentAsync(order.GatewayPaymentId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AsaasException("Payment provider: HTTP 503.", System.Net.HttpStatusCode.ServiceUnavailable));

        var result = await _w.Webhook.HandleAsync(Notice("evt_e", "PAYMENT_RECEIVED", order.GatewayPaymentId));

        Assert.Equal(PaymentEvent.RESULT_ERROR, result);
        Assert.Equal(PaymentEvent.RESULT_ERROR, _w.Events.Store.Single().Result);
        Assert.Equal(OrderPaymentStatus.Pending, order.PaymentStatus);
    }

    [Fact]
    public async Task Handle_ShouldIgnore_WhenPaymentsAreDisabled()
    {
        _w.GatewaySettings.ApiKey = "";
        var order = PendingOrder();

        Assert.Equal(PaymentEvent.RESULT_IGNORED,
            await _w.Webhook.HandleAsync(Notice("evt_d", "PAYMENT_RECEIVED", order.GatewayPaymentId)));
        _w.Gateway.Verify(g => g.GetPaymentAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
