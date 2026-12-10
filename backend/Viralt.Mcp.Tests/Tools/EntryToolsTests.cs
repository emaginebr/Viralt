using System.Net;
using System.Text.Json.Nodes;
using Viralt.DTO.Campaign;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>T033 — entry method (task) tools: catalog, list with paging, create, update (patch without <c>stats</c>), reorder, delete.</summary>
public class EntryToolsTests
{
    private readonly McpHarness _h = new();
    private readonly EntryTools _sut;

    private const string ENTRIES = """
        [
          {"entryId":10,"campaignId":5,"entryType":8,"title":"Código","entries":5,"daily":false,"mandatory":false,"unlockAfterPoints":0,
           "sortOrder":0,"entryValue":"SEGREDO","requireVerification":false,"stats":{"approved":3,"pending":0,"rejected":0}},
          {"entryId":11,"campaignId":5,"entryType":1,"title":"Visite","entries":2,"daily":true,"mandatory":false,"unlockAfterPoints":0,
           "sortOrder":4,"targetUrl":"https://example.com","requireVerification":false,"stats":{"approved":1,"pending":0,"rejected":0}},
          {"entryId":12,"campaignId":5,"entryType":49,"title":"Agenda","entries":1,"daily":false,"mandatory":false,"unlockAfterPoints":0,
           "sortOrder":2,"eventStartAt":"2026-12-20T13:00:00","requireVerification":false,"stats":{"approved":0,"pending":0,"rejected":0}}
        ]
        """;

    public EntryToolsTests()
    {
        _sut = _h.Tool<EntryTools>();
        _h.Api.OnJson("GET", "api/CampaignEntry/list/5", ENTRIES);
        _h.Api.On("POST", "api/CampaignEntry/insert", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));
        _h.Api.On("POST", "api/CampaignEntry/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));
    }

