using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Moq;
using Newtonsoft.Json.Linq;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;

namespace Viralt.Tests.Infra.AppServices;

public class MailerSendAppServiceTests
{
    private const string ClientName = "MailerSend";
    private const string ApiUrl = "https://api.mailersend.com/v1/";

    private readonly FakeHttpMessageHandler _handler;
    private readonly Mock<IHttpClientFactory> _httpClientFactoryMock;
    private readonly MailerSendSetting _setting;

    public MailerSendAppServiceTests()
    {
        _handler = new FakeHttpMessageHandler();
        _httpClientFactoryMock = new Mock<IHttpClientFactory>();
        _httpClientFactoryMock
            .Setup(f => f.CreateClient(ClientName))
            .Returns(() => new HttpClient(_handler, disposeHandler: false) { BaseAddress = new Uri(ApiUrl) });

        _setting = new MailerSendSetting
        {
            ApiToken = "test-token",
            FromEmail = "sender@viralt.test",
            FromName = "Viralt Test",
            ApiUrl = ApiUrl
        };
    }

    private MailerSendAppService CreateSut() =>
        new MailerSendAppService(_httpClientFactoryMock.Object, Options.Create(_setting));

    private static MailerInfo CreateMail(MailerRecipientInfo from = null) => new MailerInfo
    {
        From = from,
        To = new List<MailerRecipientInfo>
        {
            new MailerRecipientInfo { Email = "winner@example.com", Name = "Winner" }
        },
        Subject = "Congratulations!",
        Html = "<p>Hi</p>"
    };

    [Fact]
    public async Task SendMail_ShouldReturnResult_WhenProviderReturns202()
    {
        // Arrange
        _handler.Respond(HttpStatusCode.Accepted);
        var sut = CreateSut();

        // Act
        var result = await sut.SendMail(CreateMail(new MailerRecipientInfo { Email = "a@b.com", Name = "A" }));

        // Assert (feature 010: MailerSendResult instead of bool, skill dotnet-mailersend)
        Assert.NotNull(result);
        Assert.Equal(1, _handler.CallCount);
        Assert.Equal(HttpMethod.Post, _handler.LastRequest.Method);
        Assert.Equal(new Uri(ApiUrl + "email"), _handler.LastRequest.RequestUri);
        Assert.Equal("Bearer", _handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("test-token", _handler.LastRequest.Headers.Authorization?.Parameter);
        _httpClientFactoryMock.Verify(f => f.CreateClient(ClientName), Times.AtLeastOnce);
    }

    [Fact]
    public async Task SendMail_ShouldFillFromWithConfiguredSender_WhenFromIsNull()
    {
        // Arrange
        _handler.Respond(HttpStatusCode.Accepted);
        var sut = CreateSut();

        // Act
        await sut.SendMail(CreateMail(from: null));

        // Assert
        Assert.NotNull(_handler.LastRequestBody);
        var body = JObject.Parse(_handler.LastRequestBody);
        Assert.Equal("sender@viralt.test", (string)body["from"]?["email"]);
        Assert.Equal("Viralt Test", (string)body["from"]?["name"]);
        Assert.Equal("winner@example.com", (string)body["to"]?[0]?["email"]);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task SendMail_ShouldThrowWithoutCallingHandler_WhenApiTokenIsEmpty(string token)
    {
        // Arrange
        _setting.ApiToken = token;
        _handler.Respond(HttpStatusCode.Accepted);
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        // Assert
        Assert.Contains("MailerSend__ApiToken", ex.Message);
        Assert.Equal(0, _handler.CallCount);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task SendMail_ShouldThrowMentioningApiToken_WhenProviderRejectsToken(HttpStatusCode status)
    {
        // Arrange
        _handler.Respond(status, "{\"message\":\"Unauthenticated.\"}");
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        // Assert
        Assert.Contains("MailerSend__ApiToken", ex.Message);
    }

    [Fact]
    public async Task SendMail_ShouldThrowWithProviderMessage_WhenProviderReturns422()
    {
        // Arrange
        const string body =
            "{\"message\":\"The from.email domain must be verified in your account.\"," +
            "\"errors\":{\"from.email\":[\"The from.email domain must be verified in your account.\"]}}";
        _handler.Respond((HttpStatusCode)422, body);
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        // Assert
        Assert.Contains("MailerSend:", ex.Message);
        Assert.Contains("The from.email domain must be verified in your account.", ex.Message);
    }

    [Fact]
    public async Task SendMail_ShouldThrowUnavailable_WhenRequestTimesOut()
    {
        // Arrange
        _handler.Throw(new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout."));
        var sut = CreateSut();

        // Act
        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        // Assert
        Assert.Contains("MailerSend indisponível", ex.Message);
    }

    // ---------- feature 010 (T040): 401/403/422/429/timeout always become MailerSendException ----------

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData((HttpStatusCode)422)]
    [InlineData((HttpStatusCode)429)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task SendMail_ShouldThrowMailerSendExceptionWithStatus_WhenProviderRefuses(HttpStatusCode status)
    {
        _handler.Respond(status, "{\"message\":\"refused\"}");
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        Assert.Equal(status, ex.StatusCode);
        Assert.DoesNotContain("test-token", ex.Message);
        Assert.DoesNotContain("<p>Hi</p>", ex.Message);
    }

    [Fact]
    public async Task SendMail_ShouldThrowRateLimitWithRetryAfter_WhenProviderReturns429()
    {
        _handler.Respond((HttpStatusCode)429, "{\"message\":\"Too Many Attempts. #MS42903\"}",
            r => r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30)));
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        Assert.Equal((HttpStatusCode)429, ex.StatusCode);
        Assert.Equal(30, ex.RetryAfterSeconds);
        Assert.True(ex.IsTransient);
        Assert.Contains("limite de requisições por minuto", ex.Message);
    }

    [Fact]
    public async Task SendMail_ShouldReportDailyQuota_WhenProviderReturns429WithMS42901()
    {
        _handler.Respond((HttpStatusCode)429, "{\"message\":\"Daily request quota exceeded. #MS42901\"}");
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        Assert.Contains("cota diária", ex.Message);
    }

    [Fact]
    public async Task SendMail_ShouldThrowUnavailable_WhenNetworkFails()
    {
        _handler.Throw(new HttpRequestException("connection refused"));
        var sut = CreateSut();

        var ex = await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));

        Assert.Null(ex.StatusCode);
        Assert.True(ex.IsTransient);
        Assert.IsType<HttpRequestException>(ex.InnerException);
    }

