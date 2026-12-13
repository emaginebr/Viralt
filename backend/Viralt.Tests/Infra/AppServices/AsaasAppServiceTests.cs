using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.DTO.Asaas;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Infra.AppServices;

/// <summary>
/// T024 (feature 017, skill <c>pagamento-asaas</c> references/testes.md "Adaptador") — <see cref="AsaasAppService"/>
/// over a mocked <see cref="HttpMessageHandler"/>: header <c>access_token</c>, routes, success parsing, the
/// 400/401/403/404/429/5xx mapping to <see cref="AsaasException"/> (classification flags), not-found tolerated on
/// reads/deletes, network failure/timeout as transient, and no key, card number, CVV nor error description in
/// the exception or the logs.
/// </summary>
public class AsaasAppServiceTests
{
    private const string BASE_URL = "https://api-sandbox.asaas.com/v3/";

    private readonly StubHandler _handler = new();
    private readonly ListLogger<AsaasAppService> _logger = new();

    private AsaasAppService Sut(string apiKey = BillingWorld.API_KEY)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(_handler, disposeHandler: false) { BaseAddress = new Uri(BASE_URL) });
        return new AsaasAppService(factory.Object, Options.Create(new AsaasSettings { ApiKey = apiKey }), _logger);
    }

    private static AsaasTokenizeCardRequest TokenizeRequest() => new()
    {
        Customer = BillingWorld.CUSTOMER_ID,
        CreditCard = new AsaasCreditCardInfo
        {
            HolderName = "MARIA DA SILVA", Number = BillingWorld.CARD_NUMBER, ExpiryMonth = "12", ExpiryYear = "2030",
            Ccv = BillingWorld.CARD_CCV
        },
        CreditCardHolderInfo = new AsaasCreditCardHolderInfo
        {
            Name = "Maria da Silva", Email = "maria@example.com", CpfCnpj = BillingWorld.VALID_CPF,
            PostalCode = "01310100", AddressNumber = "100", Phone = "11987654321"
        },
        RemoteIp = "203.0.113.10"
    };

    [Fact]
    public async Task GetPayment_ShouldSendTheAccessTokenHeader_AndParseTheCharge()
    {
        _handler.Respond(HttpStatusCode.OK, """{"id":"pay_1","status":"CONFIRMED","value":49.90,"billingType":"PIX","deleted":false}""");

        var payment = await Sut().GetPaymentAsync("pay_1");

        Assert.Equal("pay_1", payment.Id);
        Assert.Equal(AsaasPaymentStatus.CONFIRMED, payment.Status);
        Assert.Equal(49.90m, payment.Value);
        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal(BASE_URL + "payments/pay_1", request.Uri);
        Assert.Equal(BillingWorld.API_KEY, request.AccessToken);
    }

    [Fact]
    public async Task GetPayment_ShouldReturnNull_WhenTheProviderAnswers404()
    {
        _handler.Respond(HttpStatusCode.NotFound, """{"errors":[{"code":"not_found","description":"Cobrança não encontrada."}]}""");

        Assert.Null(await Sut().GetPaymentAsync("pay_missing"));
    }

    [Fact]
    public async Task DeleteSubscription_ShouldIgnore404()
    {
        _handler.Respond(HttpStatusCode.NotFound, "{}");

        await Sut().DeleteSubscriptionAsync("sub_gone");

        Assert.Equal(HttpMethod.Delete, Assert.Single(_handler.Requests).Method);
    }

    [Fact]
    public async Task ListSubscriptionPayments_ShouldReturnTheDataArray()
    {
        _handler.Respond(HttpStatusCode.OK,
            """{"hasMore":false,"totalCount":1,"data":[{"id":"pay_9","status":"PENDING","value":99.90,"billingType":"BOLETO"}]}""");

        var list = await Sut().ListSubscriptionPaymentsAsync("sub_1");

        Assert.Equal("pay_9", Assert.Single(list).Id);
        Assert.StartsWith(BASE_URL + "subscriptions/sub_1/payments", _handler.Requests[0].Uri);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, false, false, false, true)]
    [InlineData(HttpStatusCode.Unauthorized, false, true, false, false)]
    [InlineData(HttpStatusCode.Forbidden, false, true, false, false)]
    [InlineData(HttpStatusCode.NotFound, false, false, true, false)]
    [InlineData((HttpStatusCode)429, true, false, false, false)]
    [InlineData(HttpStatusCode.InternalServerError, true, false, false, false)]
    [InlineData(HttpStatusCode.BadGateway, true, false, false, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true, false, false, false)]
    public async Task CreatePayment_ShouldMapTheProviderStatus(HttpStatusCode status, bool transient, bool misconfigured,
        bool notFound, bool badRequest)
    {
        _handler.Respond(status, """{"errors":[{"code":"invalid_value","description":"O valor 4111111111111111 é inválido"}]}""");

        var ex = await Assert.ThrowsAsync<AsaasException>(() => Sut().CreatePaymentAsync(new AsaasPaymentRequest
        {
            Customer = BillingWorld.CUSTOMER_ID, BillingType = AsaasBillingType.PIX, Value = 49.90m, DueDate = "2026-12-12"
        }));

        Assert.Equal(status, ex.StatusCode);
        Assert.Equal(transient, ex.IsTransient);
        Assert.Equal(misconfigured, ex.IsMisconfigured);
        Assert.Equal(notFound, ex.IsNotFound);
        Assert.Equal(badRequest, ex.IsBadRequest);
        Assert.False(ex.IsCardRefused);
        // The provider description may echo input: never in the exception nor the logs; the code is.
        Assert.DoesNotContain("4111111111111111", ex.Message);
        Assert.DoesNotContain("inválido", ex.Message);
        Assert.DoesNotContain("4111111111111111", _logger.AllText);
        Assert.Contains("invalid_value", _logger.AllText);
        Assert.DoesNotContain(BillingWorld.API_KEY, _logger.AllText);
    }

    [Fact]
    public async Task Tokenize_ShouldFlagCardRefused_OnInvalidCreditCard400_WithoutLeakingCardData()
    {
        _handler.Respond(HttpStatusCode.BadRequest,
            """{"errors":[{"code":"invalid_creditCard","description":"Transação não autorizada para o cartão 4111111111111111"}]}""");

        var ex = await Assert.ThrowsAsync<AsaasException>(() => Sut().TokenizeCreditCardAsync(TokenizeRequest()));

        Assert.True(ex.IsCardRefused);
        Assert.False(ex.IsTransient);
        var body = _handler.Requests[0].Body;
        Assert.Contains(BillingWorld.CARD_NUMBER, body); // the card goes to the provider…
        foreach (var text in new[] { ex.ToString(), _logger.AllText })
        {
            Assert.DoesNotContain(BillingWorld.CARD_NUMBER, text); // …and nowhere else
            Assert.DoesNotContain("\"" + BillingWorld.CARD_CCV + "\"", text);
            Assert.DoesNotContain(BillingWorld.VALID_CPF, text);
            Assert.DoesNotContain(BillingWorld.API_KEY, text);
        }
        Assert.Equal(BASE_URL + "creditCard/tokenizeCreditCard", _handler.Requests[0].Uri);
    }

    [Fact]
    public async Task Send_ShouldKeepOnlyTheStatus_WhenTheErrorBodyIsNotJson()
    {
        _handler.Respond(HttpStatusCode.BadGateway, "<html>bad gateway</html>");

        var ex = await Assert.ThrowsAsync<AsaasException>(() => Sut().GetCustomerAsync("cus_1"));

        Assert.Equal(HttpStatusCode.BadGateway, ex.StatusCode);
        Assert.Empty(ex.ErrorCodes);
        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task Send_ShouldBeTransient_WhenTheProviderIsUnreachable()
    {
        _handler.Throw(new HttpRequestException("connection refused"));

        var ex = await Assert.ThrowsAsync<AsaasException>(() => Sut().GetSubscriptionAsync("sub_1"));

        Assert.Null(ex.StatusCode);
        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task Send_ShouldBeTransient_OnTimeout()
    {
        _handler.Throw(new TaskCanceledException("timeout"));

        var ex = await Assert.ThrowsAsync<AsaasException>(() => Sut().ListSubscriptionPaymentsAsync("sub_1"));

        Assert.True(ex.IsTransient);
    }

    [Fact]
    public async Task Send_ShouldRefuse_WithoutApiKey_AndNeverCallTheProvider()
    {
        var sut = Sut(apiKey: "");

        Assert.False(sut.IsConfigured);
        await Assert.ThrowsAsync<AsaasException>(() => sut.CreateSubscriptionAsync(new AsaasSubscriptionRequest
        {
            Customer = "cus_1", BillingType = AsaasBillingType.PIX, Value = 49.90m, NextDueDate = "2026-12-12"
        }));
        Assert.Empty(_handler.Requests);
    }

    [Fact]
    public void ProviderDtos_ShouldNeverPrintCardData()
    {
        var request = TokenizeRequest();

        Assert.DoesNotContain(BillingWorld.CARD_NUMBER, request.ToString());
        Assert.DoesNotContain(BillingWorld.CARD_NUMBER, request.CreditCard.ToString());
        Assert.DoesNotContain(BillingWorld.VALID_CPF, request.CreditCardHolderInfo.ToString());
        Assert.DoesNotContain(BillingWorld.VALID_CPF, new AsaasCustomerRequest { CpfCnpj = BillingWorld.VALID_CPF, Name = "X" }.ToString());
        Assert.DoesNotContain(BillingWorld.CARD_TOKEN,
            new AsaasCreditCardResult { CreditCardToken = BillingWorld.CARD_TOKEN, CreditCardNumber = "1111" }.ToString());
    }

    [Theory]
    [InlineData("https://www.asaas.com/b/pdf/abc", true)]
    [InlineData("https://sandbox.asaas.com/b/pdf/abc", true)]
    [InlineData("https://evil.example.com/b/pdf/abc", false)]
    [InlineData("http://www.asaas.com/b/pdf/abc", false)]
    [InlineData("https://asaas.com.evil.io/b/pdf/abc", false)]
    public async Task DownloadBoletoPdf_ShouldOnlyFetchFromTheProviderHost(string url, bool fetched)
    {
        _handler.Respond(HttpStatusCode.OK, $$"""{"id":"pay_1","status":"PENDING","value":10,"bankSlipUrl":"{{url}}"}""");
        _handler.Respond(HttpStatusCode.OK, "%PDF-1.4 fake");

        var pdf = await Sut().DownloadBoletoPdfAsync("pay_1");

        Assert.Equal(fetched, pdf != null);
        Assert.Equal(fetched ? 2 : 1, _handler.Requests.Count);
    }

    /// <summary>Queue of canned answers; records method, absolute URI, access_token header and body.</summary>
    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _answers = new();
        public List<(HttpMethod Method, string Uri, string AccessToken, string Body)> Requests { get; } = new();

        public void Respond(HttpStatusCode status, string json) =>
            _answers.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

        public void Throw(Exception ex) => _answers.Enqueue(() => throw ex);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content == null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            request.Headers.TryGetValues(AsaasAppService.ACCESS_TOKEN_HEADER, out var values);
            Requests.Add((request.Method, request.RequestUri!.ToString(), values?.FirstOrDefault(), body));
            return _answers.Count > 0 ? _answers.Dequeue()() : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        }
    }
}