    [Fact]
    public async Task EntryTypesCatalog_ShouldBeStatic_AndListTheEnabledTypes()
    {
        var result = await _sut.EntryTypesCatalogTool();

        var catalog = McpHarness.Structured(result);
        catalog["enabledCount"]!.GetValue<int>().Should().Be(EntryActionTypes.Enabled.Count);
        catalog["types"]!.AsArray().Should().HaveCount(EntryActionTypes.Enabled.Count);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task EntriesList_ShouldGetTheListAndPageIt_KeepingStatsAndSecretCode()
    {
        var result = await _sut.EntriesList(5, skip: 1, take: 1);

        var page = McpHarness.Structured(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/CampaignEntry/list/5");
        page["items"]!.AsArray().Should().ContainSingle().Which!["entryId"]!.GetValue<int>().Should().Be(11);
        page["totalCount"]!.GetValue<int>().Should().Be(3);
        page["hasMore"]!.GetValue<bool>().Should().BeTrue();
        page["nextSkip"]!.GetValue<int>().Should().Be(2);

        var first = McpHarness.Structured(await _sut.EntriesList(5))["items"]![0]!;
        first["entryValue"]!.GetValue<string>().Should().Be("SEGREDO");
        first["stats"]!["approved"]!.GetValue<int>().Should().Be(3);
    }

    [Fact]
    public async Task EntriesList_ShouldReturnNotFound_WhenTheCampaignIsOfAnotherOwner()
    {
        _h.Api.On("GET", "api/CampaignEntry/list/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.EntriesList(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task EntryCreate_ShouldPostInsert_AtTheEndOfTheList_WithDatesInUtc()
    {
        var result = await _sut.EntryCreate(5, new EntryInput
        {
            EntryType = 49,
            Title = "Salve na agenda",
            Entries = 3,
            EventStartAt = "2026-12-20T10:00:00-03:00",
            EventEndAt = ""
        });

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single(r => r.Path == "api/CampaignEntry/insert").BodyObject;
        body["entryId"]!.GetValue<long>().Should().Be(0);
        body["campaignId"]!.GetValue<long>().Should().Be(5);
        body["entryType"]!.GetValue<int>().Should().Be(49);
        body["title"]!.GetValue<string>().Should().Be("Salve na agenda");
        body["entries"]!.GetValue<int>().Should().Be(3);
        body["sortOrder"]!.GetValue<int>().Should().Be(5);
        body["eventStartAt"]!.GetValue<string>().Should().Be("2026-12-20T13:00:00");
        body["eventEndAt"].Should().BeNull();
        body["daily"]!.GetValue<bool>().Should().BeFalse();
        body["mandatory"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task EntryCreate_ShouldNotReadTheList_WhenSortOrderIsInformed()
    {
        await _sut.EntryCreate(5, new EntryInput { EntryType = 1, Title = "x", Entries = 1, SortOrder = 0, TargetUrl = "https://a.b" });

        _h.Api.Requests.Select(r => r.Path).Should().Equal("api/CampaignEntry/insert");
    }

    [Theory]
    [InlineData(null, "t", 1)]
    [InlineData(1, " ", 1)]
    [InlineData(1, "t", null)]
    public async Task EntryCreate_ShouldRequireTypeTitleAndPoints(int? type, string? title, int? entries)
    {
        var result = await _sut.EntryCreate(5, new EntryInput { EntryType = type, Title = title, Entries = entries });

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task EntryCreate_ShouldForwardTheValidatorError()
    {
        var h = new McpHarness();
        h.Api.On("POST", "api/CampaignEntry/insert", HttpStatusCode.BadRequest,
            """{"sucesso":false,"mensagem":"Dados inválidos","erros":["URL de destino obrigatória"]}""");

        var result = await h.Tool<EntryTools>().EntryCreate(5, new EntryInput { EntryType = 1, Title = "x", Entries = 1, SortOrder = 0 });

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.VALIDATION_ERROR);
        McpHarness.Structured(result)["erros"]!.AsArray().Select(e => e!.GetValue<string>()).Should().Equal("URL de destino obrigatória");
    }

    [Fact]
    public async Task EntryUpdate_ShouldPatchTheCurrentEntry_WithoutStats()
    {
        var result = await _sut.EntryUpdate(5, 10, new EntryInput { Entries = 20 });

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Select(r => $"{r.Method} {r.Path}").Should().Equal("GET api/CampaignEntry/list/5", "POST api/CampaignEntry/update");
        var body = _h.Api.Requests[1].BodyObject;
        body["entryId"]!.GetValue<long>().Should().Be(10);
        body["campaignId"]!.GetValue<long>().Should().Be(5);
        body["entries"]!.GetValue<int>().Should().Be(20);
        body["title"]!.GetValue<string>().Should().Be("Código");
        body["entryValue"]!.GetValue<string>().Should().Be("SEGREDO");
        body.ContainsKey("stats").Should().BeFalse();
    }

    [Fact]
    public async Task EntryUpdate_ShouldReturnNotFound_WhenTheEntryIsNotInTheCampaign()
    {
        var result = await _sut.EntryUpdate(5, 777, new EntryInput { Entries = 2 });

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Should().NotContain(r => r.Method == "POST");
    }

    [Fact]
    public async Task EntryUpdate_ShouldRefuseAnEmptyPatch()
    {
        McpHarness.ErrorCode(await _sut.EntryUpdate(5, 10, new EntryInput())).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task EntriesReorder_ShouldPostTheNewPositions()
    {
        _h.Api.OnJson("POST", "api/CampaignEntry/reorder", """{"sucesso":true}""");

        var result = await _sut.EntriesReorder(new[]
        {
            new EntryOrderInput { EntryId = 12, SortOrder = 0 },
            new EntryOrderInput { EntryId = 10, SortOrder = 1 }
        });

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single().Json!.AsArray();
        body.Select(i => (i!["entryId"]!.GetValue<long>(), i["sortOrder"]!.GetValue<int>())).Should().Equal((12L, 0), (10L, 1));
    }

    [Fact]
    public async Task EntriesReorder_ShouldRefuseAnEmptyList()
    {
        McpHarness.ErrorCode(await _sut.EntriesReorder(Array.Empty<EntryOrderInput>())).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
    }

    [Fact]
    public async Task EntryDelete_ShouldSendDelete()
    {
        _h.Api.OnJson("DELETE", "api/CampaignEntry/delete/10", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _sut.EntryDelete(10));
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "DELETE" && r.Path == "api/CampaignEntry/delete/10");
    }
}
