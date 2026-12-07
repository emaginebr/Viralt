using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Utils;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.GraphQL.Public;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T026 (feature 010, US3, research R9, contracts/api.md §3/§5) — <see cref="EmailInviteService"/>
/// (invite friends by e-mail, entry 51): each per-e-mail status in the order of the contract, 1 to 5
/// e-mails, the limits (20 per participant, <c>referralLimit</c>), one invite per e-mail per campaign
/// across participants, a send failure undoes the invite and the points (<c>SEND_FAILED</c>),
/// <c>NO_INVITE_SENT</c>, the invite marked as registered and GraphQL <c>myInvites</c> masked.
/// Real services over <see cref="EmailFixture"/>.
/// </summary>
public class EmailInviteServiceTests : IDisposable
{
    private const string OwnEmail = "ana@example.com";

    private readonly EmailFixture _f = new();
    private readonly Campaign _campaign;
    private readonly CampaignEntry _entry;
    private readonly Client _client;

    public EmailInviteServiceTests()
    {
        _campaign = _f.NewCampaign(title: "Kit Verão");
        _entry = _f.AddEntry(_campaign, EntryActionType.EmailInvite, entries: 2);
        _client = _f.NewClient(_campaign, OwnEmail, name: "Ana Souza", totalEntries: 3);
    }

    public void Dispose() => _f.Dispose();

    private Task<InviteFriendsResult> Invite(params string[] emails) => Invite(_client, _entry, emails);

