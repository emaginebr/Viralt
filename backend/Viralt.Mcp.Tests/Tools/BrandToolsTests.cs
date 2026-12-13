using System.ComponentModel;
using System.Net;
using System.Reflection;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T037 (feature 014, specs/014-brands/contracts/mcp-tools.md) — the 5 brand tools: route, method and body
/// sent to the API, annotations (ReadOnly / Destructive / Idempotent), patch of <c>brand_update</c> (reads
/// <c>GET api/Brand/get/{id}</c>, merges the informed fields, <c>profiles</c> replaces the list, read-only
/// keys never sent back), API codes forwarded and the route map.
/// </summary>
public class BrandToolsTests
{
    private readonly McpHarness _h = new();
    private readonly BrandTools _sut;

    public BrandToolsTests()
    {
        _sut = _h.Tool<BrandTools>();
    }

    /// <summary>Owner's brand as <c>GET api/Brand/get/{id}</c> answers it.</summary>
    private const string CURRENT_BRAND = """
        {
          "sucesso": true,
          "brand": {
            "brandId": 3, "name": "Pontua", "slug": "pontua",
            "logoImage": "campaigns/42/logo.png", "logoImageUrl": "https://cdn/x/logo.png",
            "websiteUrl": "https://pontua.app", "contactEmail": "contato@pontua.app", "showContactEmail": false,
            "profiles": [
              { "network": 1, "url": "https://www.instagram.com/pontua/", "label": null },
              { "network": 99, "url": "https://apps.apple.com/app/id123", "label": "App Store" }
            ],
            "campaignCount": 2, "createdAt": "2026-12-10T12:00:00", "updatedAt": null
          }
        }
        """;

    private void GivenCurrentBrand() => _h.Api.OnJson("GET", "api/Brand/get/3", CURRENT_BRAND);

    private void GivenUpdateEchoes() =>
        _h.Api.On("POST", "api/Brand/update", r => FakeViraltApi.Json(HttpStatusCode.OK, $$"""{"sucesso":true,"brand":{{r.BodyText}}}"""));

    private static McpServerToolAttribute Attribute(string name) => ToolAnnotationsTests.Attributes()[name];

    private static string DescriptionOf(string toolName, Type toolType) =>
        toolType.GetMethods()
            .Single(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name == toolName)
            .GetCustomAttribute<DescriptionAttribute>()!.Description;

    // ---------------------------------------------------------------- annotations / route map

    [Theory]
    [InlineData("brand_list")]
    [InlineData("brand_get")]
    public void ReadTools_ShouldBeReadOnlyIdempotentAndClosedWorld(string name)
    {
        var attribute = Attribute(name);

        attribute.ReadOnly.Should().BeTrue();
        attribute.Idempotent.Should().BeTrue();
        attribute.OpenWorld.Should().BeFalse();
    }

    [Fact]
    public void BrandCreate_ShouldBeAWriteThatIsNeitherDestructiveNorIdempotent()
    {
        var attribute = Attribute("brand_create");

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeFalse();
        attribute.Idempotent.Should().BeFalse();
    }

    [Fact]
    public void BrandUpdate_ShouldBeIdempotentAndNotDestructive()
    {
        var attribute = Attribute("brand_update");

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeFalse();
        attribute.Idempotent.Should().BeTrue();
    }

    [Fact]
    public void BrandDelete_ShouldBeDestructive_AndAskForConfirmationInTheDescription()
    {
        var attribute = Attribute("brand_delete");

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeTrue();
        DescriptionOf("brand_delete", typeof(BrandTools)).Should().Contain("DESTRUCTIVE").And.Contain("BRAND_HAS_CAMPAIGNS");
    }

    [Theory]
    [InlineData("brand_list", "GET", "api/Brand/list")]
    [InlineData("brand_get", "GET", "api/Brand/get/{id}")]
    [InlineData("brand_create", "POST", "api/Brand/insert")]
    [InlineData("brand_update", "POST", "api/Brand/update")]
    [InlineData("brand_update", "GET", "api/Brand/get/{id}")]
    [InlineData("brand_delete", "DELETE", "api/Brand/delete/{id}")]
    public void ToolRouteMap_ShouldMapTheBrandToolToItsRoute(string tool, string method, string route)
    {
        ToolRouteMap.Tools.Should().ContainKey(tool);
        ToolRouteMap.Tools[tool].Should().Contain(r => r.HttpMethod == method && r.Target == route);
    }

