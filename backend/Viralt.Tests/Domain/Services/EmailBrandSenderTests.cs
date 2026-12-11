using Microsoft.Extensions.Options;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T026 (feature 014, research R9) — participant e-mails of a campaign with a brand are sent as
/// <c>"{brand} via Viralt"</c> (address = <c>MailerSend__FromEmail</c>, so <c>From.Email</c> stays null),
/// reply to the brand contact e-mail and cite the brand in the text; without contact e-mail there is no
/// reply-to; legacy campaigns without brand and organizer e-mails keep the default sender. Wired as in
/// production by <see cref="EmailFixture"/> (only MailerSend is faked).
/// </summary>
public class EmailBrandSenderTests : IDisposable
{
    private readonly EmailFixture _f = new();

    public void Dispose() => _f.Dispose();

    private Brand AddBrand(string name = "Pontua", string contactEmail = "contato@pontua.app")
    {
        var brand = new Brand
        {
            UserId = 1, Name = name, Slug = "pontua", ContactEmail = contactEmail,
            WebsiteUrl = "https://pontua.app", CreatedAt = new DateTime(2026, 12, 1)
        };
        _f.Context.Brands.Add(brand);
        _f.Context.SaveChanges();
        return brand;
    }

    private Campaign BrandedCampaign(Brand brand, bool welcome = false, bool requireVerification = false)
    {
        var campaign = _f.NewCampaign(welcome: welcome, requireVerification: requireVerification, title: "Kit Verão",
            welcomeBody: welcome ? "Boa sorte!" : null);
        campaign.BrandId = brand.BrandId;
        _f.Context.SaveChanges();
        return campaign;
    }

    private static void AssertBrandSender(MailerInfo mail, string brandName, string replyTo)
    {
        Assert.NotNull(mail.From);
        Assert.Equal($"{brandName} via Viralt", mail.From.Name);
        Assert.Null(mail.From.Email); // filled by MailerSendAppService with MailerSend__FromEmail (verified domain)
        if (replyTo == null)
        {
            Assert.Null(mail.ReplyTo);
        }
        else
        {
            Assert.NotNull(mail.ReplyTo);
            Assert.Equal(replyTo, mail.ReplyTo.Email);
            Assert.Equal(brandName, mail.ReplyTo.Name);
        }
    }

    // ---------- each participant e-mail ----------

    [Fact]
    public async Task ParticipantConfirmation_ShouldBeSentAsTheBrand_WithReplyToTheContactEmail()
    {
        var campaign = BrandedCampaign(AddBrand());
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        Assert.True(await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "codigo-123"));

