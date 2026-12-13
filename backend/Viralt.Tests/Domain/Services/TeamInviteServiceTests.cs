using Moq;
using Viralt.DTO.Billing;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Team;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T017 (feature 016, US1, contracts/api-team.md, research R7) — <see cref="TeamInviteService"/>: invite by
/// e-mail (validation, self, already member, owner plan without team, daily limit, resend revokes the previous, send failure
/// keeps the invite, rendered <c>team-invite</c> e-mail with the link), invite link (validation, url only in the
/// answer, token stored as hash), revocation, anonymous preview (masked e-mail, statuses, 404
/// <c>INVITE_INVALID</c>) and acceptance (invalid / expired / revoked / exhausted, e-mail mismatch, own team,
/// already member, owner plan without team (feature 017, PLAN_LIMIT_REACHED); link usable by many until <c>maxUses</c>). Real services over <see cref="TeamFixture"/>.
/// </summary>
public class TeamInviteServiceTests
{
    private const long Owner = 1;
    private const long Ana = 2;
    private const long Bruno = 3;

    private readonly TeamFixture _f = new();

    public TeamInviteServiceTests()
    {
        _f.AddUser(Owner, "dono@example.com", "Dona Marta");
        _f.AddUser(Ana, "ana@example.com", "Ana");
        _f.AddUser(Bruno, "bruno@example.com", "Bruno");
    }

    private static InviteEmailInput Email(string email) => new() { Email = email };

    // ---------- invite by e-mail ----------

