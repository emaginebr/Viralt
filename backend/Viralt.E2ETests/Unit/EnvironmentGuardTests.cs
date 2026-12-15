using System.Net;
using System.Text;
using Viralt.E2ETests.Infrastructure;

namespace Viralt.E2ETests.Unit;

/// <summary>
/// T013 (US3): the initial guard refuses production and payments outside the sandbox before anything is
/// created. Pure tests (fake HttpMessageHandler, no browser, no E2E__BaseUrl). The expected messages are
/// the literal strings of contracts/e2e-runner.md, not the class constants.
/// </summary>
public class EnvironmentGuardTests
{
    private const string API_URL = "http://target.local";

    [Fact]
    public void Evaluate_Production_FailsWithContractMessage()
    {
        var result = EnvironmentGuard.Evaluate("production", "sandbox");

        Assert.False(result.Allowed);
        Assert.Equal("alvo em produção: teste E2E não permitido", result.Error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("staging")]
    public void Evaluate_MissingOrUnknownStage_IsTreatedAsProduction(string? stage)
    {
        var result = EnvironmentGuard.Evaluate(stage, "sandbox");

        Assert.False(result.Allowed);
        Assert.Equal("alvo em produção: teste E2E não permitido", result.Error);
    }

    [Fact]
    public void Evaluate_ProductionPayments_Fails()
    {
        var result = EnvironmentGuard.Evaluate("homologation", "production");

        Assert.False(result.Allowed);
        Assert.Equal("pagamentos do alvo não estão em ambiente de testes (production)", result.Error);
    }

    [Fact]
    public void Evaluate_DisabledPayments_Fails()
    {
        var result = EnvironmentGuard.Evaluate("development", "disabled");

        Assert.False(result.Allowed);
        Assert.Equal("pagamentos do alvo não estão em ambiente de testes (disabled)", result.Error);
    }

    [Fact]
    public void Evaluate_ProductionStageWins_OverPaymentsMessage()
    {
        var result = EnvironmentGuard.Evaluate("production", "production");

        Assert.Equal("alvo em produção: teste E2E não permitido", result.Error);
    }

    [Theory]
    [InlineData("homologation", "sandbox")]
    [InlineData("development", "sandbox")]
    [InlineData("Homologation", "Sandbox")]
    public void Evaluate_NonProductionWithSandbox_IsAllowed(string stage, string payments)
    {
        var result = EnvironmentGuard.Evaluate(stage, payments);

        Assert.True(result.Allowed);
        Assert.Null(result.Error);
    }

    [Fact]
    public async Task CheckAsync_CallsApiEnvironment_AndAllowsHomologationSandbox()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{\"stage\":\"homologation\",\"payments\":\"sandbox\"}");
        using var http = new HttpClient(handler);

        var result = await EnvironmentGuard.CheckAsync(http, API_URL + "/");

        Assert.True(result.Allowed);
        Assert.Equal("homologation", result.Stage);
        Assert.Equal("sandbox", result.Payments);
        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal($"{API_URL}/api/environment", request.RequestUri!.ToString());
    }

    [Fact]
    public async Task CheckAsync_Production_FailsAndMakesNoOtherCall()
    {
        var handler = new FakeHandler(HttpStatusCode.OK, "{\"stage\":\"production\",\"payments\":\"production\"}");
        using var http = new HttpClient(handler);

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.False(result.Allowed);
        Assert.Equal("alvo em produção: teste E2E não permitido", result.Error);
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task CheckAsync_SandboxMissing_Fails()
    {
        using var http = new HttpClient(new FakeHandler(HttpStatusCode.OK, "{\"stage\":\"homologation\",\"payments\":\"production\"}"));

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.Equal("pagamentos do alvo não estão em ambiente de testes (production)", result.Error);
    }

    [Fact]
    public async Task CheckAsync_NetworkError_FailsAsUnreachable()
    {
        using var http = new HttpClient(new FakeHandler(new HttpRequestException("connection refused")));

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.False(result.Allowed);
        Assert.Equal("alvo inacessível", result.Error);
    }

    [Fact]
    public async Task CheckAsync_Timeout_FailsAsUnreachable()
    {
        using var http = new HttpClient(new FakeHandler(new TaskCanceledException("timeout")));

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.Equal("alvo inacessível", result.Error);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    public async Task CheckAsync_NonSuccessStatus_FailsAsUnreachable(HttpStatusCode status)
    {
        using var http = new HttpClient(new FakeHandler(status, "oops"));

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.Equal("alvo inacessível", result.Error);
    }

    [Fact]
    public async Task CheckAsync_InvalidJson_FailsAsUnreachable()
    {
        using var http = new HttpClient(new FakeHandler(HttpStatusCode.OK, "<html>not the api</html>"));

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.Equal("alvo inacessível", result.Error);
    }

    [Fact]
    public async Task CheckAsync_EmptyObject_IsTreatedAsProduction()
    {
        using var http = new HttpClient(new FakeHandler(HttpStatusCode.OK, "{}"));

        var result = await EnvironmentGuard.CheckAsync(http, API_URL);

        Assert.Equal("alvo em produção: teste E2E não permitido", result.Error);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _status;
        private readonly string _body = string.Empty;
        private readonly Exception? _error;

        public FakeHandler(HttpStatusCode status, string body)
        {
            _status = status;
            _body = body;
        }

        public FakeHandler(Exception error) => _error = error;

        public List<HttpRequestMessage> Requests { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            if (_error != null) throw _error;
            return Task.FromResult(new HttpResponseMessage(_status)
            {
                Content = new StringContent(_body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