    [Fact]
    public async Task SendMail_ShouldThrow_WhenEveryRecipientIsSuppressed()
    {
        _handler.Respond(HttpStatusCode.Accepted,
            "{\"warnings\":[{\"type\":\"ALL_SUPPRESSED\",\"recipients\":[{\"email\":\"winner@example.com\"}]}]}");
        var sut = CreateSut();

        await Assert.ThrowsAsync<MailerSendException>(() => sut.SendMail(CreateMail()));
    }

    [Fact]
    public async Task SendMail_ShouldSendTheTemplateIdAsTag()
    {
        _handler.Respond(HttpStatusCode.Accepted);
        var sut = CreateSut();
        var mail = CreateMail();
        mail.Tags = new List<string> { "winner-notification", " ", "winner-notification" };

        await sut.SendMail(mail);

        var json = JObject.Parse(_handler.LastRequestBody);
        Assert.Equal(new[] { "winner-notification" }, json["tags"]!.Select(t => t.ToString()));
    }

    private sealed class FakeHttpMessageHandler : HttpMessageHandler
    {
        private HttpStatusCode _status = HttpStatusCode.Accepted;
        private string _responseBody = string.Empty;
        private Exception _exception;
        private Action<HttpResponseMessage> _configure;

        public int CallCount { get; private set; }
        public HttpRequestMessage LastRequest { get; private set; }
        public string LastRequestBody { get; private set; }

        public void Respond(HttpStatusCode status, string body = "", Action<HttpResponseMessage> configure = null)
        {
            _status = status;
            _responseBody = body;
            _exception = null;
            _configure = configure;
        }

        public void Throw(Exception exception) => _exception = exception;

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            LastRequest = request;
            LastRequestBody = request.Content == null
                ? null
                : await request.Content.ReadAsStringAsync(cancellationToken);

            if (_exception != null)
                throw _exception;

            var response = new HttpResponseMessage(_status)
            {
                Content = new StringContent(_responseBody, Encoding.UTF8, "application/json"),
                RequestMessage = request
            };
            _configure?.Invoke(response);
            return response;
        }
    }
}
