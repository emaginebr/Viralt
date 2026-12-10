using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Viralt.Mcp.Api;
using Viralt.Mcp.Auth;
using Viralt.Mcp.Limits;
using Viralt.Mcp.Tests.Helpers;

namespace Viralt.Mcp.Tests.Auth;

/// <summary>
/// T017 — <see cref="BearerPassthrough"/> (contracts/mcp-tools.md, "Transporte e autenticação"): 401 +
/// <c>WWW-Authenticate: Bearer</c> without calling the API when the header is missing or malformed, 401
/// <c>TOKEN_INVALID</c> for a token the API already refused, and the token kept for the request otherwise.
/// </summary>
public class BearerPassthroughTests
{
    private readonly AuthFailureTracker _tracker = new(new MemoryCache(new MemoryCacheOptions()));
    private bool _nextCalled;

    private async Task<DefaultHttpContext> Invoke(string? authorization)
    {
        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();
        if (authorization != null)
            context.Request.Headers.Authorization = authorization;

        var middleware = new BearerPassthrough(_ =>
        {
            _nextCalled = true;
            return Task.CompletedTask;
        });
        await middleware.InvokeAsync(context, _tracker);
        return context;
    }

    private static JsonObject Body(HttpContext context)
    {
        context.Response.Body.Position = 0;
        return JsonNode.Parse(context.Response.Body)!.AsObject();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Bearer")]
    [InlineData("Bearer ")]
    [InlineData("Bearer eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxIn0.sig")]
    [InlineData("Basic dnJ0X3BhdF94eXo=")]
    [InlineData("vrt_pat_abcdefghijklmnop")]
    [InlineData("Bearer vrt_pat_")]
    [InlineData("Bearer VRT_PAT_abcdefghijklmnop")]
    [InlineData("Bearer vrt_pat_abc def")]
    public async Task Invoke_ShouldAnswer401WithoutCallingNext_WhenTheHeaderIsMissingOrMalformed(string? header)
    {
        var context = await Invoke(header);

        context.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        context.Response.Headers.WWWAuthenticate.ToString().Should().Be("Bearer");
        Body(context)["code"]!.GetValue<string>().Should().Be(BearerPassthrough.MISSING_TOKEN_CODE);
        _nextCalled.Should().BeFalse();
        context.Items.ContainsKey(CurrentToken.ITEM_KEY).Should().BeFalse();
    }

    [Fact]
    public async Task Invoke_ShouldRefuseTooLongTokens()
    {
        var context = await Invoke("Bearer vrt_pat_" + new string('a', 300));

        context.Response.StatusCode.Should().Be(401);
        _nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task Invoke_ShouldAnswerTokenInvalid_WhenTheApiAlreadyRefusedTheToken()
    {
        _tracker.RecordUnauthorized(null, TokenFormat.Sha256Hex(McpHarness.TOKEN));

        var context = await Invoke("Bearer " + McpHarness.TOKEN);

        context.Response.StatusCode.Should().Be(401);
        context.Response.Headers.WWWAuthenticate.ToString().Should().Contain("invalid_token");
        var body = Body(context);
        body["code"]!.GetValue<string>().Should().Be(ApiErrorCodes.TOKEN_INVALID);
        body["mensagem"]!.GetValue<string>().Should().Contain("Tokens de acesso");
        body.ToJsonString().Should().NotContain(McpHarness.TOKEN);
        _nextCalled.Should().BeFalse();
    }

    [Fact]
    public async Task Invoke_ShouldKeepTheTokenForTheRequest_AndCallNext_WhenTheHeaderIsValid()
    {
        var context = await Invoke("Bearer " + McpHarness.TOKEN);

        _nextCalled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(200);
        var current = new CurrentToken(new HttpContextAccessor { HttpContext = context });
        current.Value.Should().Be(McpHarness.TOKEN);
        current.Hash.Should().Be(TokenFormat.Sha256Hex(McpHarness.TOKEN)).And.HaveLength(64);
        current.Prefix.Should().Be(McpHarness.TOKEN[..12]).And.StartWith("vrt_pat_");
    }

    [Fact]
    public async Task Invoke_ShouldAcceptTheSchemeInAnyCase()
    {
        await Invoke("bearer " + McpHarness.TOKEN);

        _nextCalled.Should().BeTrue();
    }

    [Fact]
    public void CurrentToken_ShouldBeEmpty_OutsideAnAuthenticatedRequest()
    {
        var current = new CurrentToken(new HttpContextAccessor { HttpContext = new DefaultHttpContext() });

        current.Value.Should().BeNull();
        current.Hash.Should().BeNull();
        current.Prefix.Should().Be("-");
    }
}
