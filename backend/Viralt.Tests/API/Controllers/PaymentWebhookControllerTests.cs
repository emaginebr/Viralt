using System.Reflection;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.DTO.Asaas;
using Viralt.DTO.Settings;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T024 (feature 017, contracts/api-billing.md "Webhook") — <c>POST api/webhooks/payments</c>: anonymous route
/// authenticated by the <c>asaas-access-token</c> header (wrong/missing token → 401 without reading the body),
/// body up to 256 KB, invalid body and service failures still answer 200 (the provider queue never pauses).
/// </summary>
public class PaymentWebhookControllerTests
{
    private const string TOKEN = "whsec-test-token-1234567890";

    private readonly Mock<IPaymentWebhookService> _service = new();
    private readonly ListLogger<PaymentWebhookController> _logger = new();

    private PaymentWebhookController Controller(string body, string token, string configuredToken = TOKEN, TrackingStream stream = null)
    {
        var http = new DefaultHttpContext();
        http.Request.Body = stream ?? new TrackingStream(Encoding.UTF8.GetBytes(body ?? ""));
        if (token != null)
            http.Request.Headers[PaymentWebhookController.TOKEN_HEADER] = token;
        return new PaymentWebhookController(_service.Object,
            Options.Create(new AsaasSettings { ApiKey = BillingWorld.API_KEY, WebhookToken = configuredToken }), _logger)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
    }

    private const string VALID_BODY = """{"id":"evt_1","event":"PAYMENT_RECEIVED","payment":{"id":"pay_1","status":"RECEIVED","value":49.9}}""";

    [Fact]
    public async Task Receive_ShouldDelegate_AndAnswer200_WithTheRightToken()
    {
        var result = await Controller(VALID_BODY, TOKEN).Receive(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        _service.Verify(s => s.HandleAsync(It.Is<AsaasWebhookEvent>(n => n.Id == "evt_1" && n.Event == "PAYMENT_RECEIVED" && n.Payment.Id == "pay_1"),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("wrong-token")]
    [InlineData(TOKEN + "x")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Receive_ShouldAnswer401_WithoutReadingTheBody_WhenTheTokenIsWrong(string token)
    {
        var stream = new TrackingStream(Encoding.UTF8.GetBytes(VALID_BODY));

        var result = await Controller(VALID_BODY, token, stream: stream).Receive(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
        Assert.False(stream.WasRead);
        _service.Verify(s => s.HandleAsync(It.IsAny<AsaasWebhookEvent>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.DoesNotContain(TOKEN, _logger.AllText);
    }

    [Fact]
    public async Task Receive_ShouldAnswer401_WhenNoTokenIsConfigured()
    {
        var result = await Controller(VALID_BODY, "", configuredToken: "").Receive(CancellationToken.None);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"id\":")]
    [InlineData("")]
    public async Task Receive_ShouldAnswer200_ForAnInvalidBody(string body)
    {
        var result = await Controller(body, TOKEN).Receive(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        _service.Verify(s => s.HandleAsync(It.IsAny<AsaasWebhookEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Receive_ShouldAnswer200_WhenTheServiceFails()
    {
        _service.Setup(s => s.HandleAsync(It.IsAny<AsaasWebhookEvent>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("db down"));

        var result = await Controller(VALID_BODY, TOKEN).Receive(CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    [Fact]
    public void Receive_ShouldBeAnonymous_AndLimitedTo256KB()
    {
        Assert.NotNull(typeof(PaymentWebhookController).GetCustomAttribute<AllowAnonymousAttribute>());
        var method = typeof(PaymentWebhookController).GetMethod(nameof(PaymentWebhookController.Receive))!;
        Assert.NotNull(method.GetCustomAttribute<RequestSizeLimitAttribute>());
        Assert.Equal(256 * 1024, PaymentWebhookController.MAX_BODY_BYTES);
        Assert.Equal("api/webhooks/payments", typeof(PaymentWebhookController).GetCustomAttribute<RouteAttribute>()!.Template);
    }

    public sealed class TrackingStream : MemoryStream
    {
        public TrackingStream(byte[] buffer) : base(buffer) { }
        public bool WasRead { get; private set; }

        public override int Read(byte[] buffer, int offset, int count) { WasRead = true; return base.Read(buffer, offset, count); }
        public override int Read(Span<byte> buffer) { WasRead = true; return base.Read(buffer); }
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        { WasRead = true; return base.ReadAsync(buffer, offset, count, cancellationToken); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        { WasRead = true; return base.ReadAsync(buffer, cancellationToken); }
    }
}
