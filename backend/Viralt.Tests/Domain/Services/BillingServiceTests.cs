using System.Net;
using System.Text.Json;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T024 (feature 017, skill pagamento-asaas references/testes.md) — <see cref="BillingService"/> checkout:
/// double click (409 <c>subscription_pending</c>), saved card (save / use / replace / remove), upgrade with
/// proportional credit, card refusal (402 <c>payment_refused</c>), fixed messages and the leak test.
/// </summary>
public class BillingServiceTests
{
    private const string IP = "203.0.113.10";
    private readonly BillingWorld _w = new();

    // ------------------------------------------------------------------ subscribe

    [Fact]
    public async Task Subscribe_Pix_ShouldCreatePendingOrderWithQrCode_AndNotReleaseThePlan()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription();

        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP);

        Assert.Equal(CheckoutStatuses.PENDING, checkout.Status);
        Assert.Equal(49.90m, checkout.Amount);
        Assert.NotNull(checkout.Pix);
        Assert.Equal(BillingMessages.PENDING_PIX, checkout.Message);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
        var order = _w.Orders.Store.Values.Single();
        Assert.Equal(BillingWorld.GATEWAY_PAYMENT_ID, order.GatewayPaymentId);
        Assert.Equal(SubscriptionStatus.Pending, _w.Subscriptions.Store.Values.Single().Status);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r =>
            r.Value == 49.90m && r.BillingType == AsaasBillingType.PIX && r.Customer == BillingWorld.CUSTOMER_ID
            && r.CreditCard == null), It.IsAny<CancellationToken>()), Times.Once);
        _w.Gateway.Verify(g => g.CreateCustomerAsync(It.Is<AsaasCustomerRequest>(c => c.NotificationDisabled), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Subscribe_WithoutBillingProfile_ShouldAnswerBillingProfileRequired_ForPix()
    {
        _w.AddUser(withProfile: false);
        _w.ProviderCreatesSubscription();

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(BillingCodes.BILLING_PROFILE_REQUIRED, ex.Code);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Subscribe_DoubleClick_ShouldAnswer409SubscriptionPending_WhenTheLockIsHeld()
    {
        var w = new BillingWorld(lockFree: false);
        w.Lock.Setup(l => l.TryAcquireAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync((IAsyncDisposable)null);
        w.AddUser();
        w.ProviderCreatesSubscription();

        var ex = await Assert.ThrowsAsync<BillingException>(() => w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(BillingCodes.SUBSCRIPTION_PENDING, ex.Code);
        Assert.Equal(BillingMessages.IN_PROGRESS, ex.Message);
        Assert.Empty(w.Orders.Store);
        w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Subscribe_SecondClick_WithAnotherPlan_ShouldAnswer409SubscriptionPending_WithThePendingOrder()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription();
        var first = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP);

        var ex = await Assert.ThrowsAsync<BillingException>(() =>
            _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(PlanCatalog.BUSINESS), IP));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(BillingCodes.SUBSCRIPTION_PENDING, ex.Code);
        Assert.Equal(first.OrderId, ex.PendingOrderId);
        Assert.Single(_w.Orders.Store);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Subscribe_SecondClick_SamePlanAndMethod_ShouldAnswer409PaymentPending_WithTheSameCharge()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription();
        var first = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP);

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP));

        Assert.Equal(BillingCodes.PAYMENT_PENDING, ex.Code);
        Assert.Equal(first.OrderId, ex.Payment.OrderId);
        Assert.Single(_w.Orders.Store);
    }

    [Fact]
    public async Task Subscribe_CardRefusedByIssuer_ShouldAnswer402PaymentRefused_AndCloseTheOrder()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AsaasException("Payment provider: invalid data (400).", HttpStatusCode.BadRequest,
                new[] { AsaasErrorCodes.INVALID_CREDIT_CARD }));

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeCard(), IP));

        Assert.Equal(402, ex.StatusCode);
        Assert.Equal(BillingCodes.PAYMENT_REFUSED, ex.Code);
        Assert.Equal(BillingMessages.CARD_REFUSED, ex.Message);
        Assert.Equal(OrderPaymentStatus.Refused, _w.Orders.Store.Values.Single().PaymentStatus);
        Assert.Equal(SubscriptionStatus.Failed, _w.Subscriptions.Store.Values.Single().Status);
        Assert.Equal(PlanCatalog.FREE, _w.Users.Get(1).PlanKey);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, BillingCodes.PAYMENTS_UNAVAILABLE, BillingMessages.PAYMENT_UNAVAILABLE)]
    [InlineData((HttpStatusCode)429, BillingCodes.PAYMENTS_UNAVAILABLE, BillingMessages.PAYMENT_UNAVAILABLE)]
    [InlineData(HttpStatusCode.Unauthorized, BillingCodes.PAYMENTS_UNAVAILABLE, BillingMessages.PAYMENT_UNAVAILABLE)]
    public async Task Subscribe_ProviderFailure_ShouldAnswerAFixedMessage_NeverTheProviderOne(HttpStatusCode status, string code, string message)
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription();
        _w.Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AsaasException("Asaas says: chave inválida sk_live_xyz", status));

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP));

        Assert.Equal(code, ex.Code);
        Assert.Equal(message, ex.Message);
        Assert.Equal(OrderPaymentStatus.Canceled, _w.Orders.Store.Values.Single().PaymentStatus);
    }

    [Fact]
    public async Task Subscribe_ProviderRejectsThePayerData_ShouldAnswerTheFixedChargeInvalidMessage()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription();
        _w.Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AsaasException("O CPF informado é inválido (Asaas).", HttpStatusCode.BadRequest, new[] { "invalid_cpfCnpj" }));

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(), IP));

        Assert.Equal(BillingMessages.CHARGE_INVALID, ex.Message);
    }

    // ------------------------------------------------------------------ saved card

    [Fact]
    public async Task Subscribe_CardWithConsent_ShouldSaveTheTokenEncrypted_AndAnswerCardSaved()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.PENDING, 49.90m, AsaasBillingType.CREDIT_CARD,
            BillingWorld.GATEWAY_SUBSCRIPTION_ID);

        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeCard(saveCard: true), IP);

        Assert.True(checkout.CardSaved);
        Assert.Equal(BillingMessages.CARD_SAVED, checkout.CardSavedMessage);
        var saved = _w.SavedCards.Store[1];
        Assert.NotEqual(BillingWorld.CARD_TOKEN, saved.TokenEncrypted);
        Assert.DoesNotContain(BillingWorld.CARD_TOKEN, saved.TokenEncrypted);
        Assert.Equal(BillingWorld.CARD_TOKEN, _w.Protector.Unprotect(saved.TokenEncrypted));
        Assert.Equal("1111", saved.Last4);
        Assert.Equal(BillingWorld.CUSTOMER_ID, saved.GatewayCustomerId);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r =>
            r.CreditCardToken == BillingWorld.CARD_TOKEN && r.CreditCard == null && r.RemoteIp == IP), It.IsAny<CancellationToken>()));
        var card = await _w.Billing.GetSavedCardAsync(1);
        Assert.Equal("1111", card.Last4);
    }

    [Fact]
    public async Task Subscribe_CardWithoutConsent_ShouldNotTokenizeNorSave()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.PENDING, 49.90m, AsaasBillingType.CREDIT_CARD);

        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeCard(saveCard: false), IP);

        Assert.Null(checkout.CardSaved);
        Assert.Empty(_w.SavedCards.Store);
        _w.Gateway.Verify(g => g.TokenizeCreditCardAsync(It.IsAny<AsaasTokenizeCardRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Subscribe_TokenizationFails_ShouldNotBlockThePurchase_AndAnswerCardNotSaved()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.PENDING, 49.90m, AsaasBillingType.CREDIT_CARD);
        _w.Gateway.Setup(g => g.TokenizeCreditCardAsync(It.IsAny<AsaasTokenizeCardRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AsaasException("boom", HttpStatusCode.InternalServerError));

        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeCard(saveCard: true), IP);

        Assert.False(checkout.CardSaved);
        Assert.Equal(BillingMessages.CARD_NOT_SAVED, checkout.CardSavedMessage);
        Assert.Empty(_w.SavedCards.Store);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r => r.CreditCard != null), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Subscribe_UsingTheSavedCard_ShouldChargeTheDecryptedToken_WithoutCardData()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        SaveCard(1, BillingWorld.CUSTOMER_ID);
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.PENDING, 49.90m, AsaasBillingType.CREDIT_CARD);

        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeSavedCard(), IP);

        Assert.Equal("1111", checkout.Card.Last4);
        Assert.True(_w.Orders.Store.Values.Single().PaidWithSavedCard);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r =>
            r.CreditCardToken == BillingWorld.CARD_TOKEN && r.CreditCard == null && r.CreditCardHolderInfo == null), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Subscribe_SavedCardRefused_ShouldAnswerTheSavedCardMessage()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        SaveCard(1, BillingWorld.CUSTOMER_ID);
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.Gateway.Setup(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AsaasException("x", HttpStatusCode.BadRequest, new[] { AsaasErrorCodes.INVALID_CREDIT_CARD }));

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeSavedCard(), IP));

        Assert.Equal(BillingCodes.PAYMENT_REFUSED, ex.Code);
        Assert.Equal(BillingMessages.SAVED_CARD_REFUSED, ex.Message);
    }

    [Fact]
    public async Task Subscribe_SavedCardTampered_ShouldBeDiscarded_AndAnswerSavedCardUnavailable()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        var card = SaveCard(1, BillingWorld.CUSTOMER_ID);
        var bytes = Convert.FromBase64String(card.TokenEncrypted);
        bytes[^1] ^= 0xFF;
        card.TokenEncrypted = Convert.ToBase64String(bytes);
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeSavedCard(), IP));

        Assert.Equal(BillingCodes.SAVED_CARD_UNAVAILABLE, ex.Code);
        Assert.Equal(BillingMessages.NO_SAVED_CARD, ex.Message);
        Assert.Empty(_w.SavedCards.Store);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.IsAny<AsaasSubscriptionRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Subscribe_SavedCardOfAnotherPayer_ShouldBeDiscarded()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        SaveCard(1, "cus_other_payer");
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);

        var ex = await Assert.ThrowsAsync<BillingException>(() => _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeSavedCard(), IP));

        Assert.Equal(BillingCodes.SAVED_CARD_UNAVAILABLE, ex.Code);
        Assert.Empty(_w.SavedCards.Store);
    }

    [Fact]
    public async Task Subscribe_NewCardWithConsent_ShouldReplaceTheSavedCard()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        var old = SaveCard(1, BillingWorld.CUSTOMER_ID, token: "old-token-0000", last4: "9999");
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.PENDING, 49.90m, AsaasBillingType.CREDIT_CARD);

        await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeCard(saveCard: true), IP);

        var saved = Assert.Single(_w.SavedCards.Store.Values);
        Assert.Equal("1111", saved.Last4);
        Assert.Equal(BillingWorld.CARD_TOKEN, _w.Protector.Unprotect(saved.TokenEncrypted));
    }

    [Fact]
    public async Task DeleteSavedCard_ShouldRemoveIt()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        SaveCard(1, BillingWorld.CUSTOMER_ID);

        await _w.Billing.DeleteSavedCardAsync(1);

        Assert.Empty(_w.SavedCards.Store);
        Assert.Null(await _w.Billing.GetSavedCardAsync(1));
    }

    [Fact]
    public async Task UpdateProfile_WithAnotherDocument_ShouldRemoveTheSavedCard_AndResetTheCustomer()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        SaveCard(1, BillingWorld.CUSTOMER_ID);

        var (profile, message) = await _w.Billing.UpdateProfileAsync(1,
            new BillingProfileInfo { Name = "Empresa X", CpfCnpj = "11.222.333/0001-81" });

        Assert.Equal(BillingMessages.PROFILE_SAVED_CARD_REMOVED, message);
        Assert.Empty(_w.SavedCards.Store);
        Assert.Null(_w.Users.Get(1).GatewayCustomerId);
        Assert.Equal(BillingWorld.VALID_CNPJ, _w.Users.Get(1).CpfCnpj);
        Assert.DoesNotContain(BillingWorld.VALID_CNPJ, profile.CpfCnpj); // masked
    }

    [Fact]
    public async Task UpdateProfile_SameDocument_ShouldKeepTheSavedCard()
    {
        _w.AddUser(customerId: BillingWorld.CUSTOMER_ID);
        SaveCard(1, BillingWorld.CUSTOMER_ID);

        var (_, message) = await _w.Billing.UpdateProfileAsync(1, new BillingProfileInfo { Name = "Novo nome", CpfCnpj = BillingWorld.VALID_CPF });

        Assert.Equal(BillingMessages.PROFILE_SAVED, message);
        Assert.Single(_w.SavedCards.Store);
    }

    [Fact]
    public async Task UpdateProfile_InvalidDocument_ShouldBeRefused()
    {
        _w.AddUser();

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            _w.Billing.UpdateProfileAsync(1, new BillingProfileInfo { Name = "X", CpfCnpj = "111.111.111-11" }));
    }

    // ------------------------------------------------------------------ upgrade

    [Fact]
    public async Task Upgrade_ShouldChargeThePriceMinusTheProportionalCredit()
    {
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(15));
        _w.ProviderCreatesSubscription(value: 76.62m);

        var preview = await _w.Billing.PreviewAsync(1, PlanCatalog.BUSINESS);
        var checkout = await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(PlanCatalog.BUSINESS), IP);

        // 15 days ahead, today and the last day not counted: 14 remaining days of 30.
        Assert.Equal(PlanChangeKinds.UPGRADE, preview.ChangeKind);
        Assert.Equal(14, preview.ProrationDays);
        Assert.Equal(23.28m, preview.ProrationCredit);          // trunc(49.90 × 14 ÷ 30)
        Assert.Equal(76.62m, preview.TotalAmount);              // 99.90 − 23.28
        Assert.False(preview.MinimumApplied);
        Assert.Equal(76.62m, checkout.Amount);
        Assert.Equal(23.28m, checkout.ProrationCredit);
        var order = _w.Orders.Store.Values.Single(o => o.PaymentStatus == OrderPaymentStatus.Pending);
        Assert.Equal(Order.KIND_UPGRADE, order.Kind);
        _w.Gateway.Verify(g => g.CreateSubscriptionAsync(It.Is<AsaasSubscriptionRequest>(r => r.Value == 76.62m), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Upgrade_ShouldRespectTheMinimumCharge()
    {
        _w.Settings.MinimumChargeBrl = 80m;
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(15));

        var preview = await _w.Billing.PreviewAsync(1, PlanCatalog.BUSINESS);

        Assert.Equal(80m, preview.TotalAmount);
        Assert.True(preview.MinimumApplied);
    }

    [Fact]
    public async Task Upgrade_WithTheAccountOverdue_ShouldGiveNoCredit()
    {
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(15), status: SubscriptionStatus.Overdue);

        var preview = await _w.Billing.PreviewAsync(1, PlanCatalog.BUSINESS);

        Assert.Equal(0m, preview.ProrationCredit);
        Assert.Equal(99.90m, preview.TotalAmount);
    }

    [Fact]
    public async Task Upgrade_Paid_ShouldReplaceTheOldSubscription_AndRepositionTheFullValue()
    {
        _w.AddUser();
        var old = _w.AddActiveSubscription(1, PlanCatalog.BASIC, _w.Now.AddDays(15), gatewayId: "sub_old");
        _w.ProviderCreatesSubscription(value: 76.62m);
        await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(PlanCatalog.BUSINESS), IP);
        var order = _w.Orders.Store.Values.Single(o => o.Kind == Order.KIND_UPGRADE);
        _w.PaymentAtProvider(order.GatewayPaymentId, AsaasPaymentStatus.RECEIVED, 76.62m);

        await _w.Apply.ProcessAsync(order);

        Assert.Equal(PlanCatalog.BUSINESS, _w.Users.Get(1).PlanKey);
        Assert.Equal(SubscriptionStatus.Replaced, old.Status);
        _w.Gateway.Verify(g => g.DeleteSubscriptionAsync("sub_old", It.IsAny<CancellationToken>()));
        _w.Gateway.Verify(g => g.UpdateSubscriptionAsync(BillingWorld.GATEWAY_SUBSCRIPTION_ID,
            It.Is<AsaasSubscriptionUpdateRequest>(r => r.Value == 99.90m), It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task Subscribe_CheaperPlanWithASubscriptionInForce_ShouldPointToTheScheduledChange()
    {
        _w.AddUser();
        _w.AddActiveSubscription(1, PlanCatalog.BUSINESS, _w.Now.AddDays(15));

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() =>
            _w.Billing.SubscribeAsync(1, BillingWorld.SubscribePix(PlanCatalog.BASIC), IP));

        Assert.Equal(BillingMessages.DOWNGRADE_USE_PLAN, ex.Message);
    }

    // ------------------------------------------------------------------ leak test

    [Fact]
    public async Task NoLeak_CardDataAndProviderIdentity_NeverReachResponsesLogsEntitiesOrEmails()
    {
        _w.AddUser();
        _w.ProviderCreatesSubscription(billingType: AsaasBillingType.CREDIT_CARD);
        _w.PaymentAtProvider(BillingWorld.GATEWAY_PAYMENT_ID, AsaasPaymentStatus.CONFIRMED, 49.90m, AsaasBillingType.CREDIT_CARD,
            BillingWorld.GATEWAY_SUBSCRIPTION_ID);

        var responses = new List<object>
        {
            await _w.Billing.SubscribeAsync(1, BillingWorld.SubscribeCard(saveCard: true), IP)
        };
        var order = _w.Orders.Store.Values.Single();
        await _w.Apply.ProcessAsync(order);
        responses.Add(await _w.Billing.GetSubscriptionAsync(1));
        responses.Add(await _w.Billing.ListOrdersAsync(1, 0, 20));
        responses.Add(await _w.Billing.GetOrderPaymentAsync(1, order.OrderId));
        responses.Add(await _w.Billing.GetSavedCardAsync(1));
        responses.Add(await _w.Billing.GetProfileAsync(1));
        responses.Add(await _w.Billing.CancelSubscriptionAsync(1));

        var responseText = string.Join("\n", responses.Select(r => JsonSerializer.Serialize(r)));
        var logText = _w.AllLogs;
        var entityText = JsonSerializer.Serialize(new
        {
            Orders = _w.Orders.Store.Values.Select(o => new { o.OrderId, o.Amount, o.CardBrand, o.CardLast4, o.PixPayload, o.BoletoDigitableLine, o.PlanKey }),
            Subs = _w.Subscriptions.Store.Values.Select(s => new { s.SubscriptionId, s.CardBrand, s.CardLast4, s.PlanKey }),
            Cards = _w.SavedCards.Store.Values.Select(c => new { c.Brand, c.Last4, c.TokenEncrypted })
        });
        var emailText = string.Join("\n", _w.EmailCalls);
        Assert.NotEmpty(_w.EmailCalls);

        // Card data: never anywhere.
        foreach (var text in new[] { responseText, logText, entityText, emailText })
        {
            Assert.DoesNotContain(BillingWorld.CARD_NUMBER, text);
            Assert.DoesNotContain(BillingWorld.CARD_TOKEN, text);
            Assert.DoesNotContain("\"" + BillingWorld.CARD_CCV + "\"", text);
            Assert.DoesNotContain("ccv", text, StringComparison.OrdinalIgnoreCase);
        }

        // Provider identity: never in what the user sees (responses, e-mails).
        foreach (var text in new[] { responseText, emailText })
        {
            Assert.DoesNotContain("asaas", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(BillingWorld.CUSTOMER_ID, text);
            Assert.DoesNotContain(BillingWorld.GATEWAY_SUBSCRIPTION_ID, text);
            Assert.DoesNotContain(BillingWorld.GATEWAY_PAYMENT_ID, text);
            Assert.DoesNotContain("http", text, StringComparison.OrdinalIgnoreCase);
        }

        // Logs: no payer document nor e-mail either.
        Assert.DoesNotContain(BillingWorld.VALID_CPF, logText);
        Assert.DoesNotContain("@example.com", logText);
    }

    [Fact]
    public void BillingMessages_ShouldNeverNameTheProvider()
    {
        var messages = typeof(BillingMessages).GetFields()
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();

        Assert.NotEmpty(messages);
        Assert.All(messages, m => Assert.DoesNotContain("asaas", m, StringComparison.OrdinalIgnoreCase));
    }

    // ------------------------------------------------------------------ helpers

    private UserSavedCard SaveCard(long userId, string customerId, string token = BillingWorld.CARD_TOKEN, string last4 = "1111")
    {
        var card = new UserSavedCard
        {
            SavedCardId = userId,
            UserId = userId,
            GatewayCustomerId = customerId,
            TokenEncrypted = _w.Protector.Protect(token),
            Brand = "VISA",
            Last4 = last4,
            CreatedAt = _w.Now,
            UpdatedAt = _w.Now
        };
        _w.SavedCards.Store[userId] = card;
        return card;
    }
}