    [Fact]
    public async Task InviteByEmail_ShouldCreatePendingInvite_AndSendTheRenderedEmailWithTheLink()
    {
        var result = await _f.InviteService().InviteByEmailAsync(Owner, Email("  Ana@Example.com "));

        Assert.True(result.Sucesso);
        Assert.True(result.EmailSent);
        Assert.Equal(TeamInviteService.MSG_INVITE_SENT, result.Mensagem);
        var stored = Assert.Single(_f.Invites);
        Assert.Equal("ana@example.com", stored.Email);
        Assert.Equal((int)TeamInviteKind.Email, stored.Kind);
        Assert.Equal(_f.Now.AddDays(7), stored.ExpiresAt);
        Assert.Equal(TeamInvite.STATUS_PENDING, result.Invite.Status);
        Assert.Equal(TeamInvite.KIND_EMAIL, result.Invite.Kind);
        Assert.Equal(stored.TokenPrefix, result.Invite.TokenPrefix);

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.TEAM_INVITE, mail.Tags?.FirstOrDefault());
        Assert.Equal("ana@example.com", Assert.Single(mail.To).Email);
        Assert.Contains("Dona Marta", mail.Text);
        Assert.Contains("Dona Marta", mail.Html);
        Assert.Contains("18/12/2026", mail.Text);
        var link = System.Text.RegularExpressions.Regex.Match(mail.Text, @"https://app\.viralt\.test/invite/(\S+)");
        Assert.True(link.Success, mail.Text);
        var token = Uri.UnescapeDataString(link.Groups[1].Value);
        Assert.Equal(TeamInvite.HashValue(token), stored.TokenHash);
        Assert.DoesNotContain(token, stored.TokenHash);
        Assert.StartsWith(stored.TokenPrefix, token);
    }

    [Fact]
    public async Task InviteByEmail_ShouldUseTheOwnerEmail_WhenTheOwnerHasNoName()
    {
        _f.Users[Owner].Name = " ";

        await _f.InviteService().InviteByEmailAsync(Owner, Email("ana@example.com"));

        Assert.Contains("dono@example.com", Assert.Single(_f.Sent).Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nao-e-email")]
    [InlineData(null)]
    public async Task InviteByEmail_ShouldRefuseInvalidEmail(string email)
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().InviteByEmailAsync(Owner, Email(email)));

        Assert.Equal(TeamCodes.INVALID_EMAIL, ex.Code);
        Assert.Empty(_f.Invites);
    }

    [Fact]
    public async Task InviteByEmail_ShouldRefuseNullInput_WithInvalidEmail()
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().InviteByEmailAsync(Owner, null));

        Assert.Equal(TeamCodes.INVALID_EMAIL, ex.Code);
    }

    [Fact]
    public async Task InviteByEmail_ShouldRefuseTheOwnEmail()
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().InviteByEmailAsync(Owner, Email("DONO@example.com")));

        Assert.Equal(TeamCodes.CANNOT_INVITE_SELF, ex.Code);
        Assert.Empty(_f.Sent);
    }

    [Fact]
    public async Task InviteByEmail_ShouldRefuseAnExistingMember_WithConflict()
    {
        _f.AddMember(Owner, Ana);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _f.InviteService().InviteByEmailAsync(Owner, Email("ana@example.com")));

        Assert.Equal(TeamCodes.ALREADY_MEMBER, ex.Code);
    }

    [Fact]
    public async Task InviteByEmail_ShouldAllowAnAddressWithoutAccount()
    {
        var result = await _f.InviteService().InviteByEmailAsync(Owner, Email("nova@example.com"));

        Assert.True(result.Sucesso);
        Assert.Equal("nova@example.com", Assert.Single(_f.Sent).To[0].Email);
    }

    [Fact]
    public async Task InviteByEmail_ShouldRefuseWithPlanLimit_WhenTheOwnerPlanHasNoTeam()
    {
        _f.Plans[Owner] = PlanCatalog.Free;

        var ex = await Assert.ThrowsAsync<PlanLimitException>(() => _f.InviteService().InviteByEmailAsync(Owner, Email("ana@example.com")));

        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
        Assert.Equal(PlanLimitKinds.TEAM, ex.Limit);
        Assert.Equal(PlanCatalog.BASIC, ex.RequiredPlan);
        Assert.Equal(PlanLimitService.MSG_TEAM, ex.Message);
        Assert.Empty(_f.Invites);
        Assert.Empty(_f.Sent);
    }

    [Theory]
    [InlineData(PlanCatalog.BASIC)]
    [InlineData(PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.ENTERPRISE)]
    public async Task InviteByEmail_ShouldHaveNoMemberLimit_OnPaidPlans(string planKey)
    {
        _f.Plans[Owner] = PlanCatalog.Get(planKey);
        for (var i = 0; i < 25; i++)
            _f.AddMember(Owner, 1000 + i);

        var result = await _f.InviteService().InviteByEmailAsync(Owner, Email("ana@example.com"));

        Assert.True(result.Sucesso);
    }

    [Fact]
    public async Task InviteByEmail_ShouldRefuseAfterTheDailyLimit_AndAllowAgainTheNextDay()
    {
        _f.Settings.MaxEmailInvitesPerDay = 2;
        var sut = _f.InviteService();
        await sut.InviteByEmailAsync(Owner, Email("a1@example.com"));
        await sut.InviteByEmailAsync(Owner, Email("a2@example.com"));

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => sut.InviteByEmailAsync(Owner, Email("a3@example.com")));
        Assert.Equal(TeamCodes.TEAM_INVITE_LIMIT, ex.Code);

        _f.Clock.Advance(TimeSpan.FromDays(1));
        Assert.True((await sut.InviteByEmailAsync(Owner, Email("a3@example.com"))).Sucesso);
    }

    [Fact]
    public async Task InviteByEmail_LinkInvites_ShouldNotCountForTheDailyLimit()
    {
        _f.Settings.MaxEmailInvitesPerDay = 1;
        var sut = _f.InviteService();
        sut.CreateLink(Owner, new InviteLinkInput());
        sut.CreateLink(Owner, new InviteLinkInput());

        Assert.True((await sut.InviteByEmailAsync(Owner, Email("ana@example.com"))).Sucesso);
    }

    [Fact]
    public async Task InviteByEmail_Resending_ShouldRevokeThePreviousPendingInvite()
    {
        var sut = _f.InviteService();
        await sut.InviteByEmailAsync(Owner, Email("ana@example.com"));
        var firstToken = TokenOf(_f.Sent[0]);

        await sut.InviteByEmailAsync(Owner, Email("ana@example.com"));

        Assert.Equal(2, _f.Invites.Count);
        Assert.Equal((int)TeamInviteStatus.Revoked, _f.Invites[0].Status);
        Assert.Equal(_f.Now, _f.Invites[0].RevokedAt);
        Assert.Equal((int)TeamInviteStatus.Pending, _f.Invites[1].Status);
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => sut.AcceptAsync(Ana, new AcceptInviteInput { Token = firstToken }));
        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
        Assert.True((await sut.AcceptAsync(Ana, new AcceptInviteInput { Token = TokenOf(_f.Sent[1]) })).Sucesso);
    }

    [Fact]
    public async Task InviteByEmail_SendFailure_ShouldKeepTheInvite_AndLogWithoutAddressOrToken()
    {
        _f.FailSend = true;

        var result = await _f.InviteService().InviteByEmailAsync(Owner, Email("ana@example.com"));

        Assert.True(result.Sucesso);
        Assert.False(result.EmailSent);
        Assert.Equal(TeamInviteService.MSG_INVITE_NOT_SENT, result.Mensagem);
        Assert.Single(_f.Invites);
        var logs = _f.InviteLog.AllText + _f.NotificationLog.AllText;
        Assert.DoesNotContain("ana@example.com", logs);
        Assert.DoesNotContain("/invite/", logs);
    }

    [Fact]
    public async Task InviteByEmail_ShouldRefuseAnUnknownOwner()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => _f.InviteService().InviteByEmailAsync(99, Email("ana@example.com")));
    }

    // ---------- invite link ----------

    [Fact]
    public void CreateLink_ShouldReturnTheUrlOnce_AndStoreOnlyTheHash()
    {
        var result = _f.InviteService().CreateLink(Owner, new InviteLinkInput { ExpiresInDays = 3, MaxUses = 5 });

        Assert.True(result.Sucesso);
        Assert.StartsWith(TeamFixture.BaseUrl + "/invite/vrt_inv_", result.Url);
        var token = Uri.UnescapeDataString(result.Url[(TeamFixture.BaseUrl + "/invite/").Length..]);
        Assert.True(TeamInvite.HasValidShape(token));
        var stored = Assert.Single(_f.Invites);
        Assert.Equal(TeamInvite.HashValue(token), stored.TokenHash);
        Assert.Null(stored.Email);
        Assert.Equal(5, stored.MaxUses);
        Assert.Equal(_f.Now.AddDays(3), stored.ExpiresAt);
        Assert.Equal(TeamInvite.KIND_LINK, result.Invite.Kind);
        Assert.Empty(_f.Sent);
    }

    [Fact]
    public void CreateLink_ShouldDefaultTo7DaysAndUnlimited()
    {
        var result = _f.InviteService().CreateLink(Owner, null);

        Assert.Equal(_f.Now.AddDays(7), result.Invite.ExpiresAt);
        Assert.Null(result.Invite.MaxUses);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(31, null)]
    [InlineData(7, 0)]
    [InlineData(7, 101)]
    public void CreateLink_ShouldRefuseInvalidValues(int? days, int? maxUses)
    {
        var ex = Assert.Throws<DomainValidationException>(() =>
            _f.InviteService().CreateLink(Owner, new InviteLinkInput { ExpiresInDays = days, MaxUses = maxUses }));

        Assert.Equal(TeamCodes.INVALID_INVITE_LINK, ex.Code);
        Assert.Empty(_f.Invites);
    }

    [Fact]
    public void CreateLink_ShouldRefuseWithPlanLimit_WhenTheOwnerPlanHasNoTeam()
    {
        _f.Plans[Owner] = PlanCatalog.Free;

        var ex = Assert.Throws<PlanLimitException>(() => _f.InviteService().CreateLink(Owner, new InviteLinkInput()));

        Assert.Equal(PlanLimitKinds.TEAM, ex.Limit);
        Assert.Empty(_f.Invites);
    }

    [Fact]
    public void CreateLink_ShouldFail_WhenTheFrontendBaseUrlIsMissing()
    {
        Assert.Throws<InvalidOperationException>(() => _f.InviteService(frontendBaseUrl: "").CreateLink(Owner, new InviteLinkInput()));
    }

    // ---------- revoke ----------

    [Fact]
    public void Revoke_ShouldRevokeAPendingInvite_AndBeIdempotent()
    {
        _f.AddInvite(Owner, TeamInviteKind.Link);
        var sut = _f.InviteService();
        var id = _f.Invites[0].TeamInviteId;

        sut.Revoke(Owner, id);
        var revokedAt = _f.Invites[0].RevokedAt;
        _f.Clock.Advance(TimeSpan.FromMinutes(5));
        sut.Revoke(Owner, id);

        Assert.Equal((int)TeamInviteStatus.Revoked, _f.Invites[0].Status);
        Assert.Equal(revokedAt, _f.Invites[0].RevokedAt);
    }

    [Fact]
    public void Revoke_ShouldNotChangeAnAcceptedInvite()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.Status = (int)TeamInviteStatus.Accepted);

        _f.InviteService().Revoke(Owner, _f.Invites[0].TeamInviteId);

        Assert.Equal((int)TeamInviteStatus.Accepted, _f.Invites[0].Status);
    }

    [Fact]
    public void Revoke_ShouldAnswer404_ForAnInviteOfAnotherOwnerOrUnknown()
    {
        _f.AddInvite(Bruno, TeamInviteKind.Link);
        var sut = _f.InviteService();

        Assert.Equal(TeamCodes.INVITE_NOT_FOUND, Assert.Throws<NotFoundException>(() => sut.Revoke(Owner, _f.Invites[0].TeamInviteId)).Code);
        Assert.Equal(TeamCodes.INVITE_NOT_FOUND, Assert.Throws<NotFoundException>(() => sut.Revoke(Owner, 999)).Code);
        Assert.Equal((int)TeamInviteStatus.Pending, _f.Invites[0].Status);
    }

    // ---------- preview ----------

    [Fact]
    public async Task Preview_ShouldShowOwnerKindMaskedEmailAndStatus()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var preview = await _f.InviteService().PreviewAsync(token);

        Assert.Equal("Dona Marta", preview.OwnerName);
        Assert.Equal(TeamInvite.KIND_EMAIL, preview.Kind);
        Assert.Equal("a***@example.com", preview.EmailHint);
        Assert.Equal(TeamInvite.STATUS_PENDING, preview.Status);
    }

    [Fact]
    public async Task Preview_OfALink_ShouldHaveNoEmailHint()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Link);

        var preview = await _f.InviteService().PreviewAsync(token);

        Assert.Equal(TeamInvite.KIND_LINK, preview.Kind);
        Assert.Null(preview.EmailHint);
    }

    [Fact]
    public async Task Preview_ShouldReportExpiredRevokedAcceptedAndExhausted()
    {
        var expired = _f.AddInvite(Owner, TeamInviteKind.Link, expiresAt: _f.Now.AddMinutes(-1));
        var revoked = _f.AddInvite(Owner, TeamInviteKind.Link, configure: i => i.Status = (int)TeamInviteStatus.Revoked);
        var accepted = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.Status = (int)TeamInviteStatus.Accepted);
        var exhausted = _f.AddInvite(Owner, TeamInviteKind.Link, maxUses: 2, configure: i => i.UseCount = 2);
        var sut = _f.InviteService();

        Assert.Equal(TeamInvite.STATUS_EXPIRED, (await sut.PreviewAsync(expired)).Status);
        Assert.Equal(TeamInvite.STATUS_REVOKED, (await sut.PreviewAsync(revoked)).Status);
        Assert.Equal(TeamInvite.STATUS_ACCEPTED, (await sut.PreviewAsync(accepted)).Status);
        Assert.Equal(TeamInvite.STATUS_EXPIRED, (await sut.PreviewAsync(exhausted)).Status);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("vrt_inv_curto")]
    [InlineData("vrt_inv_AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcde")] // right shape, unknown
    public async Task Preview_ShouldAnswer404InviteInvalid_ForUnknownToken(string token)
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _f.InviteService().PreviewAsync(token));

        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
    }

    [Theory]
    [InlineData("ana@example.com", "a***@example.com")]
    [InlineData("x@y.com", "x***@y.com")]
    [InlineData("semarroba", "***")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void MaskEmail_ShouldKeepOnlyTheFirstLetterAndTheDomain(string email, string expected)
    {
        Assert.Equal(expected, TeamInviteService.MaskEmail(email));
    }

    // ---------- accept ----------

    [Fact]
    public async Task Accept_EmailInvite_ShouldJoinTheTeam_AndMarkTheInviteAccepted()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var result = await _f.InviteService().AcceptAsync(Ana, new AcceptInviteInput { Token = $"  {token} " });

        Assert.True(result.Sucesso);
        Assert.Equal(Owner, result.OwnerUserId);
        Assert.Equal("Dona Marta", result.OwnerName);
        var member = Assert.Single(_f.Members);
        Assert.Equal(Owner, member.OwnerUserId);
        Assert.Equal(Ana, member.MemberUserId);
        Assert.Equal(_f.Invites[0].TeamInviteId, member.InviteId);
        Assert.Equal(_f.Now, member.CreatedAt);
        Assert.Equal((int)TeamInviteStatus.Accepted, _f.Invites[0].Status);
        Assert.Equal(_f.Now, _f.Invites[0].AcceptedAt);
        Assert.Equal(1, _f.Invites[0].UseCount);
        Assert.Empty(_f.Permissions); // read-only until the owner grants write
    }

    [Fact]
    public async Task Accept_EmailInvite_ShouldMatchTheEmailIgnoringCase()
    {
        _f.Users[Ana].Email = "Ana@Example.com";
        var token = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        Assert.True((await _f.InviteService().AcceptAsync(Ana, new AcceptInviteInput { Token = token })).Sucesso);
    }

    [Fact]
    public async Task Accept_EmailInvite_ShouldRefuseAnotherAccount()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().AcceptAsync(Bruno, new AcceptInviteInput { Token = token }));

        Assert.Equal(TeamCodes.INVITE_EMAIL_MISMATCH, ex.Code);
        Assert.Empty(_f.Members);
        Assert.Equal((int)TeamInviteStatus.Pending, _f.Invites[0].Status);
    }

    [Fact]
    public async Task Accept_EmailInvite_ShouldBeSingleUse()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");
        var sut = _f.InviteService();
        await sut.AcceptAsync(Ana, new AcceptInviteInput { Token = token });
        _f.Members.Clear(); // even after leaving, the accepted invite cannot be reused

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => sut.AcceptAsync(Ana, new AcceptInviteInput { Token = token }));

        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
    }

    [Fact]
    public async Task Accept_Link_ShouldBeUsableByManyUntilMaxUses()
    {
        _f.AddUser(4, "carla@example.com", "Carla");
        var token = _f.AddInvite(Owner, TeamInviteKind.Link, maxUses: 2);
        var sut = _f.InviteService();

        await sut.AcceptAsync(Ana, new AcceptInviteInput { Token = token });
        await sut.AcceptAsync(Bruno, new AcceptInviteInput { Token = token });
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => sut.AcceptAsync(4, new AcceptInviteInput { Token = token }));

        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
        Assert.Equal(2, _f.Members.Count);
        Assert.Equal(2, _f.Invites[0].UseCount);
        Assert.Equal((int)TeamInviteStatus.Pending, _f.Invites[0].Status); // a link is never "accepted"
    }

    [Fact]
    public async Task Accept_UnlimitedLink_ShouldNeverRunOut()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Link);
        var sut = _f.InviteService();

        await sut.AcceptAsync(Ana, new AcceptInviteInput { Token = token });
        await sut.AcceptAsync(Bruno, new AcceptInviteInput { Token = token });

        Assert.Equal(2, _f.Members.Count);
    }

    public static IEnumerable<object[]> InvalidInvites() => new[]
    {
        new object[] { "expired" }, new object[] { "revoked" }, new object[] { "unknown" },
        new object[] { "malformed" }, new object[] { "null" }
    };

    [Theory]
    [MemberData(nameof(InvalidInvites))]
    public async Task Accept_ShouldRefuseInviteInvalid(string scenario)
    {
        string token = scenario switch
        {
            "expired" => _f.AddInvite(Owner, TeamInviteKind.Link, expiresAt: _f.Now),
            "revoked" => _f.AddInvite(Owner, TeamInviteKind.Link, configure: i => i.Status = (int)TeamInviteStatus.Revoked),
            "unknown" => TeamInvite.GenerateValue(),
            "malformed" => "qualquer-coisa",
            _ => null
        };

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().AcceptAsync(Ana, new AcceptInviteInput { Token = token }));

        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
        Assert.Empty(_f.Members);
    }

    [Fact]
    public async Task Accept_ShouldRefuseTheOwnTeam()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Link);

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().AcceptAsync(Owner, new AcceptInviteInput { Token = token }));

        Assert.Equal(TeamCodes.CANNOT_JOIN_OWN_TEAM, ex.Code);
    }

    [Fact]
    public async Task Accept_ShouldRefuseAnExistingMember_WithConflict_WithoutConsumingTheLink()
    {
        _f.AddMember(Owner, Ana);
        var token = _f.AddInvite(Owner, TeamInviteKind.Link, maxUses: 1);

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _f.InviteService().AcceptAsync(Ana, new AcceptInviteInput { Token = token }));

        Assert.Equal(TeamCodes.ALREADY_MEMBER, ex.Code);
        Assert.Equal(0, _f.Invites[0].UseCount);
    }

    [Fact]
    public async Task Accept_ShouldRefuseWithPlanLimit_WhenTheOwnerWasDowngradedAfterTheInvite()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Link);
        _f.Plans[Owner] = PlanCatalog.Free;

        var ex = await Assert.ThrowsAsync<PlanLimitException>(() => _f.InviteService().AcceptAsync(Ana, new AcceptInviteInput { Token = token }));

        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
        Assert.Equal(PlanLimitKinds.TEAM, ex.Limit);
        Assert.Equal(PlanLimitService.MSG_TEAM_OWNER, ex.Message);
        Assert.Empty(_f.Members);
        Assert.Equal(0, _f.Invites[0].UseCount);
    }

    [Fact]
    public async Task Accept_ShouldUseTheOwnerPlan_NotTheMemberPlan()
    {
        var token = _f.AddInvite(Owner, TeamInviteKind.Link);
        _f.Plans[Owner] = PlanCatalog.Basic;
        _f.Plans[Ana] = PlanCatalog.Free;

        await _f.InviteService().AcceptAsync(Ana, new AcceptInviteInput { Token = token });

        Assert.Single(_f.Members);
    }

    [Fact]
    public async Task Accept_ShouldAllowJoiningSeveralTeams()
    {
        var first = _f.AddInvite(Owner, TeamInviteKind.Link);
        var second = _f.AddInvite(Bruno, TeamInviteKind.Link);
        var sut = _f.InviteService();

        await sut.AcceptAsync(Ana, new AcceptInviteInput { Token = first });
        await sut.AcceptAsync(Ana, new AcceptInviteInput { Token = second });

        Assert.Equal(new[] { Owner, Bruno }, _f.Members.Where(m => m.MemberUserId == Ana).Select(m => m.OwnerUserId));
    }

    // ---------- pending invites of the invited person (GET api/TeamInvite/pending) ----------

    private long LastInviteId => _f.Invites[^1].TeamInviteId;

    [Fact]
    public async Task ListPending_ShouldListTheEmailInvitesOfTheUser_IgnoringCase_NewestFirst()
    {
        _f.Users[Ana].Email = "  Ana@Example.COM ";
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.CreatedAt = _f.Now.AddDays(-2));
        var older = LastInviteId;
        _f.AddInvite(Bruno, TeamInviteKind.Email, "ana@example.com", expiresAt: _f.Now.AddDays(5));
        var newer = LastInviteId;

        var result = await _f.InviteService().ListPendingAsync(Ana);

        Assert.True(result.Sucesso);
        Assert.Equal(new[] { newer, older }, result.Invites.Select(i => i.InviteId));
        var first = result.Invites[0];
        Assert.Equal(Bruno, first.OwnerUserId);
        Assert.Equal("Bruno", first.OwnerName);
        Assert.Equal(_f.Now.AddDays(5), first.ExpiresAt);
        Assert.Equal(_f.Now, first.CreatedAt);
        Assert.Equal("Dona Marta", result.Invites[1].OwnerName);
        _f.InviteRepository.Verify(r => r.ListPendingForEmail("ana@example.com", _f.Now), Times.Once);
    }

    [Fact]
    public async Task ListPending_ShouldSkipLinksOtherEmailsExpiredRevokedAcceptedOwnTeamAndTeamsAlreadyJoined()
    {
        _f.AddUser(4, "carla@example.com", "Carla");
        _f.AddUser(5, "davi@example.com", "Davi");
        _f.AddInvite(Owner, TeamInviteKind.Link);
        _f.AddInvite(Owner, TeamInviteKind.Email, "bruno@example.com");
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", expiresAt: _f.Now);
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.Status = (int)TeamInviteStatus.Revoked);
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.Status = (int)TeamInviteStatus.Accepted);
        _f.AddInvite(Ana, TeamInviteKind.Email, "ana@example.com");                 // own team
        _f.AddMember(4, Ana);
        _f.AddInvite(4, TeamInviteKind.Email, "ana@example.com");                   // already a member
        _f.AddInvite(5, TeamInviteKind.Email, "ana@example.com");
        var valid = LastInviteId;

        var result = await _f.InviteService().ListPendingAsync(Ana);

        var only = Assert.Single(result.Invites);
        Assert.Equal(valid, only.InviteId);
        Assert.Equal("Davi", only.OwnerName);
    }

    [Fact]
    public async Task ListPending_ShouldUseTheOwnerEmail_WhenTheOwnerHasNoName()
    {
        _f.Users[Owner].Name = " ";
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var result = await _f.InviteService().ListPendingAsync(Ana);

        Assert.Equal("dono@example.com", Assert.Single(result.Invites).OwnerName);
    }

    [Fact]
    public async Task ListPending_ShouldBeEmpty_WhenThereIsNothingForTheUser()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "bruno@example.com");

        var result = await _f.InviteService().ListPendingAsync(Ana);

        Assert.True(result.Sucesso);
        Assert.Empty(result.Invites);
    }

    [Fact]
    public async Task ListPending_ShouldRefuseAnUnknownUser()
    {
        await Assert.ThrowsAsync<UnauthorizedException>(() => _f.InviteService().ListPendingAsync(99));
    }

    // ---------- accept a pending invite (POST api/TeamInvite/accept-pending/{inviteId}) ----------

    [Fact]
    public async Task AcceptPending_ShouldJoinTheTeam_AndMarkTheInviteAccepted()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");
        var inviteId = LastInviteId;

        var result = await _f.InviteService().AcceptPendingAsync(Ana, inviteId);

        Assert.True(result.Sucesso);
        Assert.Equal(Owner, result.OwnerUserId);
        Assert.Equal("Dona Marta", result.OwnerName);
        var member = Assert.Single(_f.Members);
        Assert.Equal(Owner, member.OwnerUserId);
        Assert.Equal(Ana, member.MemberUserId);
        Assert.Equal(inviteId, member.InviteId);
        Assert.Equal(_f.Now, member.CreatedAt);
        var invite = _f.Invites[0];
        Assert.Equal((int)TeamInviteStatus.Accepted, invite.Status);
        Assert.Equal(_f.Now, invite.AcceptedAt);
        Assert.Equal(1, invite.UseCount);
        Assert.Empty(_f.Permissions);
        Assert.Empty((await _f.InviteService().ListPendingAsync(Ana)).Invites);
    }

    [Fact]
    public async Task AcceptPending_ShouldMatchTheEmailIgnoringCase()
    {
        _f.Users[Ana].Email = "ANA@example.com ";
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        Assert.True((await _f.InviteService().AcceptPendingAsync(Ana, LastInviteId)).Sucesso);
    }

    public static IEnumerable<object[]> HiddenInvites() => new[]
    {
        new object[] { "unknown" }, new object[] { "link" }, new object[] { "other-email" }
    };

    [Theory]
    [MemberData(nameof(HiddenInvites))]
    public async Task AcceptPending_ShouldAnswerNotFound_ForUnknownLinkOrAnotherEmail(string scenario)
    {
        long inviteId = scenario switch
        {
            "link" => Id(_f.AddInvite(Owner, TeamInviteKind.Link)),
            "other-email" => Id(_f.AddInvite(Owner, TeamInviteKind.Email, "bruno@example.com")),
            _ => 999
        };

        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _f.InviteService().AcceptPendingAsync(Ana, inviteId));

        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
        Assert.Empty(_f.Members);
        Assert.All(_f.Invites, i => Assert.Equal(0, i.UseCount));
        Assert.All(_f.Invites, i => Assert.Equal((int)TeamInviteStatus.Pending, i.Status));
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("revoked")]
    [InlineData("accepted")]
    public async Task AcceptPending_ShouldRefuseInviteInvalid_WhenTheEmailMatchesButTheInviteIsNotUsable(string scenario)
    {
        switch (scenario)
        {
            case "expired": _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", expiresAt: _f.Now); break;
            case "revoked": _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.Status = (int)TeamInviteStatus.Revoked); break;
            default: _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com", configure: i => i.Status = (int)TeamInviteStatus.Accepted); break;
        }

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().AcceptPendingAsync(Ana, LastInviteId));

        Assert.Equal(TeamCodes.INVITE_INVALID, ex.Code);
        Assert.Empty(_f.Members);
    }

    [Fact]
    public async Task AcceptPending_ShouldRefuseTheOwnTeam()
    {
        _f.AddInvite(Ana, TeamInviteKind.Email, "ana@example.com");

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService().AcceptPendingAsync(Ana, LastInviteId));

        Assert.Equal(TeamCodes.CANNOT_JOIN_OWN_TEAM, ex.Code);
        Assert.Empty(_f.Members);
    }

    [Fact]
    public async Task AcceptPending_ShouldRefuseAnExistingMember_WithConflict_KeepingTheInvitePending()
    {
        _f.AddMember(Owner, Ana);
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        var ex = await Assert.ThrowsAsync<ConflictException>(() => _f.InviteService().AcceptPendingAsync(Ana, LastInviteId));

        Assert.Equal(TeamCodes.ALREADY_MEMBER, ex.Code);
        Assert.Single(_f.Members);
        Assert.Equal((int)TeamInviteStatus.Pending, _f.Invites[0].Status);
        Assert.Equal(0, _f.Invites[0].UseCount);
    }

    [Fact]
    public async Task AcceptPending_ShouldRefuseWithPlanLimit_WhenTheOwnerPlanHasNoTeam()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");
        _f.Plans[Owner] = PlanCatalog.Free;

        var ex = await Assert.ThrowsAsync<PlanLimitException>(() => _f.InviteService().AcceptPendingAsync(Ana, LastInviteId));

        Assert.Equal(PlanLimitKinds.TEAM, ex.Limit);
        Assert.Empty(_f.Members);
        Assert.Equal((int)TeamInviteStatus.Pending, _f.Invites[0].Status);
    }

    [Fact]
    public async Task AcceptPending_ShouldRefuseAnUnknownUser()
    {
        _f.AddInvite(Owner, TeamInviteKind.Email, "ana@example.com");

        await Assert.ThrowsAsync<UnauthorizedException>(() => _f.InviteService().AcceptPendingAsync(99, LastInviteId));
        Assert.Empty(_f.Members);
    }

    private long Id(string token) => _f.Invites.Single(i => i.TokenHash == TeamInvite.HashValue(token)).TeamInviteId;

    private static string TokenOf(Viralt.DTO.MailerSend.MailerInfo mail)
    {
        var match = System.Text.RegularExpressions.Regex.Match(mail.Text, @"/invite/(\S+)");
        Assert.True(match.Success, mail.Text);
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }
}
