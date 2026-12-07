using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T021 (feature 010, US2, research R7/R8/R11, contracts/api.md §2 rule 4b) — campaign with
/// "Exigir confirmação de e-mail": <c>complete-entry</c>, <c>submit-entry</c> and <c>invite-friends</c>
/// refuse <c>EMAIL_NOT_CONFIRMED</c> until the participant confirms; the confirm-e-mail entry (50)
/// keeps its own rule; the registration sends the confirmation (inside the welcome when it is on);
/// the referral is credited only when the friend confirms, once; without the requirement nothing
/// changes; a mandatory 50 never blocks a participant without e-mail. Real services over
/// <see cref="EmailFixture"/>.
/// </summary>
public class EmailVerificationRequiredTests : IDisposable
{
    private readonly EmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private Task Register(Campaign campaign, string email, string referralToken = null) =>
        _f.Controller.Register(new RegisterRequest
        {
            CampaignSlug = campaign.Slug,
            Name = "Bruno",
            Email = email,
            ReferralToken = referralToken
        });

    private Client ClientByEmail(Campaign campaign, string email) =>
        _f.Context.Clients.Single(c => c.CampaignId == campaign.CampaignId && c.Email == email);

    private EntrySubmissionService SubmissionService(Mock<IImageAppService> storage) =>
        new(_f.Completion, _f.ClientEntries, _f.Clients, _f.Entries, _f.Campaigns, storage.Object, _f.Clock);

    // ---------- rule 4b ----------

