using System.ComponentModel;
using System.Net;
using System.Reflection;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T037 (feature 014, specs/014-brands/contracts/mcp-tools.md) — new parameters of the existing tools:
/// <c>campaign_create</c> requires <c>brandId</c> (BRAND_REQUIRED without calling the API),
/// <c>campaign_update</c> takes <c>brandId</c> (and never sends back the read-only <c>brand</c> /
/// <c>canChangeBrand</c>), <c>entry_create</c>/<c>entry_update</c> take <c>useBrandProfile</c>; the new
/// API codes are forwarded and described; the GraphQL reads and the server instructions mention brands.
/// </summary>
public class BrandParameterToolsTests
{
    private readonly McpHarness _h = new();
    private readonly CampaignTools _campaigns;
    private readonly EntryTools _entries;

    private const string CURRENT_CAMPAIGN = """
        {
          "campaignId": 7, "userId": 42, "title": "Sorteio", "slug": "sorteio", "status": 2, "isPublished": false,
          "entryType": "1", "winnerCount": 1, "brandId": 3, "canChangeBrand": true,
          "brand": { "brandId": 3, "name": "Pontua", "logoImageUrl": "https://cdn/x/logo.png" },
          "logoImageUrl": "https://cdn/x/logo.png", "topImageUrl": null, "bgImageUrl": null
        }
        """;

    private const string ENTRIES = """
        [
          {"entryId":11,"campaignId":5,"entryType":4,"title":"TikTok","entries":2,"daily":false,"mandatory":false,"unlockAfterPoints":0,
           "sortOrder":0,"targetUrl":"https://www.tiktok.com/@pontua","useBrandProfile":true,"requireVerification":false,
           "stats":{"approved":0,"pending":0,"rejected":0}}
        ]
        """;

    public BrandParameterToolsTests()
    {
        _campaigns = _h.Tool<CampaignTools>();
        _entries = _h.Tool<EntryTools>();
    }

    private static string DescriptionOf(Type toolType, string toolName) =>
        toolType.GetMethods()
            .Single(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name == toolName)
            .GetCustomAttribute<DescriptionAttribute>()!.Description;

    private static string PropertyDescription(Type type, string property) =>
        type.GetProperty(property)!.GetCustomAttribute<DescriptionAttribute>()!.Description;

    // ---------------------------------------------------------------- campaign_create

