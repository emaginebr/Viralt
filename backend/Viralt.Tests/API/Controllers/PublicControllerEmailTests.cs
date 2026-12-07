using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Viralt.API.Controllers;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.DTO.Domain;
using Viralt.DTO.Email;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T015/T021/T026 (feature 010, contracts/api.md §2–§3) — the e-mail endpoints of
/// <see cref="PublicController"/>: <c>send-confirmation</c>, <c>confirm-email</c>,
/// <c>invite-friends</c> (1 to 5 e-mails, else 400), <c>complete-entry</c> of the types 50/51 and the
/// feature 010 part of <c>register</c> (language, welcome/confirmation e-mail, invite marked as
/// registered, send failure never changes the answer). Real services over <see cref="EmailFixture"/>.
/// </summary>
public class PublicControllerEmailTests : IDisposable
{
    private readonly EmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private static T Ok<T>(IActionResult result)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        return Assert.IsType<T>(ok.Value);
    }

    private static T Prop<T>(IActionResult result, string name)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        var property = ok.Value!.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
        Assert.NotNull(property);
        return (T)property!.GetValue(ok.Value)!;
    }

    private Task<IActionResult> Register(Campaign campaign, string email, string language = null, string referralToken = null, string name = "Bruno") =>
        _f.Controller.Register(new RegisterRequest
        {
            CampaignSlug = campaign.Slug,
            Name = name,
            Email = email,
            Language = language,
            ReferralToken = referralToken
        });

    private Client ClientByEmail(Campaign campaign, string email) =>
        _f.Context.Clients.Single(c => c.CampaignId == campaign.CampaignId && c.Email == email);

    // ---------- send-confirmation / confirm-email ----------

    [Fact]
    public async Task SendConfirmationAndConfirmEmail_ShouldConfirmAndCreditTheEntry()
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.ConfirmEmail, entries: 3);
        var client = _f.NewClient(campaign, "ana@example.com");

        var sent = Ok<EmailSendResult>(await _f.Controller.SendConfirmation(new SendConfirmationRequest { Token = client.Token }));
        var confirmed = Ok<ConfirmEmailResult>(await _f.Controller.ConfirmEmail(new ConfirmEmailRequest { Code = _f.LastCode() }));

        Assert.True(sent.Sucesso);
        Assert.True(confirmed.Sucesso);
        Assert.Equal(campaign.Slug, confirmed.CampaignSlug);
        Assert.Equal(3, confirmed.EntriesEarned);
        Assert.Equal(3, confirmed.TotalEntries);
        Assert.Single(_f.RowsOf(client, entry));
    }

    [Fact]
    public async Task SendConfirmation_ShouldAnswer200WithCodeAndRetryAfter_WhenRateLimited()
    {
        var campaign = _f.NewCampaign();
        var client = _f.NewClient(campaign, "ana@example.com");
        await _f.Controller.SendConfirmation(new SendConfirmationRequest { Token = client.Token });

        var result = Ok<EmailSendResult>(await _f.Controller.SendConfirmation(new SendConfirmationRequest { Token = client.Token }));

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, result.Code);
        Assert.InRange(result.RetryAfterSeconds!.Value, 1, 60);
    }

    [Fact]
    public async Task SendConfirmation_ShouldAnswerClientNotFound_WhenBodyIsEmpty()
    {
        var result = Ok<EmailSendResult>(await _f.Controller.SendConfirmation(null));

        Assert.Equal(EntryCompletionCodes.CLIENT_NOT_FOUND, result.Code);
    }

    [Fact]
    public async Task ConfirmEmail_ShouldAnswerInvalidLink_WhenBodyIsEmpty()
    {
        var result = Ok<ConfirmEmailResult>(await _f.Controller.ConfirmEmail(null));

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, result.Code);
    }

    [Fact]
    public void CompleteEntry_ShouldCreditConfirmEmail_WhenConfirmed_AndRefuseWhenNot()
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.ConfirmEmail, entries: 2);
        var confirmed = _f.NewClient(campaign, "ana@example.com", verified: true);
        var pending = _f.NewClient(campaign, "bia@example.com");

        var ok = Ok<EntryCompletionResult>(_f.Controller.CompleteEntry(new CompleteEntryRequest { Token = confirmed.Token, EntryId = entry.EntryId }));
        var refused = Ok<EntryCompletionResult>(_f.Controller.CompleteEntry(new CompleteEntryRequest { Token = pending.Token, EntryId = entry.EntryId }));

        Assert.True(ok.Sucesso);
        Assert.Equal(2, ok.EntriesEarned);
        Assert.False(refused.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, refused.Code);
    }

    [Fact]
    public void CompleteEntry_ShouldAnswerUseInviteForm_ForEmailInviteEntry()
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite);
        var client = _f.NewClient(campaign, "ana@example.com", verified: true);

        var result = Ok<EntryCompletionResult>(_f.Controller.CompleteEntry(new CompleteEntryRequest { Token = client.Token, EntryId = entry.EntryId }));

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.USE_INVITE_FORM, result.Code);
        Assert.Empty(_f.RowsOf(client, entry));
    }

    // ---------- invite-friends ----------

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task InviteFriends_ShouldAnswer400_WhenEmailCountIsOutOf1To5(int count)
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite);
        var client = _f.NewClient(campaign, "ana@example.com");

        var result = await _f.Controller.InviteFriends(new InviteFriendsRequest
        {
            Token = client.Token,
            EntryId = entry.EntryId,
            Emails = Enumerable.Range(1, count).Select(i => $"amigo{i}@example.com").ToList()
        });

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        var body = Assert.IsType<StatusResult>(bad.Value);
        Assert.False(body.Sucesso);
        Assert.Empty(_f.Attempts);
        Assert.Empty(_f.Context.EmailInvites);
    }

    [Fact]
    public async Task InviteFriends_ShouldAnswer400_WhenEmailsAreMissing()
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite);
        var client = _f.NewClient(campaign, "ana@example.com");

        var result = await _f.Controller.InviteFriends(new InviteFriendsRequest { Token = client.Token, EntryId = entry.EntryId });

        Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task InviteFriends_ShouldAnswerOkWithResults_WhenFiveEmailsAreSent()
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite, entries: 1);
        var client = _f.NewClient(campaign, "ana@example.com");

        var result = Ok<InviteFriendsResult>(await _f.Controller.InviteFriends(new InviteFriendsRequest
        {
            Token = client.Token,
            EntryId = entry.EntryId,
            Emails = Enumerable.Range(1, 5).Select(i => $"amigo{i}@example.com").ToList()
        }));

        Assert.True(result.Sucesso);
        Assert.Equal(5, result.Results.Count);
        Assert.All(result.Results, r => Assert.Equal(EmailInviteStatus.SENT, r.Status));
        Assert.Equal(5, result.EntriesEarned);
    }

    [Fact]
    public async Task InviteFriends_ShouldAnswerInvalidRequest_WhenBodyIsEmpty()
    {
        var result = Ok<InviteFriendsResult>(await _f.Controller.InviteFriends(null));

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.INVALID_REQUEST, result.Code);
    }

    // ---------- register ----------

    [Theory]
    [InlineData("en", "en")]
    [InlineData("ES", "es")]
    [InlineData("pt-BR", "pt")]
    [InlineData("fr", null)]
    [InlineData(null, null)]
    public async Task Register_ShouldStoreSupportedLanguageOnly(string language, string expected)
    {
        var campaign = _f.NewCampaign();

        var result = await Register(campaign, "bruno@example.com", language);

        Assert.True(Prop<bool>(result, "sucesso"));
        Assert.Equal(expected, ClientByEmail(campaign, "bruno@example.com").Language);
    }

    [Fact]
    public async Task Register_ShouldSendNoEmail_WhenWelcomeIsOffAndVerificationIsNotRequired()
    {
        var campaign = _f.NewCampaign();

        await Register(campaign, "bruno@example.com");

        Assert.Empty(_f.Attempts);
        Assert.Empty(_f.Context.EmailConfirmationTokens);
    }

    [Fact]
    public async Task Register_ShouldSendWelcomeInParticipantLanguage_WhenWelcomeIsOn()
    {
        var campaign = _f.NewCampaign(welcome: true, language: "es");

        await Register(campaign, "bruno@example.com", language: "en");

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.PARTICIPANT_WELCOME, EmailFixture.TemplateOf(mail));
        Assert.Contains("lang=\"en\"", mail.Html);
        Assert.DoesNotContain("confirm-email", mail.Html); // verification not required
    }

    [Fact]
    public async Task Register_ShouldStillSucceed_WhenTheEmailProviderFails()
    {
        var campaign = _f.NewCampaign(requireVerification: true, welcome: true);
        _f.FailWhen = _ => true;

        var result = await Register(campaign, "bruno@example.com");

        Assert.True(Prop<bool>(result, "sucesso"));
        Assert.Single(_f.Attempts);
        Assert.Empty(_f.Sent);
        Assert.Single(_f.Context.Clients.Where(c => c.CampaignId == campaign.CampaignId));
    }

    [Fact]
    public async Task Register_ShouldMarkInviteAsRegistered_WhenInvitedEmailRegisters()
    {
        var campaign = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite);
        var inviter = _f.NewClient(campaign, "ana@example.com");
        await _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = inviter.Token,
            EntryId = entry.EntryId,
            Emails = new List<string> { "bruno@example.com", "carla@example.com" }
        });

        // With another case and spaces, without the referral link.
        await Register(campaign, "  BRUNO@Example.com ");

        var bruno = ClientByEmail(campaign, "bruno@example.com");
        var invites = _f.Context.EmailInvites.OrderBy(i => i.Email).ToList();
        Assert.Equal(bruno.ClientId, invites[0].RegisteredClientId);
        Assert.Null(invites[1].RegisteredClientId);
    }

    [Fact]
    public async Task Register_ShouldNotTouchInvitesOfAnotherCampaign()
    {
        var campaign = _f.NewCampaign();
        var other = _f.NewCampaign();
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite);
        var inviter = _f.NewClient(campaign, "ana@example.com");
        await _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = inviter.Token,
            EntryId = entry.EntryId,
            Emails = new List<string> { "bruno@example.com" }
        });

        await Register(other, "bruno@example.com");

        Assert.Null(Assert.Single(_f.Context.EmailInvites).RegisteredClientId);
    }
}