    [Fact]
    public void CompleteEntry_ShouldRefuseEmailNotConfirmed_WhenCampaignRequiresVerification()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.VisitPage);
        var client = _f.NewClient(campaign, "ana@example.com");

        var result = _f.Completion.Complete(client.Token, entry.EntryId, null);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Mensagem));
        Assert.Empty(_f.RowsOf(client, entry));
    }

    [Fact]
    public void CompleteEntry_ShouldRefuseEmailNotConfirmed_EvenForMandatoryEntry()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.VisitPage, mandatory: true);
        var client = _f.NewClient(campaign, "ana@example.com");

        Assert.Equal(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, _f.Completion.Complete(client.Token, entry.EntryId, null).Code);
    }

    [Fact]
    public void CompleteEntry_ShouldStillRefuseClosedCampaignFirst_WhenCampaignRequiresVerification()
    {
        // Rule 4b comes right after "campaign open".
        var campaign = _f.NewCampaign(requireVerification: true, endTime: EmailFixture.Start.UtcDateTime.AddDays(-1));
        var entry = _f.AddEntry(campaign, EntryActionType.VisitPage);
        var client = _f.NewClient(campaign, "ana@example.com");

        Assert.Equal(EntryCompletionCodes.CAMPAIGN_CLOSED, _f.Completion.Complete(client.Token, entry.EntryId, null).Code);
    }

    [Fact]
    public void CompleteEntry_ShouldCredit_WhenParticipantConfirmed()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.VisitPage, entries: 2);
        var client = _f.NewClient(campaign, "ana@example.com", verified: true);

        var result = _f.Completion.Complete(client.Token, entry.EntryId, null);

        Assert.True(result.Sucesso);
        Assert.Equal(2, result.EntriesEarned);
    }

    [Fact]
    public async Task SubmitEntry_ShouldRefuseEmailNotConfirmedWithoutUploading_WhenCampaignRequiresVerification()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.UploadFile);
        entry.Instructions = "Envie uma foto";
        _f.Context.SaveChanges();
        var client = _f.NewClient(campaign, "ana@example.com");
        var storage = new Mock<IImageAppService>();

        var result = await SubmissionService(storage).SubmitAsync(client.Token, entry.EntryId,
            new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }), 4, null);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, result.Code);
        storage.Verify(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Empty(_f.RowsOf(client, entry));
    }

    [Fact]
    public async Task SubmitEntry_ShouldAccept_WhenParticipantConfirmed()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.UploadFile);
        var client = _f.NewClient(campaign, "ana@example.com", verified: true);
        var storage = new Mock<IImageAppService>();
        storage.Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ImageUploadResult { Key = "submissions/1/a.jpg", ContentType = "image/jpeg", Size = 4 });

        var result = await SubmissionService(storage).SubmitAsync(client.Token, entry.EntryId,
            new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }), 4, null);

        Assert.True(result.Sucesso, result.Code);
    }

    [Fact]
    public async Task InviteFriends_ShouldRefuseEmailNotConfirmed_WhenCampaignRequiresVerification()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.EmailInvite);
        var client = _f.NewClient(campaign, "ana@example.com");

        var result = await _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = client.Token,
            EntryId = entry.EntryId,
            Emails = new List<string> { "bia@example.com" }
        });

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.EMAIL_NOT_CONFIRMED, result.Code);
        Assert.Null(result.Results);
        Assert.Empty(_f.Attempts);
        Assert.Empty(_f.Context.EmailInvites);
    }

    // ---------- the confirm-e-mail entry (50) keeps its own rule ----------

    [Fact]
    public void CompleteEntry_ShouldApplyOwnRuleOfConfirmEmail_InsteadOfRule4b()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var entry = _f.AddEntry(campaign, EntryActionType.ConfirmEmail);
        var noEmail = _f.NewClient(campaign, null);
        var confirmed = _f.NewClient(campaign, "bia@example.com", verified: true);

        // Without e-mail the 50 answers its own EMAIL_REQUIRED (rule 4b would say EMAIL_NOT_CONFIRMED).
        Assert.Equal(EntryCompletionCodes.EMAIL_REQUIRED, _f.Completion.Complete(noEmail.Token, entry.EntryId, null).Code);
        Assert.True(_f.Completion.Complete(confirmed.Token, entry.EntryId, null).Sucesso);
    }

    [Fact]
    public async Task ConfirmEmail_ShouldCreditConfirmEmailEntry_WhenCampaignRequiresVerification()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var confirmEntry = _f.AddEntry(campaign, EntryActionType.ConfirmEmail, entries: 5, mandatory: true);
        var visit = _f.AddEntry(campaign, EntryActionType.VisitPage, entries: 1);
        await Register(campaign, "bruno@example.com");
        var client = ClientByEmail(campaign, "bruno@example.com");

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(_f.LastCode());

        Assert.True(result.Sucesso);
        Assert.Equal(5, result.EntriesEarned);
        Assert.Single(_f.RowsOf(client, confirmEntry));
        // The mandatory 50 is done: the other entries are open now.
        Assert.True(_f.Completion.Complete(client.Token, visit.EntryId, null).Sucesso);
    }

    // ---------- registration e-mails ----------

    [Fact]
    public async Task Register_ShouldSendOnlyTheConfirmationEmail_WhenVerificationIsRequiredAndWelcomeIsOff()
    {
        var campaign = _f.NewCampaign(requireVerification: true);

        await Register(campaign, "bruno@example.com");

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL, EmailFixture.TemplateOf(mail));
        Assert.Equal("bruno@example.com", Assert.Single(mail.To).Email);
        var token = Assert.Single(_f.Context.EmailConfirmationTokens);
        Assert.Equal(ClientByEmail(campaign, "bruno@example.com").ClientId, token.ClientId);
        Assert.Equal(EmailConfirmationService.HashCode(EmailFixture.CodeOf(mail)), token.TokenHash);
    }

    [Fact]
    public async Task Register_ShouldSendOneWelcomeWithTheConfirmationBlock_WhenVerificationIsRequiredAndWelcomeIsOn()
    {
        var campaign = _f.NewCampaign(requireVerification: true, welcome: true, welcomeBody: "Boa sorte!");

        await Register(campaign, "bruno@example.com");

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.PARTICIPANT_WELCOME, EmailFixture.TemplateOf(mail));
        var code = EmailFixture.CodeOf(mail);
        Assert.Contains($"/c/{campaign.Slug}/confirm-email?code={code}", mail.Html);
        Assert.Contains("Boa sorte!", mail.Text);

        // The link of the welcome confirms the participant.
        Assert.True((await _f.Confirmation.ConfirmParticipantEmailAsync(code)).Sucesso);
    }

    [Fact]
    public async Task Register_ShouldCountTheAutomaticLinkForTheOnePerMinuteLimit()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        await Register(campaign, "bruno@example.com");
        var client = ClientByEmail(campaign, "bruno@example.com");

        var result = await _f.Confirmation.SendParticipantConfirmationAsync(client.Token);

        Assert.Equal(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, result.Code);
        Assert.Single(_f.Sent);
    }

    [Fact]
    public async Task Register_ShouldSendNoEmail_WhenParticipantHasNoEmail()
    {
        var campaign = _f.NewCampaign(requireVerification: true, welcome: true);

        await Register(campaign, null);

        Assert.Empty(_f.Attempts);
    }

    // ---------- deferred referral (R8) ----------

    [Fact]
    public async Task Register_ShouldDeferReferralCredit_UntilTheFriendConfirms_AndCreditItOnce()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var referEntry = _f.AddEntry(campaign, EntryActionType.ReferAFriend, entries: 5);
        var referrer = _f.NewClient(campaign, "ana@example.com", verified: true, totalEntries: 1);

        await Register(campaign, "bruno@example.com", referrer.ReferralToken);

        var referral = Assert.Single(_f.Context.Referrals);
        Assert.Null(referral.EntryId);
        Assert.Equal(0, referral.BonusEntriesAwarded);
        Assert.Equal(1, _f.Reload(referrer).TotalEntries);
        Assert.Empty(_f.RowsOf(referrer, referEntry));

        var friend = ClientByEmail(campaign, "bruno@example.com");
        Assert.True((await _f.Confirmation.ConfirmParticipantEmailAsync(_f.LastCode())).Sucesso);

        _f.Context.Entry(referral).Reload();
        Assert.Equal(referEntry.EntryId, referral.EntryId);
        Assert.Equal(5, referral.BonusEntriesAwarded);
        Assert.Equal(6, _f.Reload(referrer).TotalEntries);
        Assert.Single(_f.RowsOf(referrer, referEntry));

        // A later valid link of the same friend does not credit the referral again.
        var again = await _f.Confirmation.CreateTokenAsync(EmailConfirmationPurpose.Participant, friend.ClientId, friend.Email);
        Assert.True((await _f.Confirmation.ConfirmParticipantEmailAsync(again)).Sucesso);
        Assert.Equal(6, _f.Reload(referrer).TotalEntries);
        Assert.Single(_f.RowsOf(referrer, referEntry));
    }

    [Fact]
    public async Task ConfirmEmail_ShouldNotCreditReferral_WhenTheReferrerIsNotConfirmed()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var referEntry = _f.AddEntry(campaign, EntryActionType.ReferAFriend, entries: 5);
        var referrer = _f.NewClient(campaign, "ana@example.com", verified: false);
        await Register(campaign, "bruno@example.com", referrer.ReferralToken);

        Assert.True((await _f.Confirmation.ConfirmParticipantEmailAsync(_f.LastCode())).Sucesso);

        // SC-004: an unconfirmed participant of a campaign that requires verification earns nothing.
        Assert.Equal(0, _f.Reload(referrer).TotalEntries);
        Assert.Empty(_f.RowsOf(referrer, referEntry));
    }

    [Fact]
    public async Task ConfirmEmail_ShouldNotCreditReferral_WhenTheLinkIsInvalid()
    {
        var campaign = _f.NewCampaign(requireVerification: true);
        var referEntry = _f.AddEntry(campaign, EntryActionType.ReferAFriend, entries: 5);
        var referrer = _f.NewClient(campaign, "ana@example.com", verified: true);
        await Register(campaign, "bruno@example.com", referrer.ReferralToken);
        _f.Clock.Advance(TimeSpan.FromHours(25));

        var result = await _f.Confirmation.ConfirmParticipantEmailAsync(_f.LastCode());

        Assert.Equal(EntryCompletionCodes.CONFIRMATION_LINK_EXPIRED, result.Code);
        Assert.Empty(_f.RowsOf(referrer, referEntry));
        Assert.Null(Assert.Single(_f.Context.Referrals).EntryId);
    }

    // ---------- without the requirement nothing changes ----------

    [Fact]
    public async Task WithoutRequirement_ShouldCreditReferralAtRegistration_AndLetUnconfirmedParticipantsComplete()
    {
        var campaign = _f.NewCampaign(requireVerification: false);
        var referEntry = _f.AddEntry(campaign, EntryActionType.ReferAFriend, entries: 5);
        var visit = _f.AddEntry(campaign, EntryActionType.VisitPage, entries: 2);
        var invite = _f.AddEntry(campaign, EntryActionType.EmailInvite, entries: 1);
        var referrer = _f.NewClient(campaign, "ana@example.com");

        await Register(campaign, "bruno@example.com", referrer.ReferralToken);

        Assert.Equal(5, _f.Reload(referrer).TotalEntries);
        Assert.Single(_f.RowsOf(referrer, referEntry));
        Assert.Empty(_f.Attempts); // no welcome, no confirmation

        var friend = ClientByEmail(campaign, "bruno@example.com");
        Assert.False(friend.EmailVerified);
        Assert.True(_f.Completion.Complete(friend.Token, visit.EntryId, null).Sucesso);
        var invited = await _f.InviteService.InviteAsync(new InviteFriendsRequest
        {
            Token = friend.Token,
            EntryId = invite.EntryId,
            Emails = new List<string> { "carla@example.com" }
        });
        Assert.True(invited.Sucesso);
    }

    // ---------- mandatory 50 and participants without e-mail ----------

    [Fact]
    public void MandatoryConfirmEmail_ShouldNotBlockOtherEntries_ForParticipantWithoutEmail()
    {
        var campaign = _f.NewCampaign();
        _f.AddEntry(campaign, EntryActionType.ConfirmEmail, mandatory: true);
        var visit = _f.AddEntry(campaign, EntryActionType.VisitPage, entries: 2);
        var noEmail = _f.NewClient(campaign, null);

        var result = _f.Completion.Complete(noEmail.Token, visit.EntryId, null);

        Assert.True(result.Sucesso, result.Code);
    }

    [Fact]
    public void MandatoryConfirmEmail_ShouldBlockOtherEntries_ForParticipantWithEmailNotConfirmed()
    {
        var campaign = _f.NewCampaign();
        _f.AddEntry(campaign, EntryActionType.ConfirmEmail, mandatory: true);
        var visit = _f.AddEntry(campaign, EntryActionType.VisitPage, entries: 2);
        var client = _f.NewClient(campaign, "ana@example.com");

        var result = _f.Completion.Complete(client.Token, visit.EntryId, null);

        Assert.Equal(EntryCompletionCodes.MANDATORY_PENDING, result.Code);
    }

    [Fact]
    public void MandatoryConfirmEmail_ShouldNotBlockReferralCredit_ForReferrerWithoutEmail()
    {
        var campaign = _f.NewCampaign();
        _f.AddEntry(campaign, EntryActionType.ConfirmEmail, mandatory: true);
        var referEntry = _f.AddEntry(campaign, EntryActionType.ReferAFriend, entries: 4);
        var referrer = _f.NewClient(campaign, null);
        var friend = _f.NewClient(campaign, "bruno@example.com");
        var referral = new Referral
        {
            CampaignId = campaign.CampaignId,
            ReferrerClientId = referrer.ClientId,
            ReferredClientId = friend.ClientId,
            CreatedAt = EmailFixture.Start.UtcDateTime
        };
        _f.Context.Referrals.Add(referral);
        _f.Context.SaveChanges();

        var points = _f.Completion.CreditReferral(referrer.ClientId, campaign.CampaignId, referral.ReferralId);

        Assert.Equal(4, points);
        Assert.Single(_f.RowsOf(referrer, referEntry));
    }
}
