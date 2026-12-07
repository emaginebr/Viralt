using Microsoft.Extensions.Options;
using Moq;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T040 (feature 010, US6, research R3/R11) — <see cref="EmailNotificationService"/> and the
/// registration e-mails of <see cref="EmailConfirmationService"/>: <c>participant-welcome</c> with the
/// organizer's text escaped (a <c>&lt;b&gt;</c> stays literal) and plain in <c>bodyText</c>, empty
/// subject → default subject, confirmation block only when the campaign requires verification, a
/// single e-mail; participant language → campaign language → pt; <c>winner-notification</c> from the
/// template (failure propagates); missing configuration never throws from the <c>Send…</c> methods.
/// </summary>
public class EmailNotificationServiceTests : IDisposable
{
    private const string OrganizerText = "Olá <b>todos</b> & \"amigos\"\nSorteio dia 20/12";

    private readonly EmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private Campaign WelcomeCampaign(bool requireVerification = false, string subject = null, string language = null) =>
        _f.NewCampaign(requireVerification: requireVerification, welcome: true, welcomeSubject: subject,
            welcomeBody: OrganizerText, title: "Kit Verão & Praia", language: language);

    // ---------- participant-welcome ----------

    [Fact]
    public async Task Welcome_ShouldEscapeOrganizerTextInHtml_AndKeepItPlainInText()
    {
        var campaign = WelcomeCampaign();
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(client.ClientId);

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.PARTICIPANT_WELCOME, EmailFixture.TemplateOf(mail));
        Assert.Contains("Olá &lt;b&gt;todos&lt;/b&gt; &amp; &quot;amigos&quot;<br>", mail.Html);
        Assert.Contains("Sorteio dia 20/12", mail.Html);
        Assert.DoesNotContain("<b>todos</b>", mail.Html);
        Assert.Contains(OrganizerText, mail.Text);
        Assert.DoesNotContain("&lt;", mail.Text);
        Assert.Contains($"{EmailFixture.BaseUrl}/c/{campaign.Slug}?ref={client.ReferralToken}", mail.Text);
        Assert.DoesNotContain(client.Token, mail.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Welcome_ShouldUseDefaultSubject_WhenOrganizerSubjectIsEmpty(string subject)
    {
        var campaign = WelcomeCampaign(subject: subject);
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(client.ClientId);

        Assert.Equal("Inscrição feita na campanha Kit Verão & Praia", Assert.Single(_f.Sent).Subject);
    }

    [Fact]
    public async Task Welcome_ShouldUseOrganizerSubject_Trimmed()
    {
        var campaign = WelcomeCampaign(subject: "  Bem-vinda à <Promo> & cia  ");
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(client.ClientId);

        var mail = Assert.Single(_f.Sent);
        Assert.Equal("Bem-vinda à <Promo> & cia", mail.Subject);
        Assert.DoesNotContain("<Promo>", mail.Html);
    }

    [Fact]
    public async Task Welcome_ShouldCarryConfirmationBlock_OnlyWhenCampaignRequiresVerification()
    {
        var required = WelcomeCampaign(requireVerification: true);
        var optional = WelcomeCampaign(requireVerification: false);
        var a = _f.NewClient(required, "ana@example.com");
        var b = _f.NewClient(optional, "bia@example.com");

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(a.ClientId);
        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(b.ClientId);

        Assert.Equal(2, _f.Sent.Count);
        Assert.All(_f.Sent, m => Assert.Equal(EmailTemplateIds.PARTICIPANT_WELCOME, EmailFixture.TemplateOf(m)));
        var toA = _f.Sent.Single(m => m.To[0].Email == "ana@example.com");
        var toB = _f.Sent.Single(m => m.To[0].Email == "bia@example.com");
        Assert.Contains($"/c/{required.Slug}/confirm-email?code=", toA.Html);
        Assert.DoesNotContain("confirm-email", toB.Html);
        Assert.DoesNotContain("confirm-email", toB.Text);
        Assert.Single(_f.Context.EmailConfirmationTokens); // only for the campaign that requires it
    }

    [Fact]
    public async Task RegistrationEmails_ShouldNotSendConfirmation_WhenParticipantIsAlreadyVerified()
    {
        var required = WelcomeCampaign(requireVerification: true);
        var client = _f.NewClient(required, "ana@example.com", verified: true);

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(client.ClientId);

        var mail = Assert.Single(_f.Sent);
        Assert.DoesNotContain("confirm-email", mail.Html);
        Assert.Empty(_f.Context.EmailConfirmationTokens);
    }

    [Fact]
    public async Task RegistrationEmails_ShouldNeverThrow_WhenTheClientDoesNotExist()
    {
        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(424242);

        Assert.Empty(_f.Attempts);
    }

    // ---------- language ----------

    [Theory]
    [InlineData("en", "es", "en")]
    [InlineData(null, "es", "es")]
    [InlineData(null, "EN-us", "en")]
    [InlineData(null, null, "pt")]
    [InlineData("fr", "de", "pt")]
    [InlineData("fr", "es", "es")]
    public async Task Welcome_ShouldUseParticipantLanguage_ThenCampaign_ThenPortuguese(string clientLanguage, string campaignLanguage, string expected)
    {
        var campaign = WelcomeCampaign(language: campaignLanguage);
        var client = _f.NewClient(campaign, "ana@example.com", language: clientLanguage);

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(client.ClientId);

        var lang = expected == "pt" ? "pt-BR" : expected;
        Assert.Contains($"lang=\"{lang}\"", Assert.Single(_f.Sent).Html);
    }

    [Fact]
    public async Task ParticipantConfirmation_ShouldUseParticipantLanguage()
    {
        var campaign = _f.NewCampaign(language: "pt");
        var client = _f.NewClient(campaign, "ana@example.com", language: "es");

        Assert.True((await _f.Confirmation.SendParticipantConfirmationAsync(client.Token)).Sucesso);

        Assert.Contains("lang=\"es\"", Assert.Single(_f.Sent).Html);
    }

    [Fact]
    public async Task FriendInvite_ShouldUseTheInviterLanguage()
    {
        var campaign = _f.NewCampaign(language: "pt");
        var inviter = _f.NewClient(campaign, "ana@example.com", language: "en", name: "Ana");

        Assert.True(await _f.Notifications.SendFriendInviteAsync(inviter, campaign, "bia@example.com"));

        var mail = Assert.Single(_f.Sent);
        Assert.Contains("lang=\"en\"", mail.Html);
        Assert.Equal("bia@example.com", mail.To[0].Email);
        Assert.Equal("bia@example.com", mail.To[0].Name); // no name for the friend
    }

    // ---------- winner-notification ----------

    [Fact]
    public async Task Winner_ShouldUseTheTemplateInTheWinnerLanguage()
    {
        var campaign = _f.NewCampaign(title: "Kit Verão & Praia", language: "es");
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana");
        var prize = new Prize { Title = "Cadeira <de> praia" };

        await _f.Notifications.SendWinnerNotificationAsync(client, campaign, prize);

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(EmailTemplateIds.WINNER_NOTIFICATION, EmailFixture.TemplateOf(mail));
        Assert.Contains("lang=\"es\"", mail.Html);
        Assert.Contains("Cadeira &lt;de&gt; praia", mail.Html);
        Assert.Contains("Cadeira <de> praia", mail.Text);
        Assert.Contains("Kit Verão & Praia", mail.Subject);
        Assert.Null(mail.From); // sender comes from the MailerSend configuration
    }

    [Fact]
    public async Task Winner_ShouldRenderWithoutPrize()
    {
        var campaign = _f.NewCampaign(title: "Kit");
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Notifications.SendWinnerNotificationAsync(client, campaign, null);

        Assert.DoesNotContain("{{", Assert.Single(_f.Sent).Html);
    }

    [Fact]
    public async Task Winner_ShouldPropagateAndLog_WhenProviderFails()
    {
        var campaign = _f.NewCampaign(title: "Kit");
        var client = _f.NewClient(campaign, "ana@example.com");
        _f.FailWhen = _ => true;

        await Assert.ThrowsAsync<MailerSendException>(() => _f.Notifications.SendWinnerNotificationAsync(client, campaign, null));

        Assert.Contains(EmailTemplateIds.WINNER_NOTIFICATION, _f.NotificationLog.AllText);
    }

    // ---------- configuration and recipients ----------

    [Fact]
    public async Task Send_ShouldReturnFalseWithoutThrowing_WhenFrontendBaseUrlIsMissing()
    {
        var mailer = new Mock<IMailerSendAppService>();
        var log = new ListLogger<EmailNotificationService>();
        var sut = new EmailNotificationService(new EmailTemplateService(), mailer.Object,
            Options.Create(new FrontendSetting { BaseUrl = " " }), log);
        var user = new User { UserId = 5, Name = "Ana", Email = "ana@example.com" };

        var sent = await sut.SendAccountWelcomeAsync(user, "codigo-secreto");

        Assert.False(sent);
        mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Never);
        Assert.Contains("Frontend__BaseUrl", log.AllText);
        Assert.DoesNotContain("codigo-secreto", log.AllText);
    }

    [Fact]
    public async Task Send_ShouldReturnFalse_WhenRecipientHasNoEmail()
    {
        var campaign = _f.NewCampaign();
        var client = _f.NewClient(campaign, null);

        Assert.False(await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "codigo"));
        Assert.Empty(_f.Attempts);
    }

    [Fact]
    public async Task Send_ShouldStripAngleBracketsFromTheRecipientName()
    {
        var campaign = _f.NewCampaign();
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana <Admin>");

        await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "codigo");

        Assert.Equal("Ana Admin", Assert.Single(_f.Sent).To[0].Name);
    }

    [Fact]
    public async Task Send_ShouldTagTheTemplateId_AndEscapeTheCodeInTheLink()
    {
        var campaign = _f.NewCampaign();
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "a b/c");

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(new[] { EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL }, mail.Tags);
        Assert.Contains("confirm-email?code=a%20b%2Fc", mail.Text);
    }
}
