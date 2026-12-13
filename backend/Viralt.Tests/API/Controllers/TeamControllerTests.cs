using System.Reflection;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Viralt.API.Auth;
using Viralt.API.Controllers;
using Viralt.Application;
using Viralt.Domain.Models;
using Viralt.DTO.Billing;
using Viralt.DTO.Domain;
using Viralt.DTO.Team;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T017 (feature 016, US1, contracts/api-team.md) — HTTP answers of <see cref="TeamController"/> and
/// <see cref="TeamInviteController"/> over the real services (<see cref="TeamFixture"/>): 200 bodies, 400 / 404 /
/// 409 with <c>code</c>, the url of a link only on creation, anonymous preview, acceptance limited to the
/// interactive session, and the attributes (authorize, e-mail rate limit, allow unconfirmed e-mail).
/// </summary>
public class TeamControllerTests
{
    private const long Owner = 1;
    private const long Ana = 2;
    private const long Bruno = 3;

    private readonly TeamFixture _f = new();

    public TeamControllerTests()
    {
        _f.AddUser(Owner, "dono@example.com", "Dona Marta");
        _f.AddUser(Ana, "ana@example.com", "Ana");
        _f.AddUser(Bruno, "bruno@example.com", "Bruno");
        _f.AddBrand(10, Owner, "Marca A");
    }

    private static string Json(IActionResult result) =>
        JsonSerializer.Serialize(Assert.IsAssignableFrom<ObjectResult>(result).Value);

    private static void AssertCoded(IActionResult result, int status, string code)
    {
        var obj = Assert.IsAssignableFrom<ObjectResult>(result);
        Assert.Equal(status, obj.StatusCode);
        var body = Assert.IsAssignableFrom<CodedStatusResult>(obj.Value);
        Assert.False(body.Sucesso);
        Assert.Equal(code, body.Code);
        Assert.Contains($"\"code\":\"{code}\"", Json(result));
    }

    // ---------- attributes ----------

