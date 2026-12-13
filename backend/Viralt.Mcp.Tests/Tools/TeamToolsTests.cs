using System.ComponentModel;
using System.Net;
using System.Reflection;
using ModelContextProtocol.Server;
using Viralt.Mcp.Api;
using Viralt.Mcp.Tests.Helpers;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Tests.Tools;

/// <summary>
/// T017 / T009 (feature 016, specs/016-teams/contracts/mcp-tools.md) — the 7 team tools of US1: route, method
/// and body sent to the API, annotations, url of a link only in the creation answer, argument checks without
/// calling the API, API codes forwarded (PLAN_LIMIT_REACHED, ALREADY_MEMBER, MEMBER_NOT_FOUND, …), the route map (accept
/// stays excluded) and <c>EMAIL_NOT_CONFIRMED</c> forwarded from REST and from the admin GraphQL.
/// </summary>
public class TeamToolsTests
{
    private readonly McpHarness _h = new();
    private readonly TeamTools _sut;

    public TeamToolsTests()
    {
        _sut = _h.Tool<TeamTools>();
    }

    private static McpServerToolAttribute Attribute(string name) => ToolAnnotationsTests.Attributes()[name];

    private static string DescriptionOf(string toolName) =>
        typeof(TeamTools).GetMethods()
            .Single(m => m.GetCustomAttribute<McpServerToolAttribute>()?.Name == toolName)
            .GetCustomAttribute<DescriptionAttribute>()!.Description;

    // ---------------------------------------------------------------- annotations / route map

    [Theory]
    [InlineData("team_get")]
    [InlineData("team_memberships_list")]
    public void ReadTools_ShouldBeReadOnlyIdempotentAndClosedWorld(string name)
    {
        var attribute = Attribute(name);

        attribute.ReadOnly.Should().BeTrue();
        attribute.Idempotent.Should().BeTrue();
        attribute.OpenWorld.Should().BeFalse();
    }

    [Theory]
    [InlineData("team_invite_revoke")]
    [InlineData("team_member_remove")]
    [InlineData("team_leave")]
    public void DestructiveTools_ShouldBeMarked_AndAskForConfirmation(string name)
    {
        var attribute = Attribute(name);

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeTrue();
        DescriptionOf(name).Should().Contain("DESTRUCTIVE").And.Contain("confirm");
    }

    [Theory]
    [InlineData("team_invite_email", true)]
    [InlineData("team_invite_link_create", false)]
    public void InviteTools_ShouldBeNonIdempotentWrites(string name, bool openWorld)
    {
        var attribute = Attribute(name);

        attribute.ReadOnly.Should().BeFalse();
        attribute.Destructive.Should().BeFalse();
        attribute.Idempotent.Should().BeFalse();
        attribute.OpenWorld.Should().Be(openWorld);
    }

    [Fact]
    public void Descriptions_ShouldNameTheErrorCodes()
    {
        DescriptionOf("team_invite_email").Should()
            .Contain("INVALID_EMAIL").And.Contain("CANNOT_INVITE_SELF").And.Contain("ALREADY_MEMBER")
            .And.Contain("PLAN_LIMIT_REACHED").And.Contain("TEAM_INVITE_LIMIT");
        DescriptionOf("team_invite_link_create").Should().Contain("INVALID_INVITE_LINK").And.Contain("PLAN_LIMIT_REACHED").And.Contain("ONLY now");
        DescriptionOf("team_invite_revoke").Should().Contain("INVITE_NOT_FOUND");
        DescriptionOf("team_member_remove").Should().Contain("MEMBER_NOT_FOUND");
        DescriptionOf("team_leave").Should().Contain("MEMBER_NOT_FOUND");
    }

    [Theory]
    [InlineData("team_get", "GET", "api/Team")]
    [InlineData("team_memberships_list", "GET", "api/Team/memberships")]
    [InlineData("team_invite_email", "POST", "api/Team/invite-email")]
    [InlineData("team_invite_link_create", "POST", "api/Team/invite-link")]
    [InlineData("team_invite_revoke", "DELETE", "api/Team/invite/{inviteId}")]
    [InlineData("team_member_remove", "DELETE", "api/Team/member/{memberUserId}")]
    [InlineData("team_leave", "POST", "api/Team/leave/{ownerUserId}")]
    public void ToolRouteMap_ShouldMapTheTeamToolToItsRoute(string tool, string method, string route)
    {
        ToolRouteMap.Tools.Should().ContainKey(tool);
        ToolRouteMap.Tools[tool].Should().Contain(r => r.HttpMethod == method && r.Target == route);
    }

