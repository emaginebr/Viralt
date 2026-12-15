using System.Net;
using System.Text.Json.Nodes;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T033 — account, analytics and campaign tools: route, method and body sent to the API, patch of
/// <c>campaign_update</c>/<c>campaign_set_published</c> (read <c>GET api/Campaign/get/{id}</c>, keep the
/// fields hidden by GraphQL), API errors forwarded with their code and 404 → <c>NOT_FOUND</c>.
/// </summary>
public class CampaignToolsTests
{
    private readonly McpHarness _h = new();
    private readonly CampaignTools _sut;

    public CampaignToolsTests()
    {
        _sut = _h.Tool<CampaignTools>();
    }

    /// <summary>Owner's full <c>CampaignInfo</c> as <c>GET api/Campaign/get/{id}</c> answers it.</summary>
    private const string CURRENT_CAMPAIGN = """
        {
          "campaignId": 7, "userId": 42, "title": "Sorteio de Natal", "description": "desc",
          "startTime": "2026-12-01T03:00:00", "endTime": "2026-12-25T02:59:00", "status": 2,
          "nameRequired": true, "emailRequired": true, "phoneRequired": false,
          "slug": "sorteio-natal", "timezone": "America/Sao_Paulo", "winnerCount": 3, "isPublished": false,
          "password": "segredo123", "geoCountries": "BR,PT",
          "welcomeEmailEnabled": true, "welcomeEmailSubject": "Bem-vindo!", "welcomeEmailBody": "<p>Olá</p>",
          "entryType": "1", "logoImage": "campaigns/42/logo.png",
          "logoImageUrl": "https://cdn/x/logo.png", "topImageUrl": null, "bgImageUrl": null,
          "bgImageMode": 2, "bgOverlay": 1, "totalEntries": 10, "totalParticipants": 4, "viewCount": 99,
          "requireEmailVerification": false
        }
        """;

    private void GivenCurrentCampaign() => _h.Api.OnJson("GET", "api/Campaign/get/7", CURRENT_CAMPAIGN);