    [Fact]
    public void ToolRouteMap_ShouldExcludeTheStaticNetworkCatalog()
    {
        ToolRouteMap.IsExcluded("GET", "api/Brand/networks").Should().BeTrue();
        ToolRouteMap.Tools.Keys.Should().NotContain("brand_networks");
    }

    [Fact]
    public void BrandCreateAndList_ShouldDescribeTheNetworkCatalogAndTheLimit()
    {
        DescriptionOf("brand_create", typeof(BrandTools)).Should()
            .Contain("PLAN_LIMIT_REACHED").And.Contain("limit=brands").And.Contain("EMAIL_NOT_CONFIRMED").And.Contain("1 Instagram").And.Contain("99");
        DescriptionOf("brand_list", typeof(BrandTools)).Should().Contain("max").And.Contain("4 TikTok");
        DescriptionOf("brand_update", typeof(BrandTools)).Should().Contain("BRAND_PROFILE_IN_USE").And.Contain("replaces");
    }

    // ---------------------------------------------------------------- list / get

    [Fact]
    public async Task BrandList_ShouldGetTheListWithCountAndMax()
    {
        _h.Api.OnJson("GET", "api/Brand/list", """
            {"sucesso":true,"brands":[{"brandId":3,"name":"Pontua"},{"brandId":4,"name":"Outra"}],"count":2,"max":10}
            """);

        var result = await _sut.BrandList();

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/Brand/list");
        var page = McpHarness.Structured(result);
        page["brands"]!.AsArray().Should().HaveCount(2);
        page["count"]!.GetValue<int>().Should().Be(2);
        page["max"]!.GetValue<int>().Should().Be(10);
        McpHarness.Text(result).Should().Contain("2 of 10");
    }

    [Fact]
    public async Task BrandGet_ShouldGetTheBrandById()
    {
        GivenCurrentBrand();

        var result = await _sut.BrandGet(3);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/Brand/get/3");
        McpHarness.Structured(result)["name"]!.GetValue<string>().Should().Be("Pontua");
    }

