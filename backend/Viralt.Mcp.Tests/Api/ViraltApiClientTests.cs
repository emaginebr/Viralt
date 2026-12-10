using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Viralt.Mcp.Api;
using Viralt.Mcp.Auth;
using Viralt.Mcp.Tests.Helpers;

namespace Viralt.Mcp.Tests.Api;

/// <summary>
/// T017 — <see cref="ViraltApiClient"/> (contracts/mcp-tools.md, research R1/R6/R10): token forwarded in
/// <c>Authorization</c>, error mapping per status, GraphQL errors, <c>{ sucesso: false }</c>, offset paging
/// in blocks of 50 and nothing of the token in the logs.
/// </summary>
public class ViraltApiClientTests
{
    private readonly McpHarness _h = new();

    private async Task<ViraltApiException> FailingGet(HttpStatusCode status, string? body, Action<HttpResponseMessage>? tweak = null)
    {
        _h.Api.On("GET", "api/x", _ =>
        {
            var response = FakeViraltApi.Json(status, body);
            tweak?.Invoke(response);
            return response;
        });
        var act = () => _h.Client.GetJsonAsync("api/x", CancellationToken.None);
        return (await act.Should().ThrowAsync<ViraltApiException>()).Which;
    }

    // ---------------------------------------------------------------- token

    [Fact]
    public async Task Rest_ShouldForwardPersonalToken_InAuthorizationHeader()
    {
        _h.Api.OnJson("GET", "api/auth/me", """{"userId":1}""");

        await _h.Client.GetJsonAsync(ApiRoutes.AUTH_ME, CancellationToken.None);

        var request = _h.Api.Requests.Should().ContainSingle().Subject;
        request.Authorization.Should().Be("Bearer " + McpHarness.TOKEN);
        request.Path.Should().Be("api/auth/me");
    }

    [Fact]
    public async Task GraphQL_And_Multipart_ShouldForwardPersonalToken()
    {
        _h.Api.OnGraphQL(_ => new JsonObject { ["ok"] = true });
        _h.Api.OnJson("POST", "api/Image/campaign", """{"key":"k","url":"u"}""");

        await _h.Client.GraphQLAsync("query { ok }", null, CancellationToken.None);
        await _h.Client.PostMultipartAsync(ApiRoutes.IMAGE_CAMPAIGN, "file", "a.png", new byte[] { 1 }, "image/png", CancellationToken.None);

        _h.Api.Requests.Should().HaveCount(2).And.OnlyContain(r => r.Authorization == "Bearer " + McpHarness.TOKEN);
    }

