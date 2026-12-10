using System.Net;
using System.Text.Json.Nodes;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>T037 — winner tools: list (NOT_FOUND for another owner), draw (body), notify one / all.</summary>
public class WinnerToolsTests
{
    private readonly McpHarness _h = new();
    private readonly WinnerTools _sut;

    public WinnerToolsTests()
    {
        _sut = _h.Tool<WinnerTools>();
    }

    [Fact]
    public async Task WinnersList_ShouldQueryWinnersByCampaign_AndPage()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaignById":[{"campaignId":5}],"winnersByCampaign":[{"winnerId":1},{"winnerId":2}]}""")!.AsObject());

        var page = McpHarness.Structured(await _sut.WinnersList(5));

        page["items"]!.AsArray().Should().HaveCount(2);
        _h.Api.Requests.Single().GraphQLQuery.Should().Contain("winnersByCampaign");
    }

    [Fact]
    public async Task WinnersList_ShouldReturnNotFound_ForACampaignOfAnotherOwner()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaignById":[],"winnersByCampaign":[]}""")!.AsObject());

        McpHarness.ErrorCode(await _sut.WinnersList(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task WinnersDraw_ShouldPostDraw_WithCountAndMethod()
    {
        _h.Api.OnJson("POST", "api/Campaign/draw/5", """{"sucesso":true,"winners":[{"winnerId":1},{"winnerId":2}]}""");

        var result = await _sut.WinnersDraw(5, 2, 2);

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single().BodyObject;
        body["winnerCount"]!.GetValue<int>().Should().Be(2);
        body["selectionMethod"]!.GetValue<int>().Should().Be(2);
        McpHarness.Text(result).Should().Contain("2 winner(s)");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    public async Task WinnersDraw_ShouldRefuseInvalidArguments(int count, int method)
    {
        McpHarness.ErrorCode(await _sut.WinnersDraw(5, count, method)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task WinnersDraw_ShouldReturnNotFound_ForACampaignOfAnotherOwner()
    {
        _h.Api.On("POST", "api/Campaign/draw/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.WinnersDraw(99, 1)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task WinnerNotify_ShouldPostNotify()
    {
        _h.Api.OnJson("POST", "api/Winner/notify/9", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _sut.WinnerNotify(9));
    }

    [Fact]
    public async Task WinnersNotifyAll_ShouldPostNotifyAll_AndSummarize()
    {
        _h.Api.OnJson("POST", "api/Winner/notifyall/5", """{"total":3,"notificados":2,"falhas":[{"winnerId":3}]}""");

        var result = await _sut.WinnersNotifyAll(5);

        McpHarness.Text(result).Should().Contain("2 of 3 notified, 1 failures");
    }
}