    private void GivenUpdateEchoes() =>
        _h.Api.On("POST", "api/Campaign/update", r => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText));

    // ---------------------------------------------------------------- account / analytics

    [Fact]
    public async Task AccountGetProfile_ShouldGetAuthMe()
    {
        _h.Api.OnJson("GET", "api/auth/me", """{"userId":42,"name":"Ana","email":"ana@x.com","emailConfirmed":true}""");

        var result = await _h.Tool<AccountTools>().AccountGetProfile();

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/auth/me");
        McpHarness.Structured(result)["email"]!.GetValue<string>().Should().Be("ana@x.com");
    }

    [Fact]
    public async Task DashboardGetAnalytics_ShouldQueryDashboardAnalytics()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"dashboardAnalytics":{"activeCampaigns":2,"totalParticipantsAll":50,"totalEntriesAll":300}}""")!.AsObject());

        var result = await _h.Tool<AnalyticsTools>().DashboardGetAnalytics();

        McpHarness.Structured(result)["activeCampaigns"]!.GetValue<int>().Should().Be(2);
        _h.Api.Requests.Single().GraphQLQuery.Should().Contain("dashboardAnalytics");
    }

    [Fact]
    public async Task CampaignGetAnalytics_ShouldReturnNotFound_WhenTheCampaignIsOfAnotherOwner()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaignById":[],"campaignAnalytics":{"totalParticipants":0}}""")!.AsObject());

        var result = await _h.Tool<AnalyticsTools>().CampaignGetAnalytics(99);

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Single().GraphQLVariables["campaignId"]!.GetValue<long>().Should().Be(99);
    }

    // ---------------------------------------------------------------- list / get

    [Fact]
    public async Task CampaignsList_ShouldQueryCampaignsWithFilters_AndDefaultTake50()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaigns":{"items":[{"campaignId":1}],"totalCount":1}}""")!.AsObject());

        var result = await _sut.CampaignsList(search: " Natal ", status: 2);

        McpHarness.ShouldSucceed(result);
        var request = _h.Api.Requests.Single();
        request.GraphQLQuery.Should().Contain("campaigns(").And.Contain("$search").And.Contain("$status");
        request.GraphQLVariables["search"]!.GetValue<string>().Should().Be("Natal");
        request.GraphQLVariables["status"]!.GetValue<int>().Should().Be(2);
        request.GraphQLVariables["skip"]!.GetValue<int>().Should().Be(0);
        request.GraphQLVariables["take"]!.GetValue<int>().Should().Be(50);
        var page = McpHarness.Structured(result);
        page["totalCount"]!.GetValue<int>().Should().Be(1);
        page["hasMore"]!.GetValue<bool>().Should().BeFalse();
    }

    [Fact]
    public async Task CampaignsList_ShouldFilterByBrand_WhenBrandIdIsInformed()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaigns":{"items":[{"campaignId":1,"brandId":3}],"totalCount":1}}""")!.AsObject());

        var result = await _sut.CampaignsList(brandId: 3);

        McpHarness.ShouldSucceed(result);
        var request = _h.Api.Requests.Single();
        request.GraphQLQuery.Should().Contain("$brandId: Long!").And.Contain("{ brandId: { eq: $brandId } }")
            .And.NotContain("$search").And.NotContain("$status");
        request.GraphQLVariables["brandId"]!.GetValue<long>().Should().Be(3);
        request.GraphQLVariables.ContainsKey("search").Should().BeFalse();
        request.GraphQLVariables.ContainsKey("status").Should().BeFalse();
    }

    [Fact]
    public async Task CampaignsList_ShouldCombineBrandWithTheOtherFilters()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaigns":{"items":[],"totalCount":0}}""")!.AsObject());

        await _sut.CampaignsList(search: "Natal", status: 2, brandId: 3);

        var request = _h.Api.Requests.Single();
        request.GraphQLQuery.Should().Contain("{ status: { eq: $status } }").And.Contain("{ brandId: { eq: $brandId } }")
            .And.Contain("where: { and: [");
        request.GraphQLVariables["brandId"]!.GetValue<long>().Should().Be(3);
        request.GraphQLVariables["status"]!.GetValue<int>().Should().Be(2);
    }

    [Fact]
    public async Task CampaignsList_ShouldNotFilterByBrand_WhenBrandIdIsNotInformed()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaigns":{"items":[],"totalCount":0}}""")!.AsObject());

        await _sut.CampaignsList();

        var request = _h.Api.Requests.Single();
        request.GraphQLQuery.Should().NotContain("brandId: {").And.NotContain("$brandId");
        request.GraphQLVariables.ContainsKey("brandId").Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task CampaignsList_ShouldRefuseAnInvalidBrandId_WithoutCallingTheApi(long brandId)
    {
        McpHarness.ErrorCode(await _sut.CampaignsList(brandId: brandId)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public void CampaignQueries_ShouldNotReadTheLegacyLogo_ButTheBrandLogoUrl()
    {
        // Feature 015: the legacy campaign logo column is not read; logoImageUrl is the brand logo.
        var lines = GraphQLQueries.CAMPAIGN_FIELDS.Split('\n').Select(l => l.Trim()).ToList();
        lines.Should().NotContain("logoImage");
        lines.Should().Contain("logoImageUrl");
    }

    [Fact]
    public async Task CampaignGet_ShouldSortEntriesBySortOrder()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""
            {"campaignById":[{"campaignId":7,"title":"T","campaignEntries":[{"entryId":3,"sortOrder":2},{"entryId":1,"sortOrder":0},{"entryId":2,"sortOrder":1}],"prizes":[],"campaignFields":[]}]}
            """)!.AsObject());

        var result = await _sut.CampaignGet(campaignId: 7);

        McpHarness.Structured(result)["campaignEntries"]!.AsArray().Select(e => e!["entryId"]!.GetValue<int>())
            .Should().Equal(1, 2, 3);
        _h.Api.Requests.Single().GraphQLQuery.Should().Contain("campaignById(id: $id)");
    }

    [Fact]
    public async Task CampaignGet_BySlug_ShouldQueryCampaignBySlug()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaignBySlug":[{"campaignId":7,"title":"T"}]}""")!.AsObject());

        var result = await _sut.CampaignGet(slug: "sorteio-natal");

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Single().GraphQLVariables["slug"]!.GetValue<string>().Should().Be("sorteio-natal");
    }

    [Fact]
    public async Task CampaignGet_ShouldReturnNotFound_WhenTheCampaignIsOfAnotherOwner()
    {
        _h.Api.OnGraphQL(_ => new JsonObject { ["campaignById"] = new JsonArray() });

        McpHarness.ErrorCode(await _sut.CampaignGet(campaignId: 99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task CampaignGet_ShouldRequireIdOrSlug()
    {
        McpHarness.ErrorCode(await _sut.CampaignGet()).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- create

    [Fact]
    public async Task CampaignCreate_ShouldPostInsert_AsAnUnpublishedDraft()
    {
        _h.Api.OnJson("POST", "api/Campaign/insert", """{"campaignId":8,"slug":"nova"}""");

        var result = await _sut.CampaignCreate(new CampaignInput
        {
            Title = "Nova",
            BrandId = 3,
            EndTime = "2026-12-31T20:00:00-03:00",
            EntryType = 2
        });

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single(r => r.Method == "POST" && r.Path == "api/Campaign/insert").BodyObject;
        body["title"]!.GetValue<string>().Should().Be("Nova");
        body["campaignId"]!.GetValue<long>().Should().Be(0);
        body["isPublished"]!.GetValue<bool>().Should().BeFalse();
        body["entryType"]!.GetValue<string>().Should().Be("2");
        body["endTime"]!.GetValue<string>().Should().Be("2026-12-31T23:00:00");
        body["userId"]!.GetValue<long>().Should().Be(0);
        body["brandId"]!.GetValue<long>().Should().Be(3);
    }

    [Fact]
    public async Task CampaignCreate_ShouldRequireTitle()
    {
        McpHarness.ErrorCode(await _sut.CampaignCreate(new CampaignInput { Description = "x" })).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task CampaignCreate_ShouldForwardTheApiValidationError()
    {
        _h.Api.On("POST", "api/Campaign/insert", HttpStatusCode.BadRequest, """{"sucesso":false,"code":"SLUG_TAKEN","mensagem":"Slug em uso"}""");

        var result = await _sut.CampaignCreate(new CampaignInput { Title = "x", Slug = "dup", BrandId = 3 });

        McpHarness.ErrorCode(result).Should().Be("SLUG_TAKEN");
        McpHarness.Text(result).Should().Be("SLUG_TAKEN: Slug em uso");
        McpHarness.Structured(result)["mensagem"]!.GetValue<string>().Should().Be("Slug em uso");
    }

    private const string EMAIL_NOT_CONFIRMED_BODY =
        """{"sucesso":false,"mensagem":"Confirme seu e-mail para criar campanhas.","erros":[],"code":"EMAIL_NOT_CONFIRMED"}""";

    [Fact]
    public async Task CampaignCreate_ShouldForwardEmailNotConfirmed_WhenTheApiAnswers403()
    {
        _h.Api.On("POST", "api/Campaign/insert", HttpStatusCode.Forbidden, EMAIL_NOT_CONFIRMED_BODY);

        var result = await _sut.CampaignCreate(new CampaignInput { Title = "Nova", BrandId = 3 });

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().Be("EMAIL_NOT_CONFIRMED");
        McpHarness.Text(result).Should().Be("EMAIL_NOT_CONFIRMED: Confirme seu e-mail para criar campanhas.");
        McpHarness.Structured(result)["mensagem"]!.GetValue<string>().Should().Be("Confirme seu e-mail para criar campanhas.");
    }

    // ---------------------------------------------------------------- update (patch)

    [Fact]
    public async Task CampaignUpdate_ShouldReadTheCampaign_AndSendItWholeWithOnlyThePatchedFieldsChanged()
    {
        GivenCurrentCampaign();
        GivenUpdateEchoes();

        var result = await _sut.CampaignUpdate(7, new CampaignInput { Title = "Natal 2026", EndTime = "2026-12-31T20:00:00-03:00" });

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Select(r => $"{r.Method} {r.Path}").Should().Equal("GET api/Campaign/get/7", "POST api/Campaign/update");
        var body = _h.Api.Requests[1].BodyObject;
        body["campaignId"]!.GetValue<long>().Should().Be(7);
        body["title"]!.GetValue<string>().Should().Be("Natal 2026");
        body["endTime"]!.GetValue<string>().Should().Be("2026-12-31T23:00:00");
        // Kept from the current record (hidden by GraphQL, so only the REST read has them).
        body["password"]!.GetValue<string>().Should().Be("segredo123");
        body["geoCountries"]!.GetValue<string>().Should().Be("BR,PT");
        body["welcomeEmailSubject"]!.GetValue<string>().Should().Be("Bem-vindo!");
        body["welcomeEmailBody"]!.GetValue<string>().Should().Be("<p>Olá</p>");
        body["welcomeEmailEnabled"]!.GetValue<bool>().Should().BeTrue();
        body["description"]!.GetValue<string>().Should().Be("desc");
        body["startTime"]!.GetValue<string>().Should().Be("2026-12-01T03:00:00");
        body["winnerCount"]!.GetValue<int>().Should().Be(3);
        body["bgImageMode"]!.GetValue<int>().Should().Be(2);
        body["entryType"]!.GetValue<string>().Should().Be("1");
        // Read-only URLs are never sent back; the owner comes from the token, not the body.
        // Feature 015: the logo comes from the brand, so the legacy logoImage is never sent either.
        body.ContainsKey("logoImage").Should().BeFalse();
        body.ContainsKey("logoImageUrl").Should().BeFalse();
        body.ContainsKey("topImageUrl").Should().BeFalse();
        body.ContainsKey("bgImageUrl").Should().BeFalse();
        body["userId"]!.GetValue<long>().Should().Be(0);
    }

    [Fact]
    public async Task CampaignUpdate_ShouldClearTheDate_WhenAnEmptyStringIsSent()
    {
        GivenCurrentCampaign();
        GivenUpdateEchoes();

        await _sut.CampaignUpdate(7, new CampaignInput { EndTime = "" });

        var body = _h.Api.Requests[1].BodyObject;
        body.ContainsKey("endTime").Should().BeTrue();
        body["endTime"].Should().BeNull();
    }

    [Fact]
    public async Task CampaignUpdate_ShouldForceEmailRequired_WhenEmailVerificationIsRequired()
    {
        GivenCurrentCampaign();
        GivenUpdateEchoes();

        await _sut.CampaignUpdate(7, new CampaignInput { RequireEmailVerification = true, EmailRequired = false });

        _h.Api.Requests[1].BodyObject["emailRequired"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task CampaignUpdate_ShouldRefuseAnEmptyPatch_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.CampaignUpdate(7, new CampaignInput())).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task CampaignUpdate_ShouldRefuseAnInvalidDate_WithoutSaving()
    {
        GivenCurrentCampaign();

        McpHarness.ErrorCode(await _sut.CampaignUpdate(7, new CampaignInput { EndTime = "amanhã" })).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().NotContain(r => r.Method == "POST");
    }

    [Fact]
    public async Task CampaignUpdate_ShouldReturnNotFound_AndNotSave_WhenTheCampaignIsOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Campaign/get/99", HttpStatusCode.NotFound, """{"sucesso":false,"mensagem":"Campanha não encontrada"}""");

        var result = await _sut.CampaignUpdate(99, new CampaignInput { Title = "x" });

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task CampaignUpdate_ShouldRefuseNonPositiveIds()
    {
        McpHarness.ErrorCode(await _sut.CampaignUpdate(0, new CampaignInput { Title = "x" })).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- publish

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CampaignSetPublished_ShouldSendTheWholeCampaign_WithIsPublishedChanged(bool published)
    {
        GivenCurrentCampaign();
        GivenUpdateEchoes();

        var result = await _sut.CampaignSetPublished(7, published);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Select(r => $"{r.Method} {r.Path}").Should().Equal("GET api/Campaign/get/7", "POST api/Campaign/update");
        var body = _h.Api.Requests[1].BodyObject;
        body["isPublished"]!.GetValue<bool>().Should().Be(published);
        body["password"]!.GetValue<string>().Should().Be("segredo123");
        body["geoCountries"]!.GetValue<string>().Should().Be("BR,PT");
        body["welcomeEmailSubject"]!.GetValue<string>().Should().Be("Bem-vindo!");
        body["welcomeEmailBody"]!.GetValue<string>().Should().Be("<p>Olá</p>");
        body["title"]!.GetValue<string>().Should().Be("Sorteio de Natal");
    }

    [Fact]
    public async Task CampaignSetPublished_ShouldForwardTheApiRefusal_WhenThereIsNoEntryMethod()
    {
        GivenCurrentCampaign();
        _h.Api.On("POST", "api/Campaign/update", HttpStatusCode.BadRequest,
            """{"sucesso":false,"code":"NO_ENTRY_METHODS","mensagem":"Adicione ao menos um método de pontuar antes de publicar."}""");

        var result = await _sut.CampaignSetPublished(7, true);

        McpHarness.ErrorCode(result).Should().Be("NO_ENTRY_METHODS");
        McpHarness.Text(result).Should().Contain("método de pontuar");
    }

    // ---------------------------------------------------------------- duplicate / delete

    [Fact]
    public async Task CampaignDuplicate_ShouldPostDuplicate()
    {
        _h.Api.OnJson("POST", "api/Campaign/duplicate/7", """{"campaignId":8,"slug":"copia"}""");

        var result = await _sut.CampaignDuplicate(7);

        McpHarness.Structured(result)["campaignId"]!.GetValue<int>().Should().Be(8);
    }

    [Fact]
    public async Task CampaignDuplicate_ShouldForwardEmailNotConfirmed_WhenTheApiAnswers403()
    {
        _h.Api.On("POST", "api/Campaign/duplicate/7", HttpStatusCode.Forbidden, EMAIL_NOT_CONFIRMED_BODY);

        var result = await _sut.CampaignDuplicate(7);

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().Be("EMAIL_NOT_CONFIRMED");
        McpHarness.Text(result).Should().Be("EMAIL_NOT_CONFIRMED: Confirme seu e-mail para criar campanhas.");
    }

    [Theory]
    [InlineData("campaign_create")]
    [InlineData("campaign_duplicate")]
    public void CreationTools_ShouldMentionEmailNotConfirmedInTheDescription(string toolName)
    {
        var method = typeof(CampaignTools).GetMethods()
            .Single(m => m.GetCustomAttributes(typeof(ModelContextProtocol.Server.McpServerToolAttribute), false)
                .Cast<ModelContextProtocol.Server.McpServerToolAttribute>().Any(a => a.Name == toolName));
        var description = method.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false)
            .Cast<System.ComponentModel.DescriptionAttribute>().Single().Description;

        description.Should().Contain("EMAIL_NOT_CONFIRMED").And.Contain("confirmed account e-mail");
    }

    [Fact]
    public async Task CampaignDelete_ShouldSendDelete()
    {
        _h.Api.OnJson("DELETE", "api/Campaign/delete/7", """{"sucesso":true,"mensagem":"ok"}""");

        McpHarness.ShouldSucceed(await _sut.CampaignDelete(7));
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "DELETE" && r.Path == "api/Campaign/delete/7");
    }

    [Fact]
    public async Task CampaignDelete_ShouldReturnNotFound_WhenTheApiAnswers404()
    {
        _h.Api.On("DELETE", "api/Campaign/delete/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.CampaignDelete(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task CampaignEnd_ShouldPostEnd()
    {
        _h.Api.OnJson("POST", "api/Campaign/end/7", """{"campaignId":7,"status":3,"isPublished":true}""");

        var result = await _sut.CampaignEnd(7);

        McpHarness.Structured(result)["status"]!.GetValue<int>().Should().Be(3);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "POST" && r.Path == "api/Campaign/end/7");
    }

    [Fact]
    public async Task CampaignEnd_ShouldForwardCampaignArchived_WhenTheApiAnswers409()
    {
        _h.Api.On("POST", "api/Campaign/end/7", HttpStatusCode.Conflict,
            """{"sucesso":false,"mensagem":"A campanha está arquivada e não pode ser encerrada.","code":"CAMPAIGN_ARCHIVED"}""");

        var result = await _sut.CampaignEnd(7);

        result.IsError.Should().BeTrue();
        McpHarness.ErrorCode(result).Should().Be("CAMPAIGN_ARCHIVED");
    }

    [Fact]
    public async Task CampaignEnd_ShouldReturnNotFound_WhenTheApiAnswers404()
    {
        _h.Api.On("POST", "api/Campaign/end/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _sut.CampaignEnd(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task AnyTool_ShouldHideServerErrors()
    {
        _h.Api.On("DELETE", "api/Campaign/delete/7", HttpStatusCode.InternalServerError, """{"mensagem":"NullReferenceException at Viralt.Domain"}""");

        var result = await _sut.CampaignDelete(7);

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.UPSTREAM_ERROR);
        McpHarness.Text(result).Should().NotContain("NullReference");
    }
}
