using System.Net;
using System.Reflection;
using System.Text.Json.Nodes;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T033 — registration field, prize and image tools: bodies, patches (<c>field_update</c> through
/// GraphQL, <c>prize_update</c> through <c>GET api/Prize/get/{id}</c> keeping <c>couponCode</c>) and the
/// base64 upload (data URL, &gt; 5 MB → <c>FILE_TOO_LARGE</c>, invalid → <c>INVALID_ARGUMENT</c>).
/// </summary>
public class FieldPrizeImageToolsTests
{
    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3 };

    private readonly McpHarness _h = new();

    private static HttpResponseMessage Echo(RecordedRequest r) => FakeViraltApi.Json(HttpStatusCode.OK, r.BodyText);

    // ---------------------------------------------------------------- fields

    [Fact]
    public async Task FieldCreate_ShouldPostInsert()
    {
        _h.Api.On("POST", "api/CampaignField/insert", Echo);

        var result = await _h.Tool<FieldTools>().FieldCreate(5, " Cidade ", 1, required: true);

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Single().BodyObject;
        body["fieldId"]!.GetValue<long>().Should().Be(0);
        body["campaignId"]!.GetValue<long>().Should().Be(5);
        body["title"]!.GetValue<string>().Should().Be("Cidade");
        body["fieldType"]!.GetValue<int>().Should().Be(1);
        body["required"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task FieldUpdate_ShouldReadTheFieldThroughGraphQL_AndPostTheWholeField()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""
            {"campaignById":[{"campaignId":5,"campaignFields":[{"fieldId":3,"campaignId":5,"fieldType":2,"title":"Cidade","required":false}]}]}
            """)!.AsObject());
        _h.Api.On("POST", "api/CampaignField/update", Echo);

        var result = await _h.Tool<FieldTools>().FieldUpdate(5, 3, required: true);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests[0].GraphQLVariables["id"]!.GetValue<long>().Should().Be(5);
        var body = _h.Api.Requests[1].BodyObject;
        body["fieldId"]!.GetValue<long>().Should().Be(3);
        body["title"]!.GetValue<string>().Should().Be("Cidade");
        body["fieldType"]!.GetValue<int>().Should().Be(2);
        body["required"]!.GetValue<bool>().Should().BeTrue();
    }

    [Fact]
    public async Task FieldUpdate_ShouldReturnNotFound_ForACampaignOfAnotherOwnerOrAMissingField()
    {
        _h.Api.OnGraphQL(r => r.GraphQLVariables["id"]!.GetValue<long>() == 99
            ? new JsonObject { ["campaignById"] = new JsonArray() }
            : JsonNode.Parse("""{"campaignById":[{"campaignId":5,"campaignFields":[]}]}""")!.AsObject());
        var tools = _h.Tool<FieldTools>();

        McpHarness.ErrorCode(await tools.FieldUpdate(99, 3, title: "x")).Should().Be(ApiErrorCodes.NOT_FOUND);
        McpHarness.ErrorCode(await tools.FieldUpdate(5, 3, title: "x")).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Should().NotContain(r => r.Path == "api/CampaignField/update");
    }

    [Fact]
    public async Task FieldUpdate_ShouldRefuseAnEmptyPatch()
    {
        McpHarness.ErrorCode(await _h.Tool<FieldTools>().FieldUpdate(5, 3)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task FieldDelete_ShouldSendDelete()
    {
        _h.Api.OnJson("DELETE", "api/CampaignField/delete/3", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _h.Tool<FieldTools>().FieldDelete(3));
    }

    // ---------------------------------------------------------------- prizes

    [Fact]
    public async Task PrizesList_ShouldQueryPrizesByCampaign_AndPage()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""
            {"campaignById":[{"campaignId":5}],"prizesByCampaign":[{"prizeId":1},{"prizeId":2},{"prizeId":3}]}
            """)!.AsObject());

        var page = McpHarness.Structured(await _h.Tool<PrizeTools>().PrizesList(5, take: 2));

        page["items"]!.AsArray().Should().HaveCount(2);
        page["nextSkip"]!.GetValue<int>().Should().Be(2);
        _h.Api.Requests.Single().GraphQLQuery.Should().Contain("prizesByCampaign").And.NotContain("couponCode");
    }

    [Fact]
    public async Task PrizesList_ShouldReturnNotFound_WhenTheCampaignIsOfAnotherOwner()
    {
        _h.Api.OnGraphQL(_ => JsonNode.Parse("""{"campaignById":[],"prizesByCampaign":[]}""")!.AsObject());

        McpHarness.ErrorCode(await _h.Tool<PrizeTools>().PrizesList(99)).Should().Be(ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task PrizeCreate_ShouldPostInsert_WithPrizeTypeAsString()
    {
        _h.Api.On("POST", "api/Prize/insert", Echo);

        await _h.Tool<PrizeTools>().PrizeCreate(5, "Fone JBL", quantity: 2, prizeType: 2, couponCode: "CUPOM10", image: "campaigns/42/p.png");

        var body = _h.Api.Requests.Single().BodyObject;
        body["campaignId"]!.GetValue<long>().Should().Be(5);
        body["title"]!.GetValue<string>().Should().Be("Fone JBL");
        body["quantity"]!.GetValue<int>().Should().Be(2);
        body["prizeType"]!.GetValue<string>().Should().Be("2");
        body["couponCode"]!.GetValue<string>().Should().Be("CUPOM10");
        body["image"]!.GetValue<string>().Should().Be("campaigns/42/p.png");
    }

    [Fact]
    public async Task PrizeUpdate_ShouldReadThePrize_AndKeepTheCouponCode()
    {
        _h.Api.OnJson("GET", "api/Prize/get/3", """
            {"prizeId":3,"campaignId":5,"title":"Fone","description":"d","image":"campaigns/42/p.png","imageUrl":"https://cdn/p.png",
             "quantity":1,"prizeType":"2","couponCode":"CUPOM10","sortOrder":0,"minEntriesRequired":0}
            """);
        _h.Api.On("POST", "api/Prize/update", Echo);

        var result = await _h.Tool<PrizeTools>().PrizeUpdate(3, title: "Fone JBL");

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Select(r => $"{r.Method} {r.Path}").Should().Equal("GET api/Prize/get/3", "POST api/Prize/update");
        var body = _h.Api.Requests[1].BodyObject;
        body["prizeId"]!.GetValue<long>().Should().Be(3);
        body["campaignId"]!.GetValue<long>().Should().Be(5);
        body["title"]!.GetValue<string>().Should().Be("Fone JBL");
        body["prizeType"]!.GetValue<string>().Should().Be("2");
        body["couponCode"]!.GetValue<string>().Should().Be("CUPOM10");
        body["image"]!.GetValue<string>().Should().Be("campaigns/42/p.png");
        body.ContainsKey("imageUrl").Should().BeFalse();
    }

    // BUG (reported to dotnet-developer): PrizeTools.PrizeUpdate stores the patched prizeType as a CLR int
    // JsonValue; JsonPatch.NumberToString only reads string/long/double (TryGetValue<long> is false for an
    // int-backed JsonValue), so the fallback "0" is sent and any prizeType change becomes "physical".
    [Fact]
    public async Task PrizeUpdate_ShouldSendTheNewPrizeType_AsString()
    {
        _h.Api.OnJson("GET", "api/Prize/get/3", """{"prizeId":3,"campaignId":5,"title":"Fone","quantity":1,"prizeType":"2","couponCode":"C"}""");
        _h.Api.On("POST", "api/Prize/update", Echo);

        await _h.Tool<PrizeTools>().PrizeUpdate(3, prizeType: 1);

        _h.Api.Requests[1].BodyObject["prizeType"]!.GetValue<string>().Should().Be("1");
    }

    [Fact]
    public void PrizeUpdate_ShouldNotAskForCampaignId()
    {
        typeof(PrizeTools).GetMethod(nameof(PrizeTools.PrizeUpdate))!.GetParameters()
            .Select(p => p.Name).Should().NotContain("campaignId");
    }

    [Fact]
    public async Task PrizeUpdate_ShouldReturnNotFound_ForAPrizeOfAnotherOwner()
    {
        _h.Api.On("GET", "api/Prize/get/99", HttpStatusCode.NotFound, null);

        McpHarness.ErrorCode(await _h.Tool<PrizeTools>().PrizeUpdate(99, title: "x")).Should().Be(ApiErrorCodes.NOT_FOUND);
        _h.Api.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task PrizeUpdate_ShouldRefuseAnEmptyPatch()
    {
        McpHarness.ErrorCode(await _h.Tool<PrizeTools>().PrizeUpdate(3)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task PrizeDelete_ShouldSendDelete()
    {
        _h.Api.OnJson("DELETE", "api/Prize/delete/3", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _h.Tool<PrizeTools>().PrizeDelete(3));
    }

    // ---------------------------------------------------------------- image upload

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImageUpload_ShouldPostMultipart_FromBase64OrDataUrl(bool dataUrl)
    {
        _h.Api.OnJson("POST", "api/Image/campaign", """{"sucesso":true,"key":"campaigns/42/abc.png","url":"https://cdn/abc.png"}""");
        var base64 = Convert.ToBase64String(Png);

        var result = await _h.Tool<ImageTools>().ImageUploadCampaign("C:\\fotos\\capa.PNG", dataUrl ? "data:image/png;base64," + base64 : base64);

        McpHarness.ShouldSucceed(result);
        McpHarness.Structured(result)["key"]!.GetValue<string>().Should().Be("campaigns/42/abc.png");
        var request = _h.Api.Requests.Single();
        request.Method.Should().Be("POST");
        request.Path.Should().Be("api/Image/campaign");
        request.ContentType.Should().Be("multipart/form-data");
        var part = request.Parts.Should().ContainSingle().Subject;
        part.Name.Should().Be("file");
        part.FileName.Should().Be("capa.PNG");
        part.ContentType.Should().Be("image/png");
        part.Content.Should().Equal(Png);
    }

    [Fact]
    public async Task ImageUpload_ShouldRefuseFilesAbove5MB_WithoutCallingTheApi()
    {
        var big = Convert.ToBase64String(new byte[ImageTools.MAX_IMAGE_BYTES + 1]);

        var result = await _h.Tool<ImageTools>().ImageUploadCampaign("big.png", big);

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.FILE_TOO_LARGE);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ImageUpload_ShouldAcceptExactly5MB()
    {
        _h.Api.OnJson("POST", "api/Image/campaign", """{"key":"k","url":"u"}""");

        var result = await _h.Tool<ImageTools>().ImageUploadCampaign("max.png", Convert.ToBase64String(new byte[ImageTools.MAX_IMAGE_BYTES]));

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Single().Parts.Single().Content.Should().HaveCount(ImageTools.MAX_IMAGE_BYTES);
    }

    [Theory]
    [InlineData("isto não é base64!!")]
    [InlineData("data:image/png;base64,@@@@")]
    [InlineData("")]
    public async Task ImageUpload_ShouldRefuseInvalidContent(string content)
    {
        var result = await _h.Tool<ImageTools>().ImageUploadCampaign("a.png", content);

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Fact]
    public async Task ImageUpload_ShouldForwardTheApiRefusal()
    {
        _h.Api.On("POST", "api/Image/campaign", HttpStatusCode.BadRequest, """{"sucesso":false,"mensagem":"Formato não suportado"}""");

        var result = await _h.Tool<ImageTools>().ImageUploadCampaign("a.svg", Convert.ToBase64String(Png));

        McpHarness.ErrorCode(result).Should().Be(ApiErrorCodes.VALIDATION_ERROR);
        McpHarness.Text(result).Should().Contain("Formato não suportado");
        _h.Api.Requests.Single().Parts.Single().ContentType.Should().Be("application/octet-stream");
    }
}