    [Fact]
    public void TeamController_ShouldRequireAuthentication_AndRateLimitTheEmailInvite()
    {
        Assert.NotEmpty(typeof(TeamController).GetCustomAttributes<AuthorizeAttribute>(true));
        var inviteEmail = typeof(TeamController).GetMethod(nameof(TeamController.InviteEmail))!;
        Assert.NotNull(inviteEmail.GetCustomAttribute<EmailRateLimitAttribute>(true));
        Assert.Empty(typeof(TeamController).GetMethods().Where(m => m.GetCustomAttribute<AllowUnconfirmedEmailAttribute>() != null));
        Assert.Empty(typeof(TeamController).GetMethods().Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() != null));
    }

    [Fact]
    public void TeamInviteController_PreviewShouldBeAnonymousAndRateLimited_AcceptShouldNeedAnInteractiveSession()
    {
        var preview = typeof(TeamInviteController).GetMethod(nameof(TeamInviteController.Preview))!;
        Assert.NotNull(preview.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(preview.GetCustomAttribute<AllowUnconfirmedEmailAttribute>());
        Assert.NotNull(preview.GetCustomAttribute<EnableRateLimitingAttribute>());

        var accept = typeof(TeamInviteController).GetMethod(nameof(TeamInviteController.Accept))!;
        Assert.Equal(PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY, accept.GetCustomAttribute<AuthorizeAttribute>()!.Policy);
        Assert.Null(accept.GetCustomAttribute<AllowUnconfirmedEmailAttribute>());
        Assert.Null(accept.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    // ---------- owner ----------

    [Fact]
    public void Get_ShouldAnswer200WithTheContractShape()
    {
        _f.AddMember(Owner, Ana, 10);
        _f.AddInvite(Owner, TeamInviteKind.Link);

        var result = _f.TeamController(Owner).Get();

        var body = Assert.IsType<TeamInfo>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(1, body.Count);
        var json = Json(result);
        foreach (var key in new[] { "\"members\"", "\"invites\"", "\"brands\"", "\"maxMembers\"", "\"count\"", "\"writeBrandIds\":[10]", "\"tokenPrefix\"", "\"joinedAt\"" })
            Assert.Contains(key, json);
        Assert.DoesNotContain("tokenHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InviteEmail_ShouldAnswer200WithTheInvite()
    {
        var result = await _f.TeamController(Owner).InviteEmail(new InviteEmailInput { Email = "ana@example.com" });

        var body = Assert.IsType<InviteResult>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.True(body.EmailSent);
        Assert.Equal("ana@example.com", body.Invite.Email);
        Assert.Single(_f.Sent);
    }

    [Theory]
    [InlineData("x", StatusCodes.Status400BadRequest, TeamCodes.INVALID_EMAIL)]
    [InlineData("dono@example.com", StatusCodes.Status400BadRequest, TeamCodes.CANNOT_INVITE_SELF)]
    [InlineData("ana@example.com", StatusCodes.Status409Conflict, TeamCodes.ALREADY_MEMBER)]
    public async Task InviteEmail_ShouldAnswerTheCodeOfTheRule(string email, int status, string code)
    {
        _f.AddMember(Owner, Ana);

        AssertCoded(await _f.TeamController(Owner).InviteEmail(new InviteEmailInput { Email = email }), status, code);
    }

    [Fact]
    public async Task InviteEmail_ShouldAnswer400InviteLimit_And403PlanLimit_WhenOwnerPlanHasNoTeam()
    {
        _f.Settings.MaxEmailInvitesPerDay = 1;
        var controller = _f.TeamController(Owner);
        await controller.InviteEmail(new InviteEmailInput { Email = "a1@example.com" });

        AssertCoded(await controller.InviteEmail(new InviteEmailInput { Email = "a2@example.com" }), 400, TeamCodes.TEAM_INVITE_LIMIT);

        _f.Settings.MaxEmailInvitesPerDay = 10;
        _f.Plans[Owner] = PlanCatalog.Free;
        var refused = await controller.InviteEmail(new InviteEmailInput { Email = "a3@example.com" });
        AssertCoded(refused, 403, BillingCodes.PLAN_LIMIT_REACHED);
        Assert.Equal(PlanLimitKinds.TEAM, Assert.IsType<PlanLimitResult>(((ObjectResult)refused).Value).Limit);
    }

    [Fact]
    public void InviteLink_ShouldAnswer200WithTheUrl_AndGetShouldNeverReturnIt()
    {
        var controller = _f.TeamController(Owner);

        var created = controller.InviteLink(new InviteLinkInput { ExpiresInDays = 7, MaxUses = 3 });

        var body = Assert.IsType<InviteLinkResult>(Assert.IsType<OkObjectResult>(created).Value);
        Assert.StartsWith(TeamFixture.BaseUrl + "/invite/vrt_inv_", body.Url);
        Assert.Contains("\"url\":", Json(created));
        var token = body.Url[(TeamFixture.BaseUrl + "/invite/").Length..];
        var team = Json(controller.Get());
        Assert.DoesNotContain(token, team);
        Assert.Contains(body.Invite.TokenPrefix, team);
    }

    [Fact]
    public void InviteLink_ShouldAnswer400InvalidInviteLink()
    {
        AssertCoded(_f.TeamController(Owner).InviteLink(new InviteLinkInput { ExpiresInDays = 31 }), 400, TeamCodes.INVALID_INVITE_LINK);
    }

    [Fact]
    public void RevokeInvite_ShouldAnswer200_And404ForAnotherOwner()
    {
        _f.AddInvite(Owner, TeamInviteKind.Link);
        _f.AddInvite(Bruno, TeamInviteKind.Link);

        var ok = _f.TeamController(Owner).RevokeInvite(_f.Invites[0].TeamInviteId);
        var body = Assert.IsType<StatusResult>(Assert.IsType<OkObjectResult>(ok).Value);
        Assert.Equal(TeamController.MSG_INVITE_REVOKED, body.Mensagem);

        AssertCoded(_f.TeamController(Owner).RevokeInvite(_f.Invites[1].TeamInviteId), 404, TeamCodes.INVITE_NOT_FOUND);
    }

    [Fact]
    public void RemoveMember_ShouldAnswer200_ThenNotFound()
    {
        _f.AddMember(Owner, Ana);
        var controller = _f.TeamController(Owner);

        Assert.Equal(TeamController.MSG_MEMBER_REMOVED,
            Assert.IsType<StatusResult>(Assert.IsType<OkObjectResult>(controller.RemoveMember(Ana)).Value).Mensagem);
        AssertCoded(controller.RemoveMember(Ana), 404, TeamCodes.MEMBER_NOT_FOUND);
    }

    // ---------- member ----------

    [Fact]
    public void Memberships_ShouldAnswer200WithTheTeams()
    {
        _f.AddMember(Owner, Ana, 10);

        var result = _f.TeamController(Ana).Memberships();

        var body = Assert.IsType<MembershipListResult>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(Owner, Assert.Single(body.Teams).OwnerUserId);
        Assert.Contains("\"ownerName\":\"Dona Marta\"", Json(result));
    }

    [Fact]
    public void Leave_ShouldAnswer200_ThenNotFound()
    {
        _f.AddMember(Owner, Ana);
        var controller = _f.TeamController(Ana);

        Assert.Equal(TeamController.MSG_TEAM_LEFT,
            Assert.IsType<StatusResult>(Assert.IsType<OkObjectResult>(controller.Leave(Owner)).Value).Mensagem);
        AssertCoded(controller.Leave(Owner), 404, TeamCodes.MEMBER_NOT_FOUND);
    }

    // ---------- invite (invited person) ----------

    [Fact]
    public async Task Preview_ShouldAnswer200Anonymously()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var result = await _f.TeamInviteController().Preview(token);

        var json = Json(Assert.IsType<OkObjectResult>(result));
        Assert.Contains("\"ownerName\":\"Dona Marta\"", json);
        Assert.Contains("\"kind\":\"email\"", json);
        Assert.Contains("\"emailHint\":\"a***@example.com\"", json);
        Assert.Contains("\"status\":\"pending\"", json);
    }

    [Fact]
    public async Task Preview_ShouldAnswer404InviteInvalid_ForAnUnknownToken()
    {
        AssertCoded(await _f.TeamInviteController().Preview(TeamInvite.GenerateValue()), 404, TeamCodes.INVITE_INVALID);
    }

    [Fact]
    public async Task Accept_ShouldAnswer200WithTheOwner()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Link);

        var result = await _f.TeamInviteController(Ana).Accept(new AcceptInviteInput { Token = token });

        var body = Assert.IsType<AcceptInviteResult>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(Owner, body.OwnerUserId);
        Assert.Equal("Dona Marta", body.OwnerName);
    }

    [Fact]
    public async Task Accept_ShouldAnswerTheCodesOfTheRules()
    {
        var emailToken = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");
        var link = _f.AddInvite(Owner, TeamInviteKind.Link);
        var expired = _f.AddInvite(Owner, TeamInviteKind.Link, expiresAt: _f.Now.AddDays(-1));

        AssertCoded(await _f.TeamInviteController(Ana).Accept(new AcceptInviteInput { Token = expired }), 400, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Ana).Accept(new AcceptInviteInput { Token = "lixo" }), 400, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Bruno).Accept(new AcceptInviteInput { Token = emailToken }), 400, TeamCodes.INVITE_EMAIL_MISMATCH);
        AssertCoded(await _f.TeamInviteController(Owner).Accept(new AcceptInviteInput { Token = link }), 400, TeamCodes.CANNOT_JOIN_OWN_TEAM);

        await _f.TeamInviteController(Ana).Accept(new AcceptInviteInput { Token = link });
        AssertCoded(await _f.TeamInviteController(Ana).Accept(new AcceptInviteInput { Token = link }), 409, TeamCodes.ALREADY_MEMBER);

        _f.Plans[Owner] = PlanCatalog.Free;
        AssertCoded(await _f.TeamInviteController(Bruno).Accept(new AcceptInviteInput { Token = link }), 403, BillingCodes.PLAN_LIMIT_REACHED);
    }

    // ---------- pending invites of the invited person ----------

    [Fact]
    public void TeamInviteController_PendingShouldNeedAuthentication_AcceptPendingShouldNeedAnInteractiveSession()
    {
        var pending = typeof(TeamInviteController).GetMethod(nameof(TeamInviteController.Pending))!;
        Assert.Equal("pending", pending.GetCustomAttribute<HttpGetAttribute>()!.Template);
        var authorize = pending.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorize);
        Assert.Null(authorize!.Policy); // JWT or personal access token
        Assert.Null(pending.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(pending.GetCustomAttribute<AllowUnconfirmedEmailAttribute>());

        var acceptPending = typeof(TeamInviteController).GetMethod(nameof(TeamInviteController.AcceptPending))!;
        Assert.Equal("accept-pending/{inviteId:long}", acceptPending.GetCustomAttribute<HttpPostAttribute>()!.Template);
        Assert.Equal(PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY, acceptPending.GetCustomAttribute<AuthorizeAttribute>()!.Policy);
        Assert.Null(acceptPending.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.Null(acceptPending.GetCustomAttribute<AllowUnconfirmedEmailAttribute>());
    }

    [Fact]
    public async Task Pending_ShouldAnswer200WithTheContractShape()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");
        _f.AddInvite(Owner, TeamInviteKind.Email, "bruno@example.com");

        var result = await _f.TeamInviteController(Ana).Pending();

        var body = Assert.IsType<PendingInviteListResult>(Assert.IsType<OkObjectResult>(result).Value);
        var invite = Assert.Single(body.Invites);
        Assert.Equal(_f.Invites[0].TeamInviteId, invite.InviteId);
        var json = Json(result);
        foreach (var key in new[] { "\"sucesso\":true", "\"invites\"", "\"inviteId\"", $"\"ownerUserId\":{Owner}", "\"ownerName\":\"Dona Marta\"", "\"expiresAt\"", "\"createdAt\"" })
            Assert.Contains(key, json);
        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("ana@example.com", json);
    }

    [Fact]
    public async Task Pending_ShouldAnswer200WithAnEmptyList()
    {
        var body = Assert.IsType<PendingInviteListResult>(Assert.IsType<OkObjectResult>(await _f.TeamInviteController(Bruno).Pending()).Value);

        Assert.Empty(body.Invites);
        Assert.Contains("\"invites\":[]", JsonSerializer.Serialize(body));
    }

    [Fact]
    public async Task AcceptPending_ShouldAnswer200WithTheOwner()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var result = await _f.TeamInviteController(Ana).AcceptPending(_f.Invites[0].TeamInviteId);

        var body = Assert.IsType<AcceptInviteResult>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(Owner, body.OwnerUserId);
        Assert.Equal("Dona Marta", body.OwnerName);
        Assert.Contains(_f.Members, m => m.OwnerUserId == Owner && m.MemberUserId == Ana);
    }

    [Fact]
    public async Task AcceptPending_ShouldAnswerTheCodesOfTheRules()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");
        var forAna = _f.Invites[^1].TeamInviteId;
        _f.AddInvite(Owner, TeamInviteKind.Link);
        var link = _f.Invites[^1].TeamInviteId;
        _f.AddInvite(Owner, TeamInviteKind.Email, "bruno@example.com", expiresAt: _f.Now.AddDays(-1));
        var expiredForBruno = _f.Invites[^1].TeamInviteId;
        _f.AddInvite(Owner, TeamInviteKind.Email, "bruno@example.com", configure: i => i.Status = (int)TeamInviteStatus.Revoked);
        var revokedForBruno = _f.Invites[^1].TeamInviteId;
        _f.AddInvite(Ana, TeamInviteKind.Email, "ana@example.com");
        var ownTeam = _f.Invites[^1].TeamInviteId;

        AssertCoded(await _f.TeamInviteController(Ana).AcceptPending(999), 404, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Ana).AcceptPending(link), 404, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Bruno).AcceptPending(forAna), 404, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Bruno).AcceptPending(expiredForBruno), 400, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Bruno).AcceptPending(revokedForBruno), 400, TeamCodes.INVITE_INVALID);
        AssertCoded(await _f.TeamInviteController(Ana).AcceptPending(ownTeam), 400, TeamCodes.CANNOT_JOIN_OWN_TEAM);

        _f.AddMember(Owner, Ana);
        AssertCoded(await _f.TeamInviteController(Ana).AcceptPending(forAna), 409, TeamCodes.ALREADY_MEMBER);

        _f.Members.Clear();
        _f.Plans[Owner] = PlanCatalog.Free;
        AssertCoded(await _f.TeamInviteController(Ana).AcceptPending(forAna), 403, BillingCodes.PLAN_LIMIT_REACHED);
    }
}
