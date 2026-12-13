using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Auth;
using Viralt.API.Controllers;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Services;
using Viralt.DTO.Asaas;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T024 / T028 (feature 017, contracts/api-billing.md) — the authenticated routes of <see cref="BillingController"/>:
/// codes and statuses of the billing errors (409 <c>subscription_pending</c>, 402 <c>payment_refused</c> /
/// <c>payment_required</c>, 400 <c>billing_profile_required</c>), fixed message on unexpected failures (never
/// the provider text), interactive session on the payment routes and <see cref="SensitivePayloadAttribute"/>.
/// </summary>
public class BillingControllerRoutesTests
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private readonly Mock<IBillingService> _service = new();
    private readonly ListLogger<BillingController> _log = new();

    private BillingController Controller() => TeamFixture.WithUser(new BillingController(
        Options.Create(new AsaasSettings { ApiKey = BillingWorld.API_KEY }), Options.Create(new PaymentSettings()),
        _service.Object, _log), 7);

    private static (int Status, JsonElement Body) Read(IActionResult result)
    {
        var obj = Assert.IsAssignableFrom<ObjectResult>(result);
        var json = JsonSerializer.Serialize(obj.Value, obj.Value!.GetType(), Web);
        return (obj.StatusCode ?? 200, JsonDocument.Parse(json).RootElement.Clone());
    }

    [Fact]
    public async Task Subscribe_ShouldAnswer201WithTheCheckout_ForTheLoggedUser()
    {
        _service.Setup(s => s.SubscribeAsync(7, It.IsAny<SubscribeInfo>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PaymentCheckoutInfo { OrderId = 5, Status = CheckoutStatuses.PENDING, Message = BillingMessages.PENDING_PIX });

        var (status, body) = Read(await Controller().Subscribe(BillingWorld.SubscribePix(), default));

        Assert.Equal(201, status);
        Assert.True(body.GetProperty("sucesso").GetBoolean());
        Assert.Equal(5, body.GetProperty("payment").GetProperty("orderId").GetInt64());
    }

    [Fact]
    public async Task Subscribe_DoubleClick_ShouldAnswer409SubscriptionPending_WithThePendingOrder()
    {
        _service.Setup(s => s.SubscribeAsync(7, It.IsAny<SubscribeInfo>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BillingException(409, BillingCodes.SUBSCRIPTION_PENDING, BillingMessages.SUBSCRIPTION_PENDING) { PendingOrderId = 42 });

        var (status, body) = Read(await Controller().Subscribe(BillingWorld.SubscribePix(), default));

        Assert.Equal(409, status);
        Assert.False(body.GetProperty("sucesso").GetBoolean());
        Assert.Equal("subscription_pending", body.GetProperty("code").GetString());
        Assert.Equal(42, body.GetProperty("pendingOrderId").GetInt64());
        Assert.Equal(BillingMessages.SUBSCRIPTION_PENDING, body.GetProperty("mensagem").GetString());
    }

    [Fact]
    public async Task Subscribe_Refused_ShouldAnswer402PaymentRefused()
    {
        _service.Setup(s => s.SubscribeAsync(7, It.IsAny<SubscribeInfo>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BillingException(402, BillingCodes.PAYMENT_REFUSED, BillingMessages.CARD_REFUSED));

        var (status, body) = Read(await Controller().Subscribe(BillingWorld.SubscribeCard(), default));

        Assert.Equal(402, status);
        Assert.Equal("payment_refused", body.GetProperty("code").GetString());
        Assert.False(body.TryGetProperty("requiresPayment", out _));
    }

    [Fact]
    public async Task ChangePlan_Upgrade_ShouldAnswer402PaymentRequired_WithRequiresPaymentAndPlanKey()
    {
        _service.Setup(s => s.ChangePlanAsync(7, PlanCatalog.BUSINESS, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BillingException(402, BillingCodes.PAYMENT_REQUIRED, BillingMessages.UPGRADE_REQUIRES_PAYMENT) { PlanKey = PlanCatalog.BUSINESS });

        var (status, body) = Read(await Controller().ChangePlan(new ChangePlanInfo { PlanKey = PlanCatalog.BUSINESS }, default));

        Assert.Equal(402, status);
        Assert.Equal("payment_required", body.GetProperty("code").GetString());
        Assert.True(body.GetProperty("requiresPayment").GetBoolean());
        Assert.Equal("business", body.GetProperty("planKey").GetString());
    }

    [Fact]
    public async Task Subscribe_WithoutProfile_ShouldAnswer400BillingProfileRequired()
    {
        _service.Setup(s => s.SubscribeAsync(7, It.IsAny<SubscribeInfo>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new BillingException(400, BillingCodes.BILLING_PROFILE_REQUIRED, BillingMessages.PROFILE_REQUIRED));

        var (status, body) = Read(await Controller().Subscribe(BillingWorld.SubscribePix(), default));

        Assert.Equal(400, status);
        Assert.Equal("billing_profile_required", body.GetProperty("code").GetString());
    }

    [Fact]
    public async Task UnexpectedFailure_ShouldAnswer500WithAFixedMessage_NeverTheProviderText()
    {
        _service.Setup(s => s.GetSubscriptionAsync(7))
            .ThrowsAsync(new AsaasException("Asaas: access_token $aact_hmlg_000Mzkw inválido em https://api-sandbox.asaas.com/v3/"));

        var result = await Controller().GetSubscription();
        var obj = Assert.IsAssignableFrom<ObjectResult>(result);
        var json = JsonSerializer.Serialize(obj.Value, obj.Value!.GetType(), Web);

        Assert.Equal(500, obj.StatusCode);
        Assert.Equal(BillingMessages.UNEXPECTED, JsonDocument.Parse(json).RootElement.GetProperty("mensagem").GetString());
        Assert.DoesNotContain("asaas", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("aact", json);
    }

    [Fact]
    public async Task OrderOfAnotherAccount_ShouldAnswer404()
    {
        _service.Setup(s => s.GetOrderPaymentAsync(7, 99, It.IsAny<CancellationToken>())).ThrowsAsync(new NotFoundException());

        var result = await Controller().GetOrderPayment(99, default);

        Assert.Equal(404, Assert.IsAssignableFrom<IStatusCodeActionResult>(result).StatusCode);
    }

    [Fact]
    public async Task Orders_ShouldPassTheLoggedUserAndPaging()
    {
        _service.Setup(s => s.ListOrdersAsync(7, 20, 10)).ReturnsAsync(new OrderListResult { Sucesso = true, HasMore = true });

        var (status, body) = Read(await Controller().ListOrders(20, 10));

        Assert.Equal(200, status);
        Assert.True(body.GetProperty("hasMore").GetBoolean());
        _service.Verify(s => s.ListOrdersAsync(7, 20, 10), Times.Once);
    }

    [Fact]
    public async Task CancelSubscription_ShouldAnswerTheServiceMessage()
    {
        _service.Setup(s => s.CancelSubscriptionAsync(7, It.IsAny<CancellationToken>())).ReturnsAsync(BillingMessages.SUBSCRIPTION_CANCELED);

        var (status, body) = Read(await Controller().CancelSubscription(default));

        Assert.Equal(200, status);
        Assert.Equal(BillingMessages.SUBSCRIPTION_CANCELED, body.GetProperty("mensagem").GetString());
    }

    [Theory]
    [InlineData(nameof(BillingController.Subscribe))]
    [InlineData(nameof(BillingController.ChangePlan))]
    [InlineData(nameof(BillingController.CancelSubscription))]
    [InlineData(nameof(BillingController.UpdateSubscriptionCard))]
    [InlineData(nameof(BillingController.GetProfile))]
    [InlineData(nameof(BillingController.UpdateProfile))]
    [InlineData(nameof(BillingController.GetSavedCard))]
    [InlineData(nameof(BillingController.DeleteSavedCard))]
    [InlineData(nameof(BillingController.CancelOrder))]
    public void PaymentRoutes_ShouldRequireAnInteractiveSession(string action)
    {
        var method = typeof(BillingController).GetMethod(action)!;

        Assert.Equal(PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY, method.GetCustomAttribute<AuthorizeAttribute>()!.Policy);
    }

    [Theory]
    [InlineData(nameof(BillingController.GetSubscription))]
    [InlineData(nameof(BillingController.Preview))]
    [InlineData(nameof(BillingController.ListOrders))]
    public void ReadRoutes_ShouldBeAuthenticated_AndAllowPersonalAccessTokens(string action)
    {
        var authorize = typeof(BillingController).GetMethod(action)!.GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(authorize);
        Assert.Null(authorize!.Policy);
    }

    [Theory]
    [InlineData(nameof(BillingController.Subscribe))]
    [InlineData(nameof(BillingController.UpdateSubscriptionCard))]
    [InlineData(nameof(BillingController.UpdateProfile))]
    public void RoutesWithCardOrDocument_ShouldCarrySensitivePayload(string action)
    {
        Assert.NotNull(typeof(BillingController).GetMethod(action)!.GetCustomAttribute<SensitivePayloadAttribute>());
    }

    [Fact]
    public void SensitivePayload_InvalidModel_ShouldAnswerAFixedMessage_WithoutEchoingTheInput()
    {
        var http = new DefaultHttpContext();
        var actionContext = new ActionContext(http, new RouteData(), new ActionDescriptor());
        actionContext.ModelState.AddModelError("payment.creditCard.number", "The value '4111111111111111' is not valid.");
        var context = new ActionExecutingContext(actionContext, new List<IFilterMetadata>(), new Dictionary<string, object?>(), new object());

        new SensitivePayloadAttribute().OnActionExecuting(context);

        var result = Assert.IsType<BadRequestObjectResult>(context.Result);
        var json = JsonSerializer.Serialize(result.Value, result.Value!.GetType(), Web);
        Assert.Equal(BillingMessages.INVALID_DATA, JsonDocument.Parse(json).RootElement.GetProperty("mensagem").GetString());
        Assert.DoesNotContain("4111", json);
        Assert.DoesNotContain("creditCard", json);
    }
}
