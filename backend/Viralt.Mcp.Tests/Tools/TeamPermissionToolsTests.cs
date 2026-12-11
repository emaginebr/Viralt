using System.Net;
using System.Text.Json.Nodes;
using FluentAssertions;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T032 (feature 016, US3, contracts/mcp-tools.md) — <c>team_member_set_permissions</c>: annotations
/// (write, idempotent, not destructive), route map <c>PUT api/Team/member/{memberUserId}/permissions</c>,
/// JSON body <c>{ writeBrandIds: [...] }</c> (distinct, empty = read only), the member returned, 404 (<c>MEMBER_NOT_FOUND</c> /
/// <c>BRAND_NOT_FOUND</c>) forwarded with the API message and invalid ids refused without calling the API.
/// </summary>
public class TeamPermissionToolsTests
{
    private const string Tool = "team_member_set_permissions";

    private readonly McpHarness _h = new();
    private readonly TeamTools _sut;

    public TeamPermissionToolsTests()
    {
        _sut = _h.Tool<TeamTools>();
    }

    [Fact]
    public void Annotations_ShouldBeAnIdempotentNonDestructiveWrite()
    {
        var attribute = ToolAnnotationsTests.Attributes()[Tool];

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeFalse();
        attribute.Idempotent.Should().BeTrue();
        attribute.OpenWorld.Should().BeFalse();
    }

    [Fact]
    public void ToolRouteMap_ShouldMapThePutRoute()
    {
        ToolRouteMap.Tools.Should().ContainKey(Tool);
        ToolRouteMap.Tools[Tool].Should().Contain(r => r.HttpMethod == "PUT" && r.Target == "api/Team/member/{memberUserId}/permissions");
    }

    [Fact]
    public async Task SetPermissions_ShouldPutTheDistinctBrandIds_AndReturnTheMember()
    {
        _h.Api.OnJson("PUT", "api/Team/member/2/permissions",
            """{"member":{"userId":2,"name":"Membro","email":"m@x.com","writeBrandIds":[10,11]}}""");

        var result = await _sut.TeamMemberSetPermissions(2, new long[] { 10, 11, 10 });

        McpHarness.ShouldSucceed(result);
        var request = _h.Api.Requests.Should().ContainSingle(r => r.Method == "PUT" && r.Path == "api/Team/member/2/permissions").Subject;
        request.BodyObject["writeBrandIds"]!.AsArray().Select(n => n!.GetValue<long>()).Should().Equal(10, 11);
        McpHarness.Structured(result)["writeBrandIds"]!.AsArray().Select(n => n!.GetValue<long>()).Should().Equal(10, 11);
        McpHarness.Text(result).Should().Contain("member 2");
    }

    [Fact]
    public async Task SetPermissions_ShouldSendAnEmptyList_WhenTheMemberBecomesReadOnly()
    {
        _h.Api.OnJson("PUT", "api/Team/member/2/permissions", """{"member":{"userId":2,"writeBrandIds":[]}}""");

        McpHarness.ShouldSucceed(await _sut.TeamMemberSetPermissions(2, null!));

        var body = _h.Api.Requests.Single().BodyObject;
        body["writeBrandIds"].Should().BeOfType<JsonArray>().Which.Should().BeEmpty();
    }

    [Theory]
    [InlineData("MEMBER_NOT_FOUND", "Membro não encontrado")]
    [InlineData("BRAND_NOT_FOUND", "Marca não encontrada")]
    public async Task SetPermissions_ShouldForwardTheApiCode(string code, string message)
    {
        _h.Api.On("PUT", "api/Team/member/2/permissions", HttpStatusCode.NotFound,
            $$"""{"sucesso":false,"mensagem":"{{message}}","erros":[],"code":"{{code}}"}""");

        // 404 → NOT_FOUND with the API message (ViraltApiClient convention), the API code is accepted too.
        var result = await _sut.TeamMemberSetPermissions(2, new long[] { 99 });

        McpHarness.ErrorCode(result).Should().BeOneOf(code, ApiErrorCodes.NOT_FOUND);
        McpHarness.Text(result).Should().Contain(message);
    }

    [Fact]
    public async Task SetPermissions_ShouldRefuseNonPositiveIds_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.TeamMemberSetPermissions(0, new long[] { 10 })).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        McpHarness.ErrorCode(await _sut.TeamMemberSetPermissions(2, new long[] { 10, -1 })).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }
}
