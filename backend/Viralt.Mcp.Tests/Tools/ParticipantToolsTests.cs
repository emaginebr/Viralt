using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T037 — participant tools: list (filters, ordering, NOT_FOUND for another owner), leaderboard (cap
/// 100, position, disqualified out), CSV exports as text without BOM, answers paging, disqualify, delete.
/// </summary>
public class ParticipantToolsTests
{
    private readonly McpHarness _h = new();
    private readonly ParticipantTools _sut;

    public ParticipantToolsTests()
    {
        _sut = _h.Tool<ParticipantTools>();
    }

    /// <summary>Owned campaign 5 with <paramref name="total"/> participants sorted by points.</summary>
    private void GivenClients(int total)
    {
        _h.Api.OnGraphQL(r =>
        {
            var v = r.GraphQLVariables;
            if (v["campaignId"]!.GetValue<long>() != 5)
                return new JsonObject { ["campaignById"] = new JsonArray(), ["clientsByCampaign"] = new JsonObject { ["items"] = new JsonArray(), ["totalCount"] = 0 } };

            var skip = v["skip"]!.GetValue<int>();
            var take = v["take"]!.GetValue<int>();
            var items = new JsonArray();
            for (var i = skip; i < Math.Min(total, skip + take); i++)
                items.Add(new JsonObject { ["clientId"] = i + 1, ["name"] = $"P{i + 1}", ["totalEntries"] = 1000 - i });
            return new JsonObject
            {
                ["campaignById"] = new JsonArray(new JsonObject { ["campaignId"] = 5 }),
                ["clientsByCampaign"] = new JsonObject { ["items"] = items, ["totalCount"] = total }
            };
        });
    }

    // ---------------------------------------------------------------- list / get

    [Fact]
    public async Task ParticipantsList_ShouldSendFiltersAndOrdering()
    {
        GivenClients(3);

        var result = await _sut.ParticipantsList(5, search: "Ana", isWinner: false, emailVerified: true, orderBy: "points");

        McpHarness.ShouldSucceed(result);
        var request = _h.Api.Requests.Single();
        request.GraphQLQuery.Should().Contain("clientsByCampaign(").And.Contain("totalEntries: DESC")
            .And.Contain("$search").And.Contain("$isWinner").And.Contain("$emailVerified").And.NotContain("$isDisqualified");
        request.GraphQLVariables["search"]!.GetValue<string>().Should().Be("Ana");
        request.GraphQLVariables["isWinner"]!.GetValue<bool>().Should().BeFalse();
        request.GraphQLQuery.Should().NotContain("email\n").And.NotContain(" phone");
    }

    [Fact]
    public async Task ParticipantsList_ShouldReturnNotFound_ForACampaignOfAnotherOwner()
    {
        GivenClients(3);

        McpHarness.ErrorCode(await _sut.ParticipantsList(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task ParticipantsList_ShouldRefuseAnUnknownOrdering()
    {
        McpHarness.ErrorCode(await _sut.ParticipantsList(5, orderBy: "name")).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ParticipantsList_ShouldPageInBlocksOf50()
    {
        GivenClients(500);

        var page = McpHarness.Structured(await _sut.ParticipantsList(5, take: 200));

        _h.Api.Requests.Should().HaveCount(4).And.OnlyContain(r => r.GraphQLVariables["take"]!.GetValue<int>() == 50);
        page["items"]!.AsArray().Should().HaveCount(200);
        page["nextSkip"]!.GetValue<int>().Should().Be(200);
    }

    [Fact]
    public async Task ParticipantGet_ShouldReturnNotFound_WhenTheParticipantIsOfAnotherOwner()
    {
        _h.Api.OnGraphQL(_ => new JsonObject { ["clientById"] = new JsonArray() });

        McpHarness.ErrorCode(await _sut.ParticipantGet(77)).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Single().GraphQLVariables["id"]!.GetValue<long>().Should().Be(77);
    }

    [Fact]
    public async Task ParticipantGet_ShouldReturnTheParticipant()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"clientById":[{"clientId":77,"name":"Ana","totalEntries":12}]}""")!.AsObject());

        McpHarness.Structured(await _sut.ParticipantGet(77))["name"]!.GetValue<string>().Should().Be("Ana");
    }

    // ---------------------------------------------------------------- leaderboard

    [Fact]
    public async Task Leaderboard_ShouldBeCappedAt100_WithPositions_AndDisqualifiedExcluded()
    {
        GivenClients(500);

        var result = await _sut.ParticipantsLeaderboard(5, take: 1000);

        var page = McpHarness.Structured(result);
        var items = page["items"]!.AsArray();
        items.Should().HaveCount(ParticipantTools.MAX_LEADERBOARD);
        items.Select(i => i!["position"]!.GetValue<int>()).Should().Equal(Enumerable.Range(1, 100));
        items[0]!["totalEntries"]!.GetValue<int>().Should().Be(1000);
        _h.Api.Requests.Should().HaveCount(2);
        _h.Api.Requests.Should().OnlyContain(r =>
            r.GraphQLVariables["isDisqualified"]!.GetValue<bool>() == false
            && r.GraphQLQuery.Contains("isDisqualified: { eq: $isDisqualified }")
            && r.GraphQLQuery.Contains("totalEntries: DESC"));
        _h.Api.Requests.Select(r => r.GraphQLVariables["skip"]!.GetValue<int>()).Should().Equal(0, 50);
    }

    [Fact]
    public async Task Leaderboard_ShouldDefaultTo10()
    {
        GivenClients(30);

        var items = McpHarness.Structured(await _sut.ParticipantsLeaderboard(5))["items"]!.AsArray();

        items.Should().HaveCount(ParticipantTools.DEFAULT_LEADERBOARD);
        items.Last()!["position"]!.GetValue<int>().Should().Be(10);
    }

    [Fact]
    public async Task Leaderboard_ShouldReturnNotFound_ForACampaignOfAnotherOwner()
    {
        GivenClients(3);

        McpHarness.ErrorCode(await _sut.ParticipantsLeaderboard(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    // ---------------------------------------------------------------- exports

    private static HttpResponseMessage CsvWithBom(string csv) =>
        FakeViraltApi.Bytes(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv");

    [Fact]
    public async Task ParticipantsExport_ShouldReturnTheCsvAsText_WithoutBom()
    {
        const string csv = "ClientId,Name,Email\n1,Ana,ana@x.com\n2,Bia,bia@x.com\n";
        _h.Api.On("GET", "api/Client/export/5?format=csv", _ => CsvWithBom(csv));

        var result = await _sut.ParticipantsExport(5);

        McpHarness.ShouldSucceed(result);
        McpHarness.Text(result).Should().Be(csv);
        McpHarness.Text(result)[0].Should().Be('C');
        var structured = McpHarness.Structured(result);
        structured["content"]!.GetValue<string>().Should().Be(csv);
        structured["format"]!.GetValue<string>().Should().Be("csv");
        structured["rowCount"]!.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public async Task ParticipantsExport_ShouldRefuseOtherFormats()
    {
        McpHarness.ErrorCode(await _sut.ParticipantsExport(5, "xlsx")).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ParticipantsExport_ShouldReturnNotFound_ForACampaignOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Client/export/99?format=csv", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.ParticipantsExport(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task NewsletterExport_ShouldReturnTheCsvAsText_WithoutBom()
    {
        const string csv = "Nome,E-mail,Data,Consentimento\nAna,ana@x.com,2026-12-01,Aceito\n";
        _h.Api.On("GET", "api/Client/newsletter/5", _ => CsvWithBom(csv));

        var result = await _sut.NewsletterExport(5);

        McpHarness.Text(result).Should().Be(csv);
        McpHarness.Structured(result)["rowCount"]!.GetValue<int>().Should().Be(1);
    }

    // ---------------------------------------------------------------- answers / disqualify / delete

    [Fact]
    public async Task AnswersList_ShouldGetAndPage()
    {
        _h.Api.OnJson("GET", "api/Client/answers/5", """[{"clientId":1},{"clientId":2},{"clientId":3}]""");

        var page = McpHarness.Structured(await _sut.AnswersList(5, skip: 2));

        page["items"]!.AsArray().Should().ContainSingle();
        page["hasMore"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task ParticipantDisqualify_ShouldPostDisqualify()
    {
        _h.Api.OnJson("POST", "api/Client/disqualify/77", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _sut.ParticipantDisqualify(77));
        _h.Api.Requests.Single().Method.Should().Be("POST");
    }

    [Fact]
    public async Task ParticipantDelete_ShouldSendDelete_AndMap404()
    {
        _h.Api.OnJson("DELETE", "api/Client/delete/77", """{"sucesso":true}""");
        _h.Api.On("DELETE", "api/Client/delete/99", HttpStatusCode.NotFound, null);

        McpHarness.ShouldSucceed(await _sut.ParticipantDelete(77));
        McpHarness.ErrorCode(await _sut.ParticipantDelete(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }
}