    [Fact]
    public void ToolRouteMap_ShouldExcludeTheInviteAcceptance()
    {
        ToolRouteMap.IsExcluded("POST", "api/TeamInvite/accept").Should().BeTrue();
        ToolRouteMap.Tools.Keys.Should().NotContain(k => k.Contains("accept"));
    }

    // ---------------------------------------------------------------- reads

    [Fact]
    public async Task TeamGet_ShouldGetTheTeam_AndSummarize()
    {
        _h.Api.OnJson("GET", "api/Team", """
            {"sucesso":true,"members":[{"userId":2,"name":"Ana","email":"ana@example.com","writeBrandIds":[10]}],
             "invites":[{"inviteId":5,"kind":"link","status":"pending"},{"inviteId":6,"kind":"email","status":"pending"}],
             "brands":[{"brandId":10,"name":"A"}],"maxMembers":20,"count":1}
            """);

        var result = await _sut.TeamGet();

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "GET" && r.Path == "api/Team");
        var team = McpHarness.Structured(result);
        team["members"]!.AsArray().Should().HaveCount(1);
        team["members"]![0]!["writeBrandIds"]![0]!.GetValue<long>().Should().Be(10);
        McpHarness.Text(result).Should().Contain("1 members of 20").And.Contain("2 pending");
    }

    [Fact]
    public async Task TeamGet_ShouldSayUnlimited_AndWarnWhenThePlanHasNoTeam()
    {
        _h.Api.OnJson("GET", "api/Team", """
            {"sucesso":true,"members":[{"userId":2,"name":"Ana"}],"invites":[],"brands":[],"maxMembers":null,"count":1,"teamIncluded":false}
            """);

        var result = await _sut.TeamGet();

        McpHarness.ShouldSucceed(result);
        McpHarness.Structured(result)["teamIncluded"]!.GetValue<bool>().Should().BeFalse();
        McpHarness.Text(result).Should().StartWith("1 members, 0 pending").And.NotContain("members of")
            .And.Contain("does not include a team");
    }

    [Fact]
    public async Task TeamInviteEmail_ShouldForwardPlanLimitReached_WithTheRequiredPlan()
    {
        _h.Api.On("POST", "api/Team/invite-email", HttpStatusCode.Forbidden,
            """{"sucesso":false,"mensagem":"O plano Gratuito não inclui time.","erros":[],"code":"PLAN_LIMIT_REACHED","limit":"team","current":null,"max":0,"requiredPlan":"basic"}""");

        var result = await _sut.TeamInviteEmail("ana@example.com");

        McpHarness.ErrorCode(result).Should().Be("PLAN_LIMIT_REACHED");
        McpHarness.Text(result).Should().StartWith("PLAN_LIMIT_REACHED: O plano Gratuito não inclui time.")
            .And.Contain("limit: team").And.Contain("requiredPlan: basic");
    }

    [Fact]
    public async Task TeamMembershipsList_ShouldReturnOnlyTheTeams()
    {
        _h.Api.OnJson("GET", "api/Team/memberships", """
            {"sucesso":true,"teams":[{"ownerUserId":1,"ownerName":"Dona","writeBrandIds":[]}]}
            """);

        var result = await _sut.TeamMembershipsList();

        McpHarness.ShouldSucceed(result);
        var page = McpHarness.Structured(result);
        page["teams"]!.AsArray().Should().HaveCount(1);
        page.ContainsKey("sucesso").Should().BeFalse();
        McpHarness.Text(result).Should().Contain("1 teams");
    }

    // ---------------------------------------------------------------- invites

    [Fact]
    public async Task TeamInviteEmail_ShouldPostTheTrimmedEmail()
    {
        _h.Api.OnJson("POST", "api/Team/invite-email", """
            {"sucesso":true,"invite":{"inviteId":7,"kind":"email","email":"ana@example.com","status":"pending"},"emailSent":true}
            """);

        var result = await _sut.TeamInviteEmail("  ana@example.com ");

        McpHarness.ShouldSucceed(result);
        var request = _h.Api.Requests.Should().ContainSingle(r => r.Method == "POST" && r.Path == "api/Team/invite-email").Subject;
        request.BodyObject["email"]!.GetValue<string>().Should().Be("ana@example.com");
        McpHarness.Structured(result)["inviteId"]!.GetValue<long>().Should().Be(7);
        McpHarness.Text(result).Should().Be("Invite sent to ana@example.com.");
    }

    [Fact]
    public async Task TeamInviteEmail_ShouldSayWhenTheEmailWasNotSent()
    {
        _h.Api.OnJson("POST", "api/Team/invite-email", """
            {"sucesso":true,"invite":{"inviteId":7},"emailSent":false}
            """);

        McpHarness.Text(await _sut.TeamInviteEmail("ana@example.com")).Should().Contain("could not be sent");
    }

    [Fact]
    public async Task TeamInviteEmail_ShouldRefuseBlankEmail_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.TeamInviteEmail("  ")).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, "TEAM_INVITE_LIMIT")]
    [InlineData(HttpStatusCode.BadRequest, "CANNOT_INVITE_SELF")]
    [InlineData(HttpStatusCode.Conflict, "ALREADY_MEMBER")]
    [InlineData(HttpStatusCode.Forbidden, "EMAIL_NOT_CONFIRMED")]
    public async Task TeamInviteEmail_ShouldForwardTheApiCode(HttpStatusCode status, string code)
    {
        _h.Api.On("POST", "api/Team/invite-email", status,
            $$"""{"sucesso":false,"mensagem":"Recusado.","erros":[],"code":"{{code}}"}""");

        var result = await _sut.TeamInviteEmail("ana@example.com");

        McpHarness.ErrorCode(result).Should().Be(code);
        McpHarness.Text(result).Should().Be($"{code}: Recusado.");
    }

    [Fact]
    public async Task TeamInviteLinkCreate_ShouldPostTheOptions_AndReturnTheUrl()
    {
        _h.Api.OnJson("POST", "api/Team/invite-link", """
            {"sucesso":true,"invite":{"inviteId":8,"kind":"link","maxUses":3},"url":"https://viralt.site/invite/vrt_inv_abc"}
            """);

        var result = await _sut.TeamInviteLinkCreate(expiresInDays: 3, maxUses: 3);

        McpHarness.ShouldSucceed(result);
        var body = _h.Api.Requests.Should().ContainSingle(r => r.Method == "POST" && r.Path == "api/Team/invite-link").Subject.BodyObject;
        body["expiresInDays"]!.GetValue<int>().Should().Be(3);
        body["maxUses"]!.GetValue<int>().Should().Be(3);
        var page = McpHarness.Structured(result);
        page["url"]!.GetValue<string>().Should().Be("https://viralt.site/invite/vrt_inv_abc");
        page["invite"]!["inviteId"]!.GetValue<long>().Should().Be(8);
        McpHarness.Text(result).Should().Contain("shown only now").And.Contain("vrt_inv_abc");
    }

    [Fact]
    public async Task TeamInviteLinkCreate_ShouldSendNulls_WhenOptionsAreOmitted()
    {
        _h.Api.OnJson("POST", "api/Team/invite-link", """{"sucesso":true,"invite":{"inviteId":8},"url":"u"}""");

        await _sut.TeamInviteLinkCreate();

        var body = _h.Api.Requests.Single().BodyObject;
        body["expiresInDays"].Should().BeNull();
        body["maxUses"].Should().BeNull();
    }

    [Fact]
    public async Task TeamInviteLinkCreate_ShouldForwardInvalidInviteLink()
    {
        _h.Api.On("POST", "api/Team/invite-link", HttpStatusCode.BadRequest,
            """{"sucesso":false,"mensagem":"A validade do link deve ser de 1 a 30 dias.","erros":[],"code":"INVALID_INVITE_LINK"}""");

        McpHarness.ErrorCode(await _sut.TeamInviteLinkCreate(expiresInDays: 90)).Should().Be("INVALID_INVITE_LINK");
    }

    // ---------------------------------------------------------------- destructive

    [Fact]
    public async Task TeamInviteRevoke_ShouldDeleteTheInvite()
    {
        _h.Api.OnJson("DELETE", "api/Team/invite/5", """{"sucesso":true,"mensagem":"Convite revogado."}""");

        var result = await _sut.TeamInviteRevoke(5);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "DELETE" && r.Path == "api/Team/invite/5");
        McpHarness.Text(result).Should().Be("Invite 5 revoked.");
    }

    [Fact]
    public async Task TeamInviteRevoke_ShouldForwardInviteNotFound()
    {
        _h.Api.On("DELETE", "api/Team/invite/5", HttpStatusCode.NotFound,
            """{"sucesso":false,"mensagem":"Convite não encontrado","erros":[],"code":"INVITE_NOT_FOUND"}""");

        McpHarness.ErrorCode(await _sut.TeamInviteRevoke(5)).Should().BeOneOf("INVITE_NOT_FOUND", ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task TeamMemberRemove_ShouldDeleteTheMember()
    {
        _h.Api.OnJson("DELETE", "api/Team/member/2", """{"sucesso":true}""");

        McpHarness.ShouldSucceed(await _sut.TeamMemberRemove(2));
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "DELETE" && r.Path == "api/Team/member/2");
    }

    [Fact]
    public async Task TeamLeave_ShouldPostLeave()
    {
        _h.Api.OnJson("POST", "api/Team/leave/1", """{"sucesso":true,"mensagem":"Você saiu do time."}""");

        var result = await _sut.TeamLeave(1);

        McpHarness.ShouldSucceed(result);
        _h.Api.Requests.Should().ContainSingle(r => r.Method == "POST" && r.Path == "api/Team/leave/1");
        McpHarness.Text(result).Should().Contain("owner 1");
    }

    [Fact]
    public async Task TeamLeave_ShouldForwardMemberNotFound()
    {
        _h.Api.On("POST", "api/Team/leave/1", HttpStatusCode.NotFound,
            """{"sucesso":false,"mensagem":"Membro não encontrado","erros":[],"code":"MEMBER_NOT_FOUND"}""");

        McpHarness.ErrorCode(await _sut.TeamLeave(1)).Should().BeOneOf("MEMBER_NOT_FOUND", ApiErrorCodes.NOT_FOUND);
    }

    [Fact]
    public async Task IdTools_ShouldRefuseNonPositiveIds_WithoutCallingTheApi()
    {
        McpHarness.ErrorCode(await _sut.TeamInviteRevoke(0)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        McpHarness.ErrorCode(await _sut.TeamMemberRemove(-1)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        McpHarness.ErrorCode(await _sut.TeamLeave(0)).Should().Be(ApiErrorCodes.INVALID_ARGUMENT);
        _h.Api.Requests.Should().BeEmpty();
    }

    // ---------------------------------------------------------------- e-mail not confirmed (feature 016, FR-015)

    [Fact]
    public async Task TeamGet_ShouldForwardEmailNotConfirmed_WhenTheApiAnswers403()
    {
        _h.Api.On("GET", "api/Team", HttpStatusCode.Forbidden,
            """{"sucesso":false,"mensagem":"Confirme seu e-mail para continuar.","erros":[],"code":"EMAIL_NOT_CONFIRMED"}""");

        var result = await _sut.TeamGet();

        McpHarness.ErrorCode(result).Should().Be("EMAIL_NOT_CONFIRMED");
        McpHarness.Text(result).Should().Contain("Confirme seu e-mail");
    }

    [Fact]
    public async Task GraphQLTool_ShouldForwardEmailNotConfirmed_FromTheAdminGraphQL()
    {
        _h.Api.OnGraphQLRaw("""
            {"errors":[{"message":"Confirme seu e-mail para continuar.","extensions":{"code":"EMAIL_NOT_CONFIRMED"}}],"data":null}
            """);

        var result = await _h.Tool<CampaignTools>().CampaignsList();

        McpHarness.ErrorCode(result).Should().Be("EMAIL_NOT_CONFIRMED",
            "the admin GraphQL answers EMAIL_NOT_CONFIRMED and the MCP must forward it like the REST 403 (contracts/api-team.md)");
    }
}