    [Fact]
    public async Task BrandGet_ShouldReturnNotFound_WhenTheBrandIsOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Brand/get/99", HttpStatusCode.NotFound,
            """{"sucesso":false,"mensagem":"Marca não encontrada","code":"BRAND_NOT_FOUND"}""");

        var result = await _sut.BrandGet(99);

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().BeOneOf(ApiErrorCodes.NOT_FOUND, "BRAND_NOT_FOUND");
    }

    [Fact]
    public async Task BrandGet_ShouldRefuseNonPositiveIds_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.BrandGet(0)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- create

    [Fact]
    public async Task BrandCreate_ShouldPostInsert_WithTheInformedFieldsAndProfiles()
    {
        _h.Api.OnJson("POST", "api/Brand/insert", """{"sucesso":true,"brand":{"brandId":5,"name":"Pontua"}}""");

        var result = await _sut.BrandCreate("  Pontua  ", logoImage: "campaigns/42/logo.png", websiteUrl: "https://pontua.app",
            contactEmail: "contato@pontua.app", showContactEmail: true,
            profiles: new[]
            {
                new BrandProfileInput { Network = 1, Url = "https://www.instagram.com/pontua/" },
                new BrandProfileInput { Network = 99, Url = "https://apps.apple.com/app/id123", Label = "App Store" }
            });

        McpHarness.ShouldSucceed(result);
        McpHarness.Structured(result)["brandId"]!.GetValue<int>().Should().Be(5);
        var body = _h.Api.Requests.Single(r => r.Method == "POST" && r.Path == "api/Brand/insert").BodyObject;
        body["name"]!.GetValue<string>().Should().Be("Pontua");
        body["logoImage"]!.GetValue<string>().Should().Be("campaigns/42/logo.png");
        body["websiteUrl"]!.GetValue<string>().Should().Be("https://pontua.app");
        body["contactEmail"]!.GetValue<string>().Should().Be("contato@pontua.app");
        body["showContactEmail"]!.GetValue<bool>().Should().BeTrue();
        var profiles = body["profiles"]!.AsArray();
        profiles.Should().HaveCount(2);
        profiles[0]!["network"]!.GetValue<int>().Should().Be(1);
        profiles[1]!["label"]!.GetValue<string>().Should().Be("App Store");
        body.ContainsKey("userId").Should().BeFalse("the owner comes from the token");
    }

    [Fact]
    public async Task BrandCreate_ShouldSendAnEmptyProfileList_WhenNoneIsInformed()
    {
        _h.Api.OnJson("POST", "api/Brand/insert", """{"sucesso":true,"brand":{"brandId":5,"name":"Pontua"}}""");

        await _sut.BrandCreate("Pontua");

        var body = _h.Api.Requests.Single().BodyObject;
        body["profiles"]!.AsArray().Should().BeEmpty();
        body["showContactEmail"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task BrandCreate_ShouldRequireName_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.BrandCreate("   ")).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task BrandCreate_ShouldForwardPlanLimitReached_WithLimitUsageAndRequiredPlan()
    {
        _h.Api.On("POST", "api/Brand/insert", HttpStatusCode.Forbidden,
            """{"sucesso":false,"mensagem":"Seu plano permite 1 marca(s). Faça upgrade para criar mais.","erros":[],"code":"PLAN_LIMIT_REACHED","limit":"brands","current":1,"max":1,"requiredPlan":"basic"}""");

        var result = await _sut.BrandCreate("Pontua");

        McpHarness.ErrorCode(result).Should().Be("PLAN_LIMIT_REACHED");
        McpHarness.Text(result).Should().Be(
            "PLAN_LIMIT_REACHED: Seu plano permite 1 marca(s). Faça upgrade para criar mais. (limit: brands; usage: 1 of 1; requiredPlan: basic)");
        var erros = McpHarness.Structured(result)["erros"]!.AsArray().Select(e => e!.GetValue<string>());
        erros.Should().Equal("limit: brands", "usage: 1 of 1", "requiredPlan: basic");
    }

    [Fact]
    public async Task BrandList_ShouldSayUnlimited_WhenMaxIsNull()
    {
        _h.Api.OnJson("GET", "api/Brand/list", """{"sucesso":true,"brands":[{"brandId":3,"name":"Pontua"}],"count":1,"max":null}""");

        var result = await _sut.BrandList();

        McpHarness.ShouldSucceed(result);
        McpHarness.Text(result).Should().Contain("unlimited on this plan");
    }

    [Fact]
    public async Task BrandCreate_ShouldForwardEmailNotConfirmed_WhenTheApiAnswers403()
    {
        _h.Api.On("POST", "api/Brand/insert", HttpStatusCode.Forbidden,
            """{"sucesso":false,"mensagem":"Confirme seu e-mail.","erros":[],"code":"EMAIL_NOT_CONFIRMED"}""");

        McpHarness.ErrorCode(await _sut.BrandCreate("Pontua")).Should().Be("EMAIL_NOT_CONFIRMED");
    }

    // ---------------------------------------------------------------- update (patch)

    [Fact]
    public async Task BrandUpdate_ShouldReadTheBrand_AndMergeOnlyThePatchedFields_KeepingTheProfiles()
    {
        GivenCurrentBrand();
        GivenUpdateEchoes();

        var result = await _sut.BrandUpdate(3, name: " Pontua App ", showContactEmail: true);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Select(r => $"{r.Method} {r.Path}").Should().Equal("GET api/Brand/get/3", "POST api/Brand/update");
        var body = _h.Api.Requests[1].BodyObject;
        body["brandId"]!.GetValue<long>().Should().Be(3);
        body["name"]!.GetValue<string>().Should().Be("Pontua App");
        body["showContactEmail"]!.GetValue<bool>().Should().BeTrue();
        // Kept from the current brand.
        body["websiteUrl"]!.GetValue<string>().Should().Be("https://pontua.app");
        body["contactEmail"]!.GetValue<string>().Should().Be("contato@pontua.app");
        body["logoImage"]!.GetValue<string>().Should().Be("campaigns/42/logo.png");
        var profiles = body["profiles"]!.AsArray();
        profiles.Should().HaveCount(2, "profiles not sent keep the current list");
        profiles.Select(p => p!["network"]!.GetValue<int>()).Should().Equal(1, 99);
        // Read-only keys are never sent back.
        foreach (var key in new[] { "slug", "logoImageUrl", "campaignCount", "createdAt", "updatedAt" })
            body.ContainsKey(key).Should().BeFalse($"{key} is read-only");
    }

    [Fact]
    public async Task BrandUpdate_ShouldReplaceTheWholeProfileList_WhenProfilesAreSent()
    {
        GivenCurrentBrand();
        GivenUpdateEchoes();

        await _sut.BrandUpdate(3, profiles: new[] { new BrandProfileInput { Network = 4, Url = "https://www.tiktok.com/@pontua" } });

        var body = _h.Api.Requests[1].BodyObject;
        var profile = body["profiles"]!.AsArray().Should().ContainSingle().Subject!;
        profile["network"]!.GetValue<int>().Should().Be(4);
        profile["url"]!.GetValue<string>().Should().Be("https://www.tiktok.com/@pontua");
        body["name"]!.GetValue<string>().Should().Be("Pontua");
    }

    [Fact]
    public async Task BrandUpdate_ShouldClearAllProfiles_WhenAnEmptyListIsSent()
    {
        GivenCurrentBrand();
        GivenUpdateEchoes();

        await _sut.BrandUpdate(3, profiles: Array.Empty<BrandProfileInput>());

        _h.Api.Requests[1].BodyObject["profiles"]!.AsArray().Should().BeEmpty();
    }

    [Fact]
    public async Task BrandUpdate_ShouldClearAText_WhenAnEmptyStringIsSent()
    {
        GivenCurrentBrand();
        GivenUpdateEchoes();

        await _sut.BrandUpdate(3, websiteUrl: "");

        _h.Api.Requests[1].BodyObject["websiteUrl"]!.GetValue<string>().Should().BeEmpty();
    }

    [Fact]
    public async Task BrandUpdate_ShouldRefuseAnEmptyPatch_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.BrandUpdate(3)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task BrandUpdate_ShouldReturnNotFound_AndNotSave_WhenTheBrandIsOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Brand/get/99", HttpStatusCode.NotFound, """{"sucesso":false,"mensagem":"Marca não encontrada"}""");

        var result = await _sut.BrandUpdate(99, name: "x");

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task BrandUpdate_ShouldForwardBrandProfileInUse_WithTheCampaigns()
    {
        GivenCurrentBrand();
        _h.Api.On("POST", "api/Brand/update", HttpStatusCode.Conflict, """
            {"sucesso":false,"mensagem":"Perfil em uso","erros":[],"code":"BRAND_PROFILE_IN_USE","campaigns":[{"campaignId":7,"title":"Natal"}]}
            """);

        var result = await _sut.BrandUpdate(3, profiles: Array.Empty<BrandProfileInput>());

        McpHarness.ErrorCode(result).Should().Be("BRAND_PROFILE_IN_USE");
        McpHarness.Text(result).Should().Contain("Perfil em uso");
    }

    // ---------------------------------------------------------------- delete

    [Fact]
    public async Task BrandDelete_ShouldSendDelete()
    {
        _h.Api.OnJson("DELETE", "api/Brand/delete/3", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _sut.BrandDelete(3));
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "DELETE" && r.Path == "api/Brand/delete/3");
    }

    [Fact]
    public async Task BrandDelete_ShouldForwardBrandHasCampaigns()
    {
        _h.Api.On("DELETE", "api/Brand/delete/3", HttpStatusCode.Conflict,
            """{"sucesso":false,"mensagem":"A marca tem campanhas.","erros":[],"code":"BRAND_HAS_CAMPAIGNS"}""");

        McpHarness.ErrorCode(await _sut.BrandDelete(3)).Should().Be("BRAND_HAS_CAMPAIGNS");
    }

    [Fact]
    public async Task BrandDelete_ShouldRefuseNonPositiveIds_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.BrandDelete(-1)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }
}