        var mail = Assert.Single(_f.SentWith(EmailTemplateIds.PARTICIPANT_CONFIRM_EMAIL));
        AssertBrandSender(mail, "Pontua", "contato@pontua.app");
        Assert.Contains("Kit Verão, de Pontua", mail.Text);
        Assert.Contains("Pontua", mail.Html);
    }

    [Fact]
    public async Task ParticipantWelcome_ShouldBeSentAsTheBrand_ThroughTheRegistrationFlow()
    {
        var campaign = BrandedCampaign(AddBrand(), welcome: true);
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        await _f.Confirmation.SendParticipantRegistrationEmailsAsync(client.ClientId);

        var mail = Assert.Single(_f.SentWith(EmailTemplateIds.PARTICIPANT_WELCOME));
        AssertBrandSender(mail, "Pontua", "contato@pontua.app");
        Assert.Contains("Mensagem de Pontua", mail.Text);
    }

    [Fact]
    public async Task FriendInvite_ShouldBeSentAsTheBrand()
    {
        var campaign = BrandedCampaign(AddBrand());
        var inviter = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        Assert.True(await _f.Notifications.SendFriendInviteAsync(inviter, campaign, "amigo@example.com"));

        var mail = Assert.Single(_f.SentWith(EmailTemplateIds.FRIEND_INVITE));
        AssertBrandSender(mail, "Pontua", "contato@pontua.app");
        Assert.Equal("amigo@example.com", Assert.Single(mail.To).Email);
        Assert.Contains(", de Pontua", mail.Text);
    }

    [Fact]
    public async Task WinnerNotification_ShouldBeSentAsTheBrand()
    {
        var campaign = BrandedCampaign(AddBrand());
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        await _f.Notifications.SendWinnerNotificationAsync(client, campaign, new Prize { Title = "Bicicleta" });

        var mail = Assert.Single(_f.SentWith(EmailTemplateIds.WINNER_NOTIFICATION));
        AssertBrandSender(mail, "Pontua", "contato@pontua.app");
        Assert.Contains("A equipe de Pontua", mail.Text);
    }

    // ---------- variations ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ParticipantEmail_ShouldHaveNoReplyTo_WhenTheBrandHasNoContactEmail(string contactEmail)
    {
        var campaign = BrandedCampaign(AddBrand(contactEmail: contactEmail));
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "codigo-123");

        AssertBrandSender(Assert.Single(_f.Sent), "Pontua", replyTo: null);
    }

    [Fact]
    public async Task ParticipantEmail_ShouldStripAngleBracketsFromTheSenderName()
    {
        var campaign = BrandedCampaign(AddBrand(name: "<Pontua>"));
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "codigo-123");

        var mail = Assert.Single(_f.Sent);
        Assert.Equal("Pontua via Viralt", mail.From.Name);
        Assert.DoesNotContain("<", mail.ReplyTo.Name);
    }

    [Fact]
    public async Task ParticipantEmail_ShouldLoadTheBrandFromTheRepository_WhenTheNavigationIsNotLoaded()
    {
        var brand = AddBrand();
        var stored = BrandedCampaign(brand);
        var client = _f.NewClient(stored, "ana@example.com");
        // Detached copy: only brand_id, no navigation (as read by repositories without Include).
        var campaign = new Campaign
        {
            CampaignId = stored.CampaignId, Title = stored.Title, Slug = stored.Slug, BrandId = brand.BrandId
        };
        var sut = new EmailNotificationService(_f.Templates, _f.Mailer.Object,
            Options.Create(new FrontendSetting { BaseUrl = EmailFixture.BaseUrl }), _f.NotificationLog, new BrandRepository(_f.Context));

        await sut.SendParticipantConfirmationAsync(client, campaign, "codigo-123");

        AssertBrandSender(Assert.Single(_f.Sent), "Pontua", "contato@pontua.app");
    }

    // ---------- no brand / organizer ----------

    [Fact]
    public async Task ParticipantEmail_ShouldKeepTheDefaultSender_ForALegacyCampaignWithoutBrand()
    {
        var campaign = _f.NewCampaign(title: "Kit Verão");
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Notifications.SendParticipantConfirmationAsync(client, campaign, "codigo-123");

        var mail = Assert.Single(_f.Sent);
        Assert.Null(mail.From);
        Assert.Null(mail.ReplyTo);
        Assert.DoesNotContain("Kit Verão, de", mail.Text);
        Assert.Contains("Kit Verão", mail.Text);
    }

    [Fact]
    public async Task WinnerNotification_ShouldKeepTheDefaultText_ForALegacyCampaignWithoutBrand()
    {
        var campaign = _f.NewCampaign(title: "Kit Verão");
        var client = _f.NewClient(campaign, "ana@example.com");

        await _f.Notifications.SendWinnerNotificationAsync(client, campaign, new Prize { Title = "Bicicleta" });

        var mail = Assert.Single(_f.Sent);
        Assert.Null(mail.From);
        Assert.Contains("Quem organiza a campanha", mail.Text);
    }

    [Fact]
    public async Task OrganizerEmail_ShouldNeverUseTheBrandSender()
    {
        AddBrand();
        var user = new User { UserId = 1, Name = "Organizadora", Email = "org@example.com" };

        Assert.True(await _f.Notifications.SendAccountConfirmationAsync(user, "codigo-org"));

        var mail = Assert.Single(_f.Sent);
        Assert.Null(mail.From);
        Assert.Null(mail.ReplyTo);
    }
}