    private Task<InviteFriendsResult> Invite(Client client, CampaignEntry entry, params string[] emails) =>
        _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = client.Token,
            EntryId = entry.EntryId,
            Emails = emails.ToList()
        });

    private void SeedInvites(Client client, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _f.Context.EmailInvites.Add(new EmailInvite
            {
                CampaignId = client.CampaignId,
                ClientId = client.ClientId,
                EntryId = _entry.EntryId,
                Email = $"antigo{i}@example.com",
                CreatedAt = EmailFixture.Start.UtcDateTime.AddDays(-1)
            });
        }
        _f.Context.SaveChanges();
    }

    private static string[] Statuses(InviteFriendsResult result) => result.Results.Select(r => r.Status).ToArray();

    // ---------- statuses ----------

    [Fact]
    public async Task InviteAsync_ShouldSendInviteStoreItAndCreditPoints_WhenEmailIsNew()
    {
        var result = await Invite("  Bia@Example.com ");

        Assert.True(result.Sucesso);
        Assert.Null(result.Code);
        var item = Assert.Single(result.Results);
        Assert.Equal("Bia@Example.com", item.Email); // as typed, trimmed
        Assert.Equal(EmailInviteStatus.SENT, item.Status);
        Assert.Equal(2, result.EntriesEarned);
        Assert.Equal(5, result.TotalEntries);

        var invite = Assert.Single(_f.Context.EmailInvites);
        Assert.Equal("bia@example.com", invite.Email);
        Assert.Equal(_client.ClientId, invite.ClientId);
        Assert.Equal(_campaign.CampaignId, invite.CampaignId);
        Assert.Equal(_entry.EntryId, invite.EntryId);
        Assert.Equal(_f.Clock.NowUnspecified, invite.CreatedAt);
        Assert.Null(invite.RegisteredClientId);

        var row = Assert.Single(_f.RowsOf(_client, _entry));
        Assert.Equal(2, row.EntriesEarned);
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Equal(5, _f.Reload(_client).TotalEntries);
    }

    [Fact]
    public async Task InviteAsync_ShouldSendFriendInviteWithThePublicReferralLink()
    {
        await Invite("bia@example.com");

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.FRIEND_INVITE, EmailFixture.TemplateOf(mail));
        Assert.Equal("bia@example.com", Assert.Single(mail.To).Email);
        Assert.Equal("Ana Souza convidou você para Kit Verão", mail.Subject);
        Assert.Contains($"{EmailFixture.BaseUrl}/c/{_campaign.Slug}?ref={_client.ReferralToken}", mail.Text);
        Assert.DoesNotContain(_client.Token, mail.Html);
        Assert.DoesNotContain(_client.Token, mail.Text);
        Assert.DoesNotContain(OwnEmail, mail.Html); // the inviter's e-mail is not revealed
    }

    [Fact]
    public async Task InviteAsync_ShouldReturnEachStatusInTheOrderOfTheContract()
    {
        var other = _f.NewClient(_campaign, "carla@example.com");
        await Invite(other, _entry, "dani@example.com");
        _f.NewClient(_campaign, "edu@example.com");

        var first = await Invite("nao-e-email", " ANA@example.com ", "bia@example.com", "BIA@example.com", "dani@example.com");
        var second = await Invite("edu@example.com", "fabi@example.com");

        Assert.Equal(new[]
        {
            EmailInviteStatus.INVALID_EMAIL,
            EmailInviteStatus.SELF,
            EmailInviteStatus.SENT,
            EmailInviteStatus.DUPLICATE,
            EmailInviteStatus.ALREADY_INVITED
        }, Statuses(first));
        Assert.Equal(new[] { EmailInviteStatus.ALREADY_REGISTERED, EmailInviteStatus.SENT }, Statuses(second));
        Assert.Equal(2, first.EntriesEarned);
        Assert.Equal(2, second.EntriesEarned);
        Assert.Equal(3 + 4, _f.Reload(_client).TotalEntries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("sem-arroba")]
    [InlineData("a@b")]
    public async Task InviteAsync_ShouldReturnInvalidEmail_WhenFormatIsWrong(string email)
    {
        var result = await Invite(email);

        Assert.Equal(EmailInviteStatus.INVALID_EMAIL, Assert.Single(result.Results).Status);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task InviteAsync_ShouldReturnInvalidEmail_WhenEmailIsTooLong()
    {
        var result = await Invite(new string('a', 175) + "@x.com");

        Assert.Equal(EmailInviteStatus.INVALID_EMAIL, Assert.Single(result.Results).Status);
    }

    [Fact]
    public async Task InviteAsync_ShouldPreferSelf_OverAlreadyRegistered()
    {
        // The participant himself is registered in the campaign: SELF comes first.
        var result = await Invite(OwnEmail);

        Assert.Equal(EmailInviteStatus.SELF, Assert.Single(result.Results).Status);
    }

    [Fact]
    public async Task InviteAsync_ShouldPreferDuplicate_OverAlreadyInvited()
    {
        await Invite("bia@example.com");

        var result = await Invite("bia@example.com", "bia@example.com");

        Assert.Equal(new[] { EmailInviteStatus.ALREADY_INVITED, EmailInviteStatus.DUPLICATE }, Statuses(result));
    }

    [Fact]
    public async Task InviteAsync_ShouldAllowOneInvitePerEmailPerCampaign_AcrossParticipants()
    {
        var other = _f.NewClient(_campaign, "carla@example.com");
        await Invite("bia@example.com");

        var result = await Invite(other, _entry, "bia@example.com");

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.NO_INVITE_SENT, result.Code);
        Assert.Equal(EmailInviteStatus.ALREADY_INVITED, Assert.Single(result.Results).Status);
        Assert.Single(_f.Context.EmailInvites);
        Assert.Single(_f.Sent);
    }

    [Fact]
    public async Task InviteAsync_ShouldAllowTheSameEmail_InAnotherCampaign()
    {
        var otherCampaign = _f.NewCampaign();
        var otherEntry = _f.AddEntry(otherCampaign, EntryActionType.EmailInvite);
        var otherClient = _f.NewClient(otherCampaign, "carla@example.com");
        await Invite("bia@example.com");

        var result = await Invite(otherClient, otherEntry, "bia@example.com");

        Assert.True(result.Sucesso);
    }

    // ---------- limits ----------

    [Fact]
    public async Task InviteAsync_ShouldReturnLimitReached_After20InvitesOfTheParticipant()
    {
        SeedInvites(_client, 19);

        var result = await Invite("bia@example.com", "carla@example.com");

        Assert.Equal(new[] { EmailInviteStatus.SENT, EmailInviteStatus.LIMIT_REACHED }, Statuses(result));
        Assert.Equal(20, _f.Context.EmailInvites.Count(i => i.ClientId == _client.ClientId));
    }

    [Fact]
    public async Task InviteAsync_ShouldRefuseNoInviteSent_WhenThe20InvitesWereUsed()
    {
        SeedInvites(_client, 20);

        var result = await Invite("bia@example.com");

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.NO_INVITE_SENT, result.Code);
        Assert.Equal(EmailInviteStatus.LIMIT_REACHED, Assert.Single(result.Results).Status);
        Assert.Equal(0, result.EntriesEarned);
        Assert.Equal(3, result.TotalEntries);
    }

    [Fact]
    public async Task InviteAsync_ShouldHonorReferralLimit_AsInvitesThatScore()
    {
        var limited = _f.NewCampaign();
        var entry = _f.AddEntry(limited, EntryActionType.EmailInvite, entries: 1, referralLimit: 2);
        var client = _f.NewClient(limited, "zed@example.com");

        var result = await Invite(client, entry, "a1@example.com", "a2@example.com", "a3@example.com");
        var later = await Invite(client, entry, "a4@example.com");

        Assert.Equal(new[] { EmailInviteStatus.SENT, EmailInviteStatus.SENT, EmailInviteStatus.LIMIT_REACHED }, Statuses(result));
        Assert.Equal(2, result.EntriesEarned);
        Assert.Equal(EntryCompletionCodes.NO_INVITE_SENT, later.Code);
        Assert.Equal(2, _f.Reload(client).TotalEntries);
    }

    [Fact]
    public async Task InviteAsync_ShouldNeverExceed20_EvenWhenReferralLimitIsHigher()
    {
        var limited = _f.NewCampaign();
        var entry = _f.AddEntry(limited, EntryActionType.EmailInvite, entries: 1, referralLimit: 50);
        var client = _f.NewClient(limited, "zed@example.com");
        SeedInvites(client, 20);

        var result = await Invite(client, entry, "a1@example.com");

        Assert.Equal(EmailInviteStatus.LIMIT_REACHED, Assert.Single(result.Results).Status);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task InviteAsync_ShouldThrowValidation_WhenEmailCountIsOutOf1To5(int count)
    {
        var emails = Enumerable.Range(1, count).Select(i => $"amigo{i}@example.com").ToArray();

        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => Invite(emails));

        Assert.Contains(EmailInviteService.EMAILS_COUNT, ex.Errors);
        Assert.Empty(_f.Attempts);
        Assert.Empty(_f.Context.EmailInvites);
    }

    [Fact]
    public async Task InviteAsync_ShouldThrowValidation_WhenEmailsIsNull()
    {
        await Assert.ThrowsAsync<DomainValidationException>(() => _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = _client.Token,
            EntryId = _entry.EntryId,
            Emails = null
        }));
    }

    // ---------- send failure ----------

    [Fact]
    public async Task InviteAsync_ShouldUndoInviteAndPoints_WhenSendFails()
    {
        _f.FailWhen = mail => mail.To[0].Email == "bia@example.com";

        var result = await Invite("ana2@example.com", "bia@example.com");

        Assert.True(result.Sucesso);
        Assert.Equal(new[] { EmailInviteStatus.SENT, EmailInviteStatus.SEND_FAILED }, Statuses(result));
        Assert.Equal(2, result.EntriesEarned);
        Assert.Equal(5, result.TotalEntries);
        Assert.Equal("ana2@example.com", Assert.Single(_f.Context.EmailInvites).Email);
        Assert.Single(_f.RowsOf(_client, _entry));
        Assert.Equal(5, _f.Reload(_client).TotalEntries);
        // The friend's e-mail never goes to the log.
        Assert.DoesNotContain("bia@example.com", _f.NotificationLog.AllText + _f.InviteLog.AllText);
        Assert.Contains(EmailTemplateIds.FRIEND_INVITE, _f.NotificationLog.AllText);
    }

    [Fact]
    public async Task InviteAsync_ShouldRefuseNoInviteSent_WhenEverySendFails_AndLetTheEmailBeInvitedAgain()
    {
        _f.FailWhen = _ => true;

        var result = await Invite("bia@example.com");

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.NO_INVITE_SENT, result.Code);
        Assert.Equal(EmailInviteStatus.SEND_FAILED, Assert.Single(result.Results).Status);
        Assert.Equal(3, result.TotalEntries);
        Assert.Empty(_f.Context.EmailInvites);
        Assert.Empty(_f.RowsOf(_client, _entry));
        Assert.Equal(3, _f.Reload(_client).TotalEntries);

        _f.FailWhen = _ => false;
        Assert.True((await Invite("bia@example.com")).Sucesso);
    }

    // ---------- completion rules ----------

    [Fact]
    public async Task InviteAsync_ShouldRefuseEntryTypeUnavailable_WhenEntryIsNotEmailInvite()
    {
        var visit = _f.AddEntry(_campaign, EntryActionType.VisitPage);

        var result = await Invite(_client, visit, "bia@example.com");

        Assert.Equal(EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE, result.Code);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task InviteAsync_ShouldRefuseCampaignClosed_WhenCampaignEnded()
    {
        _campaign.EndTime = EmailFixture.Start.UtcDateTime.AddDays(-1);
        _f.Context.SaveChanges();

        var result = await Invite("bia@example.com");

        Assert.Equal(EntryCompletionCodes.CAMPAIGN_CLOSED, result.Code);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task InviteAsync_ShouldRefuseClientNotFound_WhenPublicReferralCodeIsUsed()
    {
        var result = await _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = _client.ReferralToken,
            EntryId = _entry.EntryId,
            Emails = new List<string> { "bia@example.com" }
        });

        Assert.Equal(EntryCompletionCodes.CLIENT_NOT_FOUND, result.Code);
    }

    [Fact]
    public async Task InviteAsync_ShouldRefuseEntryOfAnotherCampaign()
    {
        var otherCampaign = _f.NewCampaign();
        var otherEntry = _f.AddEntry(otherCampaign, EntryActionType.EmailInvite);

        var result = await Invite(_client, otherEntry, "bia@example.com");

        Assert.False(result.Sucesso);
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task InviteAsync_ShouldRefuseMandatoryPending_WhenAMandatoryEntryIsNotDone()
    {
        _f.AddEntry(_campaign, EntryActionType.VisitPage, mandatory: true);

        var result = await Invite("bia@example.com");

        Assert.Equal(EntryCompletionCodes.MANDATORY_PENDING, result.Code);
    }

    // ---------- registered ----------

    [Fact]
    public async Task MarkRegistered_ShouldFillRegisteredClientOnce_IgnoringCaseAndSpaces()
    {
        await Invite("bia@example.com");
        var bia = _f.NewClient(_campaign, "bia@example.com");

        _f.InviteService.MarkRegistered(_campaign.CampaignId, " BIA@Example.COM ", bia.ClientId);
        _f.InviteService.MarkRegistered(_campaign.CampaignId, "bia@example.com", 9999);
        _f.InviteService.MarkRegistered(_campaign.CampaignId, "", 9999);

        Assert.Equal(bia.ClientId, Assert.Single(_f.Context.EmailInvites).RegisteredClientId);
    }

    // ---------- GraphQL myInvites ----------

    [Fact]
    public async Task MyInvites_ShouldListMaskedEmailsMostRecentFirst_WithRegisteredFlag()
    {
        await Invite("bia@example.com");
        _f.Clock.Advance(TimeSpan.FromMinutes(5));
        await Invite("jo@example.com");
        var bia = _f.NewClient(_campaign, "bia@example.com");
        _f.InviteService.MarkRegistered(_campaign.CampaignId, "bia@example.com", bia.ClientId);

        var invites = new PublicQuery().GetMyInvites(_f.Context, _client.Token);

        Assert.Equal(new[] { "j***@example.com", "bi***@example.com" }, invites.Select(i => i.MaskedEmail));
        Assert.Equal(new[] { false, true }, invites.Select(i => i.Registered));
        Assert.True(invites[0].CreatedAt > invites[1].CreatedAt);
        Assert.DoesNotContain(invites, i => i.MaskedEmail.Contains("bia@") || i.MaskedEmail.Contains("jo@"));
    }

    [Theory]
    [InlineData("referral")]
    [InlineData("other")]
    [InlineData("")]
    [InlineData(null)]
    public async Task MyInvites_ShouldReturnNothing_WhenTokenIsNotTheSecretTokenOfTheInviter(string scenario)
    {
        var other = _f.NewClient(_campaign, "carla@example.com");
        await Invite("bia@example.com");
        var token = scenario switch
        {
            "referral" => _client.ReferralToken,
            "other" => other.Token,
            _ => scenario
        };

        Assert.Empty(new PublicQuery().GetMyInvites(_f.Context, token));
    }

    [Theory]
    [InlineData("ana@gmail.com", "an***@gmail.com")]
    [InlineData("jo@x.com", "j***@x.com")]
    [InlineData("a@x.com", "a***@x.com")]
    [InlineData("  maria.silva@empresa.com.br ", "ma***@empresa.com.br")]
    [InlineData("sem-arroba", "***")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void EmailMasker_ShouldHideMostOfTheLocalPart(string email, string expected)
    {
        Assert.Equal(expected, EmailMasker.Mask(email));
    }

    [Fact]
    public void Limits_ShouldMatchTheContract()
    {
        Assert.Equal(5, IEmailInviteService.MAX_EMAILS_PER_REQUEST);
        Assert.Equal(20, IEmailInviteService.MAX_INVITES_PER_PARTICIPANT);
    }
}
