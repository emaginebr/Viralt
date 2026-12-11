using System.Net;
using System.Text.Json.Nodes;
using Viralt.Mcp.Tests.Helpers;

namespace Viralt.Mcp.Tests.Integration;

/// <summary>
/// End to end in process: the real <c>Viralt.Mcp</c> pipeline (IP block → bearer → rate limit → MCP
/// Streamable HTTP, stateless) against a fake Viralt API — <c>initialize</c>, <c>tools/list</c>,
/// <c>tools/call</c>, 401 without token and <c>/health</c>.
/// </summary>
public class McpServerIntegrationTests : IClassFixture<McpServerFactory>
{
    private readonly McpServerFactory _factory;

    public McpServerIntegrationTests(McpServerFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Health_ShouldAnswer200_WithoutCallingTheApi()
    {
        var before = _factory.Api.Requests.Count;

        var response = await _factory.CreateClient().GetAsync("/health");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.Api.Requests.Count.Should().Be(before);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.e30.x")]
    public async Task Mcp_ShouldAnswer401_WithoutCallingTheApi_WhenTheTokenIsMissingOrNotPersonal(string? token)
    {
        var before = _factory.Api.Requests.Count;

        var (response, _) = await _factory.RpcAsync(token, "tools/list");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.WwwAuthenticate.ToString().Should().StartWith("Bearer");
        _factory.Api.Requests.Count.Should().Be(before);
    }

    [Fact]
    public async Task Initialize_ShouldAdvertiseTheViraltServer()
    {
        var (response, message) = await _factory.RpcAsync(McpServerFactory.NewToken(), "initialize", new JsonObject
        {
            ["protocolVersion"] = "2025-06-18",
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "tests", ["version"] = "1.0" }
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = message!["result"]!;
        result["serverInfo"]!["name"]!.GetValue<string>().Should().Be("viralt");
        result["serverInfo"]!["version"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        result["instructions"]!.GetValue<string>().Should().Contain("entry_types_catalog").And.Contain("ISO 8601");
        result["capabilities"]!["tools"].Should().NotBeNull();
    }

    [Fact]
    public async Task ToolsList_ShouldListThe48ContractTools_WithAnnotations()
    {
        var (_, message) = await _factory.RpcAsync(McpServerFactory.NewToken(), "tools/list");

        var tools = message!["result"]!["tools"]!.AsArray().Select(t => t!.AsObject()).ToList();
        tools.Select(t => t["name"]!.GetValue<string>()).Should().BeEquivalentTo(ContractTools.All);

        foreach (var tool in tools)
        {
            var name = tool["name"]!.GetValue<string>();
            var annotations = tool["annotations"]!;
            if (ContractTools.ReadOnly.Contains(name))
                annotations["readOnlyHint"]!.GetValue<bool>().Should().BeTrue(name);
            else
                annotations["destructiveHint"]!.GetValue<bool>().Should().Be(ContractTools.Destructive.Contains(name), name);
            tool["description"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        }
    }

    [Fact]
    public async Task ToolsCall_ShouldCallTheApiWithTheToken_AndReturnStructuredContent()
    {
        var token = McpServerFactory.NewToken();
        _factory.Api.On("GET", "api/auth/me", r => r.Authorization == "Bearer " + token
            ? FakeViraltApi.Json(HttpStatusCode.OK, """{"userId":42,"name":"Ana","email":"ana@x.com"}""")
            : FakeViraltApi.Json(HttpStatusCode.Unauthorized, null));

        var (response, message) = await _factory.CallToolAsync(token, "account_get_profile");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = message!["result"]!;
        (result["isError"]?.GetValue<bool>() ?? false).Should().BeFalse(result.ToJsonString());
        result["structuredContent"]!["email"]!.GetValue<string>().Should().Be("ana@x.com");
        result["content"]![0]!["text"]!.GetValue<string>().Should().Contain("Ana");
        _factory.Api.Requests.Should().Contain(r => r.Path == "api/auth/me" && r.Authorization == "Bearer " + token);
    }

    [Fact]
    public async Task ToolsCall_ShouldReturnAnErrorResult_WithTheCode()
    {
        _factory.Api.On("DELETE", "api/Campaign/delete/4242", HttpStatusCode.NotFound, null);

        var (_, message) = await _factory.CallToolAsync(McpServerFactory.NewToken(), "campaign_delete", new JsonObject { ["campaignId"] = 4242 });

        var result = message!["result"]!;
        result["isError"]!.GetValue<bool>().Should().BeTrue();
        result["structuredContent"]!["code"]!.GetValue<string>().Should().Be("NOT_FOUND");
        result["content"]![0]!["text"]!.GetValue<string>().Should().StartWith("NOT_FOUND: ");
    }

    [Fact]
    public async Task ToolsCall_ShouldReturnTokenInvalid_AndRefuseTheSameTokenAfterwardsWithoutCallingTheApi()
    {
        var token = McpServerFactory.NewToken();
        _factory.Api.On("GET", "api/CampaignEntry/list/777", r => FakeViraltApi.Json(HttpStatusCode.Unauthorized,
            """{"sucesso":false,"code":"TOKEN_INVALID","mensagem":"Token revogado. Crie um novo em Conta > Tokens de acesso."}"""));

        var (_, first) = await _factory.CallToolAsync(token, "entries_list", new JsonObject { ["campaignId"] = 777 }, ip: "198.51.100.77");
        var apiCalls = _factory.Api.Requests.Count;
        var (second, _) = await _factory.CallToolAsync(token, "entries_list", new JsonObject { ["campaignId"] = 777 }, ip: "198.51.100.77");

        first!["result"]!["structuredContent"]!["code"]!.GetValue<string>().Should().Be("TOKEN_INVALID");
        second.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        second.Headers.WwwAuthenticate.ToString().Should().Contain("invalid_token");
        _factory.Api.Requests.Count.Should().Be(apiCalls);
    }

    [Fact]
    public async Task Logs_ShouldNeverContainTheToken()
    {
        var token = McpServerFactory.NewToken();
        _factory.Api.OnJson("GET", "api/auth/me", """{"userId":1,"name":"x","email":"x@x"}""");

        await _factory.CallToolAsync(token, "account_get_profile");
        await _factory.RpcAsync(token, "tools/list");

        _factory.Logs.AllText.Should().NotContain(token);
        _factory.Logs.AllText.Should().NotContain(token[12..]);
    }
}
