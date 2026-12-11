using System.Net;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T011 (feature 015, contracts/mcp-tools.md) — <c>campaign_get_performance</c>: calls
/// <c>GET api/Campaign/performance/{campaignId}</c> forwarding the caller's token, returns the performance
/// without the API envelope (<c>sucesso</c>/<c>mensagem</c>/<c>erros</c>), and a 404 (missing campaign or
/// another owner) becomes a tool error.
/// </summary>
public class CampaignPerformanceToolTests
{
    private const string PERFORMANCE = """
        {
          "campaignId": 12, "timezone": "America/Sao_Paulo", "from": "2027-01-11", "to": "2027-01-14",
          "totalParticipants": 7,
          "daily": [
            { "date": "2027-01-11", "registrations": 3 }, { "date": "2027-01-12", "registrations": 0 },
            { "date": "2027-01-13", "registrations": 1 }, { "date": "2027-01-14", "registrations": 3 }
          ],
          "entries": [
            { "entryId": 40, "title": "Siga no Instagram", "entryType": 2, "completions": 6, "points": 18, "participants": 6 },
            { "entryId": 42, "title": "Código secreto", "entryType": 8, "completions": 0, "points": 0, "participants": 0 }
          ],
          "sucesso": true, "mensagem": null, "erros": null
        }
        """;

    private readonly McpHarness _h = new();
    private readonly AnalyticsTools _sut;

    public CampaignPerformanceToolTests()
    {
        _sut = _h.Tool<AnalyticsTools>();
    }

    [Fact]
    public async Task CampaignGetPerformance_ShouldGetThePerformanceRoute_WithTheCallersToken()
    {
        _h.Api.OnJson("GET", "api/Campaign/performance/12", PERFORMANCE);

        var result = await _sut.CampaignGetPerformance(12);

        McpHarness.ShouldSucceed(result);
        var request = _h.Api.Requests.Should().ContainSingle().Subject;
        request.Method.Should().Be("GET");
        request.Path.Should().Be("api/Campaign/performance/12");
        request.Authorization.Should().Be("Bearer " + McpHarness.TOKEN);
        _h.Api.GraphQLRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task CampaignGetPerformance_ShouldReturnTheDataWithoutTheApiEnvelope()
    {
        _h.Api.OnJson("GET", "api/Campaign/performance/12", PERFORMANCE);

        var result = await _sut.CampaignGetPerformance(12);

        var data = McpHarness.Structured(result);
        data.ContainsKey("sucesso").Should().BeFalse();
        data.ContainsKey("mensagem").Should().BeFalse();
        data.ContainsKey("erros").Should().BeFalse();
        data["campaignId"]!.GetValue<long>().Should().Be(12);
        data["timezone"]!.GetValue<string>().Should().Be("America/Sao_Paulo");
        data["totalParticipants"]!.GetValue<int>().Should().Be(7);
        data["daily"]!.AsArray().Should().HaveCount(4);
        data["entries"]!.AsArray()[0]!["title"]!.GetValue<string>().Should().Be("Siga no Instagram");
        McpHarness.Text(result).Should().Contain("7 participants").And.Contain("2027-01-11 to 2027-01-14")
            .And.Contain("Siga no Instagram");
    }

    [Fact]
    public async Task CampaignGetPerformance_ShouldSucceed_WhenTheCampaignHasNoRegistrations()
    {
        _h.Api.OnJson("GET", "api/Campaign/performance/12", """
            {"campaignId":12,"timezone":"America/Sao_Paulo","from":null,"to":null,"totalParticipants":0,"daily":[],"entries":[],"sucesso":true}
            """);

        var result = await _sut.CampaignGetPerformance(12);

        McpHarness.ShouldSucceed(result);
        McpHarness.Text(result).Should().Contain("no registrations yet").And.Contain("no entry methods");
        McpHarness.Structured(result)["daily"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public async Task CampaignGetPerformance_ShouldReturnNotFound_WhenTheApiAnswers404()
    {
        _h.Api.On("GET", "api/Campaign/performance/99", HttpStatusCode.NotFound,
            """{"sucesso":false,"mensagem":"Campanha não encontrada."}""");

        var result = await _sut.CampaignGetPerformance(99);

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task CampaignGetPerformance_ShouldRefuseAnInvalidId_WithoutCallingTheApi(long campaignId)
    {
        McpHarness.ErrorCode(await _sut.CampaignGetPerformance(campaignId)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public void ToolRouteMap_ShouldMapThePerformanceTool_ToItsRoute()
    {
        ToolRouteMap.Tools["campaign_get_performance"].Should().ContainSingle()
            .Which.Should().Be(ToolRoute.Get(ApiRoutes.CAMPAIGN_PERFORMANCE));
        ApiRoutes.CAMPAIGN_PERFORMANCE.Should().Be("api/Campaign/performance/{campaignId}");
    }
}