    [Theory]
    [InlineData(null)]
    [InlineData(0L)]
    [InlineData(-4L)]
    public async Task CampaignCreate_ShouldRefuseWithBrandRequired_WithoutCallingTheApi(long? brandId)
    {
        var result = await _campaigns.CampaignCreate(new CampaignInput { Title = "Nova", BrandId = brandId });

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().Be("BRAND_REQUIRED");
        McpHarness.Text(result).Should().Contain("brand_list").And.Contain("brand_create");
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task CampaignCreate_ShouldSendTheBrandId()
    {
        _h.Api.OnJson("POST", "api/Campaign/insert", """{"campaignId":8,"slug":"nova","brandId":3}""");

        McpHarness.ShouldSucceed(await _campaigns.CampaignCreate(new CampaignInput { Title = "Nova", BrandId = 3 }));

        _h.Api.Requests.Single().BodyObject["brandId"]!.GetValue<long>().Should().Be(3);
    }

    [Fact]
    public async Task CampaignCreate_ShouldForwardBrandNotFound_WhenTheBrandIsOfAnotherAccount()
    {
        _h.Api.On("POST", "api/Campaign/insert", HttpStatusCode.NotFound,
            """{"sucesso":false,"mensagem":"Marca não encontrada","erros":[],"code":"BRAND_NOT_FOUND"}""");

        var result = await _campaigns.CampaignCreate(new CampaignInput { Title = "Nova", BrandId = 99 });

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().BeOneOf("BRAND_NOT_FOUND", ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public void CampaignCreate_ShouldDescribeTheRequiredBrand()
    {
        DescriptionOf(typeof(CampaignTools), "campaign_create").Should()
            .Contain("brandId").And.Contain("brand_list").And.Contain("BRAND_REQUIRED").And.Contain("BRAND_NOT_FOUND");
        PropertyDescription(typeof(CampaignInput), nameof(CampaignInput.BrandId)).Should().Contain("Required on create");
    }

    // ---------------------------------------------------------------- campaign_update

    [Fact]
    public async Task CampaignUpdate_ShouldSendTheNewBrandId_AndNeverTheReadOnlyBrandSummary()
    {
        _h.Api.OnJson("GET", "api/Campaign/get/7", CURRENT_CAMPAIGN);
        _h.Api.On("POST", "api/Campaign/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        var result = await _campaigns.CampaignUpdate(7, new CampaignInput { BrandId = 4 });

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests[1].BodyObject;
        body["brandId"]!.GetValue<long>().Should().Be(4);
        body.ContainsKey("brand").Should().BeFalse();
        body.ContainsKey("canChangeBrand").Should().BeFalse();
        body["title"]!.GetValue<string>().Should().Be("Sorteio");
    }

    [Fact]
    public async Task CampaignUpdate_ShouldKeepTheCurrentBrand_WhenBrandIdIsNotInformed()
    {
        _h.Api.OnJson("GET", "api/Campaign/get/7", CURRENT_CAMPAIGN);
        _h.Api.On("POST", "api/Campaign/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        await _campaigns.CampaignUpdate(7, new CampaignInput { Title = "Novo" });

        _h.Api.Requests[1].BodyObject["brandId"]!.GetValue<long>().Should().Be(3);
    }

    [Fact]
    public async Task CampaignUpdate_ShouldForwardBrandChangeNotAllowed()
    {
        _h.Api.OnJson("GET", "api/Campaign/get/7", CURRENT_CAMPAIGN);
        _h.Api.On("POST", "api/Campaign/update", HttpStatusCode.Conflict,
            """{"sucesso":false,"mensagem":"A marca não pode ser trocada","erros":[],"code":"BRAND_CHANGE_NOT_ALLOWED"}""");

        var result = await _campaigns.CampaignUpdate(7, new CampaignInput { BrandId = 4 });

        McpHarness.ErrorCode(result).Should().Be("BRAND_CHANGE_NOT_ALLOWED");
    }

    [Fact]
    public async Task CampaignSetPublished_ShouldNotSendTheReadOnlyBrandSummary()
    {
        _h.Api.OnJson("GET", "api/Campaign/get/7", CURRENT_CAMPAIGN);
        _h.Api.On("POST", "api/Campaign/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        await _campaigns.CampaignSetPublished(7, true);

        var body = _h.Api.Requests[1].BodyObject;
        body["brandId"]!.GetValue<long>().Should().Be(3);
        body.ContainsKey("brand").Should().BeFalse();
        body.ContainsKey("canChangeBrand").Should().BeFalse();
    }

    [Fact]
    public void CampaignUpdate_ShouldDescribeTheBrandChangeRules()
    {
        DescriptionOf(typeof(CampaignTools), "campaign_update").Should()
            .Contain("brandId").And.Contain("BRAND_CHANGE_NOT_ALLOWED").And.Contain("BRAND_PROFILE_MISSING");
    }

    // ---------------------------------------------------------------- entry_create / entry_update

    [Fact]
    public async Task EntryCreate_ShouldSendUseBrandProfile_WithoutATargetUrl()
    {
        _h.Api.On("POST", "api/CampaignEntry/insert", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        var result = await _entries.EntryCreate(5, new EntryInput
        {
            EntryType = 1, Title = "Visite o site", Entries = 5, SortOrder = 0, UseBrandProfile = true
        });

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single(r => r.Path == "api/CampaignEntry/insert").BodyObject;
        body["useBrandProfile"]!.GetValue<bool>().Should().BeTrue();
        body.ContainsKey("targetUrl").Should().BeFalse();
    }

    [Fact]
    public async Task EntryCreate_ShouldSendAContentLink_WhenUseBrandProfileIsFalse()
    {
        _h.Api.On("POST", "api/CampaignEntry/insert", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        await _entries.EntryCreate(5, new EntryInput
        {
            EntryType = 12, Title = "Curta", Entries = 2, SortOrder = 0, UseBrandProfile = false,
            TargetUrl = "https://x.com/pontua/status/1"
        });

        var body = _h.Api.Requests.Single().BodyObject;
        body["useBrandProfile"]!.GetValue<bool>().Should().BeFalse();
        body["targetUrl"]!.GetValue<string>().Should().Be("https://x.com/pontua/status/1");
    }

    [Theory]
    [InlineData("BRAND_PROFILE_MISSING")]
    [InlineData("URL_NOT_FROM_BRAND")]
    public async Task EntryCreate_ShouldForwardTheBrandCodes(string code)
    {
        _h.Api.On("POST", "api/CampaignEntry/insert", HttpStatusCode.BadRequest,
            $$"""{"sucesso":false,"mensagem":"Recusado","erros":[],"code":"{{code}}","network":4}""");

        var result = await _entries.EntryCreate(5, new EntryInput { EntryType = 11, Title = "TikTok", Entries = 2, SortOrder = 0, UseBrandProfile = true });

        McpHarness.ErrorCode(result).Should().Be(code);
    }

    [Fact]
    public async Task EntryUpdate_ShouldSwitchToAContentLink_KeepingTheOtherFields()
    {
        _h.Api.OnJson("GET", "api/CampaignEntry/list/5", ENTRIES);
        _h.Api.On("POST", "api/CampaignEntry/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        var result = await _entries.EntryUpdate(5, 11, new EntryInput
        {
            UseBrandProfile = false, TargetUrl = "https://www.tiktok.com/@pontua/video/123"
        });

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single(r => r.Path == "api/CampaignEntry/update").BodyObject;
        body["useBrandProfile"]!.GetValue<bool>().Should().BeFalse();
        body["targetUrl"]!.GetValue<string>().Should().Be("https://www.tiktok.com/@pontua/video/123");
        body["title"]!.GetValue<string>().Should().Be("TikTok");
        body.ContainsKey("stats").Should().BeFalse();
    }

    [Fact]
    public async Task EntryUpdate_ShouldKeepUseBrandProfile_WhenNotInformed()
    {
        _h.Api.OnJson("GET", "api/CampaignEntry/list/5", ENTRIES);
        _h.Api.On("POST", "api/CampaignEntry/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

        await _entries.EntryUpdate(5, 11, new EntryInput { Title = "Siga no TikTok" });

        var body = _h.Api.Requests.Single(r => r.Path == "api/CampaignEntry/update").BodyObject;
        body["useBrandProfile"]!.GetValue<bool>().Should().BeTrue();
    }

    [Theory]
    [InlineData("entry_create")]
    [InlineData("entry_update")]
    public void EntryTools_ShouldDescribeUseBrandProfileAndTheBrandCodes(string toolName)
    {
        DescriptionOf(typeof(EntryTools), toolName).Should()
            .Contain("useBrandProfile").And.Contain("BRAND_PROFILE_MISSING").And.Contain("URL_NOT_FROM_BRAND");
        PropertyDescription(typeof(EntryInput), nameof(EntryInput.UseBrandProfile)).Should().Contain("(2)").And.Contain("53-56");
    }

    // ---------------------------------------------------------------- GraphQL reads / instructions

    [Fact]
    public void GraphQLQueries_ShouldReadTheBrandOfTheCampaign_AndUseBrandProfileOfTheEntries()
    {
        GraphQLQueries.CAMPAIGN_FIELDS.Should().Contain("brandId").And.Contain("brand {");
        GraphQLQueries.CAMPAIGN_SUMMARY_FIELDS.Should().Contain("brand {");
        GraphQLQueries.CAMPAIGN_ENTRY_FIELDS.Should().Contain("useBrandProfile");
    }

    [Fact]
    public void ServerInstructions_ShouldMentionBrandsAndTheLimit()
    {
        McpServerVersion.INSTRUCTIONS.Should()
            .Contain("brand_list").And.Contain("brand_create").And.Contain("PLAN_LIMIT_REACHED")
            .And.Contain("billing_plans_list").And.NotContain("BRAND_LIMIT_REACHED");
    }
}