    [Fact]
    public async Task Call_ShouldFailWithTokenRequired_WithoutCallingTheApi_WhenThereIsNoToken()
    {
        var h = new McpHarness(token: null);

        var act = () => h.Client.GetJsonAsync(ApiRoutes.AUTH_ME, CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<ViraltApiException>()).Which;
        ex.Code.Should().Be(BearerPassthrough.MISSING_TOKEN_CODE);
        ex.StatusCode.Should().Be(401);
        h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task Calls_ShouldNeverLogTheToken_EvenOnFailures()
    {
        _h.Api.On("GET", "api/a", HttpStatusCode.InternalServerError, $$"""{"detail":"{{McpHarness.TOKEN}}"}""");
        _h.Api.OnGraphQLRaw("""{"errors":[{"message":"boom","extensions":{"code":"HC0001"}}]}""");

        await FluentActions.Awaiting(() => _h.Client.GetJsonAsync("api/a", CancellationToken.None)).Should().ThrowAsync<ViraltApiException>();
        await FluentActions.Awaiting(() => _h.Client.GraphQLAsync("q", null, CancellationToken.None)).Should().ThrowAsync<ViraltApiException>();
        _h.Api.Failure = new HttpRequestException("connection refused " + McpHarness.TOKEN);
        await FluentActions.Awaiting(() => _h.Client.GetJsonAsync("api/a", CancellationToken.None)).Should().ThrowAsync<ViraltApiException>();

        _h.ClientLogger.Messages.Should().NotBeEmpty();
        string.Join("\n", _h.ClientLogger.Messages).Should().NotContain(McpHarness.TOKEN).And.NotContain("vrt_pat_");
    }

    // ---------------------------------------------------------------- 400

    [Fact]
    public async Task Status400_ShouldKeepCodeMensagemAndErros_OfTheApi()
    {
        var ex = await FailingGet(HttpStatusCode.BadRequest,
            """{"sucesso":false,"code":"WRONG_CODE","mensagem":"Código incorreto.","erros":["a","b"]}""");

        ex.Code.Should().Be("WRONG_CODE");
        ex.Mensagem.Should().Be("Código incorreto.");
        ex.Erros.Should().Equal("a", "b");
        ex.StatusCode.Should().Be(400);
    }

    [Fact]
    public async Task Status400_ShouldUseValidationError_WhenTheApiSendsNoCode()
    {
        var ex = await FailingGet(HttpStatusCode.BadRequest, """{"sucesso":false,"mensagem":"Título obrigatório"}""");

        ex.Code.Should().Be(ApiErrorCodes.VALIDATION_ERROR);
        ex.Mensagem.Should().Be("Título obrigatório");
    }

    [Fact]
    public async Task Status400_ShouldReadValidationProblemDetails()
    {
        var ex = await FailingGet(HttpStatusCode.BadRequest,
            """{"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Title":["The Title field is required."],"Entries":["Must be >= 1"]}}""");

        ex.Code.Should().Be(ApiErrorCodes.VALIDATION_ERROR);
        ex.Mensagem.Should().Be("One or more validation errors occurred.");
        ex.Erros.Should().Contain("Title: The Title field is required.").And.Contain("Entries: Must be >= 1");
    }

    [Fact]
    public async Task Status400_ShouldForwardRetryAfterSeconds_OfTheBody()
    {
        var ex = await FailingGet(HttpStatusCode.BadRequest,
            """{"sucesso":false,"code":"TOO_MANY_ATTEMPTS","mensagem":"Espere.","retryAfterSeconds":600}""");

        ex.Code.Should().Be("TOO_MANY_ATTEMPTS");
        ex.RetryAfterSeconds.Should().Be(600);
    }

    // ---------------------------------------------------------------- 401 / 403 / 404 / 409 / 429

    [Fact]
    public async Task Status401_ShouldBecomeTokenInvalid_AndRememberTheRefusedToken()
    {
        var ex = await FailingGet(HttpStatusCode.Unauthorized, null);

        ex.Code.Should().Be(ApiErrorCodes.TOKEN_INVALID);
        ex.Mensagem.Should().Be(ApiErrorCodes.TOKEN_INVALID_MESSAGE);
        ex.StatusCode.Should().Be(401);
        _h.Tracker.IsKnownInvalid(TokenFormat.Sha256Hex(McpHarness.TOKEN)).Should().BeTrue();
    }

    [Fact]
    public async Task Status401_ShouldKeepTheApiMessage_WhenItGuidesToTheTokensScreen()
    {
        const string apiMessage = "Token expirado. Crie um novo em Conta > Tokens de acesso.";

        var ex = await FailingGet(HttpStatusCode.Unauthorized, $$"""{"sucesso":false,"code":"TOKEN_INVALID","mensagem":"{{apiMessage}}"}""");

        ex.Code.Should().Be(ApiErrorCodes.TOKEN_INVALID);
        ex.Mensagem.Should().Be(apiMessage);
    }

    [Theory]
    [InlineData("AUTH_NOT_AUTHENTICATED")]
    [InlineData("AUTH_NOT_AUTHORIZED")]
    public async Task GraphQLAuthError_ShouldBecomeTokenInvalid(string code)
    {
        _h.Api.OnGraphQLRaw("{\"errors\":[{\"message\":\"The current user is not authorized\",\"extensions\":{\"code\":\"" + code + "\"}}]}");

        var act = () => _h.Client.GraphQLAsync("query { campaigns { totalCount } }", null, CancellationToken.None);

        (await act.Should().ThrowAsync<ViraltApiException>()).Which.Code.Should().Be(ApiErrorCodes.TOKEN_INVALID);
        _h.Tracker.IsKnownInvalid(TokenFormat.Sha256Hex(McpHarness.TOKEN)).Should().BeTrue();
    }

    [Fact]
    public async Task Status403_ShouldKeepTheApiCode_OrUseForbidden()
    {
        (await FailingGet(HttpStatusCode.Forbidden, """{"sucesso":false,"code":"INTERACTIVE_SESSION_REQUIRED","mensagem":"Só no painel."}"""))
            .Code.Should().Be("INTERACTIVE_SESSION_REQUIRED");

        var h = new McpHarness();
        h.Api.On("GET", "api/x", HttpStatusCode.Forbidden, null);
        var ex = (await FluentActions.Awaiting(() => h.Client.GetJsonAsync("api/x", CancellationToken.None))
            .Should().ThrowAsync<ViraltApiException>()).Which;
        ex.Code.Should().Be(ApiErrorCodes.FORBIDDEN);
        ex.StatusCode.Should().Be(403);
    }

    [Fact]
    public async Task Status404_ShouldAlwaysBecomeNotFound()
    {
        var ex = await FailingGet(HttpStatusCode.NotFound, """{"sucesso":false,"code":"CAMPAIGN_MISSING","mensagem":"Campanha não encontrada"}""");

        ex.Code.Should().Be(ApiErrorCodes.NOT_FOUND);
        ex.Mensagem.Should().Be("Campanha não encontrada");
        ex.StatusCode.Should().Be(404);
    }

    [Fact]
    public async Task Status404_WithoutBody_ShouldUseTheDefaultMessage()
    {
        var ex = await FailingGet(HttpStatusCode.NotFound, null);

        ex.Code.Should().Be(ApiErrorCodes.NOT_FOUND);
        ex.Mensagem.Should().Be(ApiErrorCodes.NOT_FOUND_MESSAGE);
    }

    [Fact]
    public async Task Status409_ShouldKeepTheApiCode_OrUseConflict()
    {
        (await FailingGet(HttpStatusCode.Conflict, """{"sucesso":false,"code":"SUBMISSION_ALREADY_REVIEWED","mensagem":"Já revisado."}"""))
            .Code.Should().Be("SUBMISSION_ALREADY_REVIEWED");

        var h = new McpHarness();
        h.Api.On("GET", "api/x", HttpStatusCode.Conflict, null);
        (await FluentActions.Awaiting(() => h.Client.GetJsonAsync("api/x", CancellationToken.None))
            .Should().ThrowAsync<ViraltApiException>()).Which.Code.Should().Be(ApiErrorCodes.CONFLICT);
    }

    [Fact]
    public async Task Status429_ShouldReadRetryAfterHeader()
    {
        var ex = await FailingGet((HttpStatusCode)429, null,
            r => r.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(TimeSpan.FromSeconds(30)));

        ex.Code.Should().Be(ApiErrorCodes.RATE_LIMITED);
        ex.RetryAfterSeconds.Should().Be(30);
        ex.StatusCode.Should().Be(429);
    }

    [Fact]
    public async Task Status429_ShouldReadRetryAfterSecondsOfTheBody_AndKeepTheCode()
    {
        var ex = await FailingGet((HttpStatusCode)429, """{"sucesso":false,"code":"TOO_MANY_ATTEMPTS","mensagem":"Muitas tentativas","retryAfterSeconds":120}""");

        ex.Code.Should().Be("TOO_MANY_ATTEMPTS");
        ex.RetryAfterSeconds.Should().Be(120);
    }

    [Fact]
    public async Task Status429_WithoutHint_ShouldDefaultToSixtySeconds()
    {
        (await FailingGet((HttpStatusCode)429, null)).RetryAfterSeconds.Should().Be(60);
    }

    // ---------------------------------------------------------------- 5xx / GraphQL / network

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task Status5xx_ShouldBecomeUpstreamError_WithoutDetails(HttpStatusCode status)
    {
        var ex = await FailingGet(status,
            """{"sucesso":false,"code":"DB_DOWN","mensagem":"Npgsql.PostgresException: password authentication failed for user viralt","erros":["at Viralt.Infra..."]}""");

        ex.Code.Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
        ex.Mensagem.Should().Be(ApiErrorCodes.UPSTREAM_ERROR_MESSAGE);
        ex.Erros.Should().BeEmpty();
        ex.Mensagem.Should().NotContain("Npgsql");
    }

    [Fact]
    public async Task AnyOtherGraphQLError_ShouldBecomeUpstreamError_WithoutDetails()
    {
        _h.Api.OnGraphQLRaw("""{"errors":[{"message":"Unexpected Execution Error","extensions":{"code":"HC0018","message":"Npgsql timeout","stackTrace":"at Viralt..."}}],"data":null}""");

        var act = () => _h.Client.GraphQLAsync("query { x }", null, CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<ViraltApiException>()).Which;
        ex.Code.Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
        ex.Mensagem.Should().Be(ApiErrorCodes.UPSTREAM_ERROR_MESSAGE);
        ex.Erros.Should().BeEmpty();
    }

    [Fact]
    public async Task NetworkFailure_ShouldBecomeUpstreamError()
    {
        _h.Api.Failure = new HttpRequestException("No such host");

        var act = () => _h.Client.GetJsonAsync("api/x", CancellationToken.None);

        (await act.Should().ThrowAsync<ViraltApiException>()).Which.Code.Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
    }

    [Fact]
    public async Task InvalidJson_ShouldBecomeUpstreamError()
    {
        _h.Api.On("GET", "api/x", _ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>oops</html>") });

        var act = () => _h.Client.GetJsonAsync("api/x", CancellationToken.None);

        (await act.Should().ThrowAsync<ViraltApiException>()).Which.Code.Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
    }

    // ---------------------------------------------------------------- 200 { sucesso: false }

    [Fact]
    public async Task Status200WithSucessoFalse_ShouldBeAFailure()
    {
        _h.Api.OnJson("POST", "api/Campaign/update", """{"sucesso":false,"mensagem":"Publicar exige ao menos um método de pontuar.","erros":[]}""");

        var act = () => _h.Client.PostJsonAsync(ApiRoutes.CAMPAIGN_UPDATE, new { }, CancellationToken.None);

        var ex = (await act.Should().ThrowAsync<ViraltApiException>()).Which;
        ex.Code.Should().Be(ApiErrorCodes.REQUEST_FAILED);
        ex.Mensagem.Should().Be("Publicar exige ao menos um método de pontuar.");
        ex.StatusCode.Should().Be(200);
    }

    [Fact]
    public async Task Status200WithSucessoFalse_ShouldKeepTheApiCode()
    {
        _h.Api.OnJson("POST", "api/x", """{"sucesso":false,"code":"ENTRY_REQUIRED","mensagem":"m"}""");

        var act = () => _h.Client.PostJsonAsync("api/x", null, CancellationToken.None);

        (await act.Should().ThrowAsync<ViraltApiException>()).Which.Code.Should().Be("ENTRY_REQUIRED");
    }

    [Fact]
    public async Task Status200WithSucessoTrue_ShouldReturnTheBody()
    {
        _h.Api.OnJson("POST", "api/x", """{"sucesso":true,"campaignId":5}""");

        var node = await _h.Client.PostJsonAsync("api/x", null, CancellationToken.None);

        node!["campaignId"]!.GetValue<int>().Should().Be(5);
        _h.Api.Requests.Single().BodyText.Should().Be("{}");
    }

    // ---------------------------------------------------------------- text / file

    [Fact]
    public async Task GetText_ShouldRemoveTheUtf8Bom()
    {
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("Nome;E-mail\nAna;ana@x.com\n")).ToArray();
        _h.Api.On("GET", "api/csv", _ => FakeViraltApi.Bytes(bytes, "text/csv"));

        var text = await _h.Client.GetTextAsync("api/csv", CancellationToken.None);

        text.Should().Be("Nome;E-mail\nAna;ana@x.com\n");
    }

    [Fact]
    public async Task GetFile_ShouldRefuseFilesAboveTheLimit()
    {
        _h.Api.On("GET", "api/f", _ => FakeViraltApi.Bytes(new byte[2048], "application/pdf"));

        var act = () => _h.Client.GetFileAsync("api/f", 1024, CancellationToken.None);

        (await act.Should().ThrowAsync<ViraltApiException>()).Which.Code.Should().Be(ApiErrorCodes.FILE_TOO_LARGE);
    }

    // ---------------------------------------------------------------- paging

    private static JsonObject PageOf(RecordedRequest r, int total)
    {
        var skip = r.GraphQLVariables["skip"]!.GetValue<int>();
        var take = r.GraphQLVariables["take"]!.GetValue<int>();
        var items = new JsonArray();
        for (var i = skip; i < Math.Min(total, skip + take); i++)
            items.Add(new JsonObject { ["id"] = i });
        return new JsonObject { ["campaigns"] = new JsonObject { ["items"] = items, ["totalCount"] = total } };
    }

    [Fact]
    public async Task GraphQLOffsetPage_ShouldReadInBlocksOf50_AndReportHasMoreAndNextSkip()
    {
        _h.Api.OnGraphQL(r => PageOf(r, 300));
        var firstDataCalls = 0;

        var page = await _h.Client.GraphQLOffsetPageAsync("query($skip: Int, $take: Int) { x }", "campaigns",
            new Dictionary<string, object?> { ["search"] = "Natal" }, 10, 120, CancellationToken.None, _ => firstDataCalls++);

        _h.Api.Requests.Select(r => (r.GraphQLVariables["skip"]!.GetValue<int>(), r.GraphQLVariables["take"]!.GetValue<int>()))
            .Should().Equal((10, 50), (60, 50), (110, 20));
        _h.Api.Requests.Should().OnlyContain(r => r.GraphQLVariables["search"]!.GetValue<string>() == "Natal");
        firstDataCalls.Should().Be(1);
        (page["items"] as JsonArray)!.Should().HaveCount(120);
        page["items"]![0]!["id"]!.GetValue<int>().Should().Be(10);
        page["totalCount"]!.GetValue<int>().Should().Be(300);
        page["hasMore"]!.GetValue<bool>().Should().BeTrue();
        page["nextSkip"]!.GetValue<int>().Should().Be(130);
    }

    [Fact]
    public async Task GraphQLOffsetPage_ShouldStopAtTheLastPage()
    {
        _h.Api.OnGraphQL(r => PageOf(r, 70));

        var page = await _h.Client.GraphQLOffsetPageAsync("q", "campaigns", new Dictionary<string, object?>(), 0, 200, CancellationToken.None);

        _h.Api.Requests.Should().HaveCount(2);
        (page["items"] as JsonArray)!.Should().HaveCount(70);
        page["hasMore"]!.GetValue<bool>().Should().BeFalse();
        page["nextSkip"].Should().BeNull();
    }

    [Theory]
    [InlineData(null, null, 0, 50)]
    [InlineData(-5, 0, 0, 1)]
    [InlineData(20, 500, 20, 200)]
    public void PagingNormalize_ShouldApplyDefaultsAndLimits(int? skip, int? take, int expectedSkip, int expectedTake)
    {
        Paging.Normalize(skip, take).Should().Be((expectedSkip, expectedTake));
    }

    [Fact]
    public void PagingFromArray_ShouldSliceAndComputeNextSkip()
    {
        var all = new JsonArray(Enumerable.Range(0, 5).Select(i => (JsonNode?)i).ToArray());

        var middle = Paging.FromArray(all, 1, 2);
        var last = Paging.FromArray(all, 4, 2);
        var beyond = Paging.FromArray(all, 10, 2);

        middle["items"]!.AsArray().Select(n => n!.GetValue<int>()).Should().Equal(1, 2);
        middle["hasMore"]!.GetValue<bool>().Should().BeTrue();
        middle["nextSkip"]!.GetValue<int>().Should().Be(3);
        last["hasMore"]!.GetValue<bool>().Should().BeFalse();
        last["nextSkip"].Should().BeNull();
        beyond["items"]!.AsArray().Should().BeEmpty();
        beyond["totalCount"]!.GetValue<int>().Should().Be(5);
    }
}
