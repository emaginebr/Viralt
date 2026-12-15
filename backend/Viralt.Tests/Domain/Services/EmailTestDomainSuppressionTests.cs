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
/// T005/T006 (feature 020, research R5): outside production, e-mails addressed to
/// <c>@{Testing:EmailDomain}</c> never reach MailerSend; the caller still sees success and the log has
/// the template id but never the address. In production (or without settings) everything is sent.
/// </summary>
public class EmailTestDomainSuppressionTests
{
    private const string TestEmail = "owner-1@e2e.viralt.test";

    private readonly Mock<IMailerSendAppService> _mailer = new();
    private readonly ListLogger<EmailNotificationService> _log = new();

    public EmailTestDomainSuppressionTests()
    {
        _mailer.Setup(m => m.SendMail(It.IsAny<MailerInfo>())).ReturnsAsync(new MailerSendResult());
    }

    private EmailNotificationService CreateSut(string stage, bool withSettings = true) =>
        new(new EmailTemplateService(), _mailer.Object,
            Options.Create(new FrontendSetting { BaseUrl = "https://app.viralt.test" }), _log,
            deployment: withSettings ? Options.Create(new DeploymentSettings { Stage = stage }) : null,
            testing: withSettings ? Options.Create(new TestingSettings()) : null);

    private static User NewUser(string email) => new() { UserId = 9, Name = "Owner", Email = email };

    [Theory]
    [InlineData("Homologation")]
    [InlineData("Development")]
    public async Task Send_ShouldSuppressTheTestDomain_OutsideProduction(string stage)
    {
        var sent = await CreateSut(stage).SendAccountConfirmationAsync(NewUser(TestEmail), "code-1");

        Assert.True(sent);
        _mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Never);
        Assert.Contains(_log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Information
                                           && e.Message.Contains("suppressed for test domain")
                                           && e.Message.Contains("account-confirm-email"));
        Assert.DoesNotContain(TestEmail, _log.AllText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("code-1", _log.AllText);
    }

    [Fact]
    public async Task Send_ShouldSuppressTheTestDomain_IgnoringCase()
    {
        var sent = await CreateSut("Homologation").SendAccountWelcomeAsync(NewUser("Owner-1@E2E.VIRALT.TEST"), "code");

        Assert.True(sent);
        _mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Never);
    }

    [Fact]
    public async Task Send_ShouldSendOtherDomains_OutsideProduction()
    {
        var sent = await CreateSut("Homologation").SendAccountConfirmationAsync(NewUser("ana@example.com"), "code");

        Assert.True(sent);
        _mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Once);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData(null)]
    [InlineData("whatever")]
    public async Task Send_ShouldSendTheTestDomain_InProduction(string stage)
    {
        await CreateSut(stage).SendAccountConfirmationAsync(NewUser(TestEmail), "code");

        _mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Once);
    }

    [Fact]
    public async Task Send_ShouldSendTheTestDomain_WithoutSettings()
    {
        await CreateSut(null, withSettings: false).SendAccountConfirmationAsync(NewUser(TestEmail), "code");

        _mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Once);
    }

    [Fact]
    public async Task WinnerNotification_ShouldBeSuppressedToo_OutsideProduction()
    {
        var campaign = new Campaign { CampaignId = 3, Title = "Sorteio", Slug = "sorteio", Language = "pt" };
        var client = new Client { ClientId = 4, CampaignId = 3, Name = "Bia", Email = "bia@e2e.viralt.test" };

        await CreateSut("Homologation").SendWinnerNotificationAsync(client, campaign, new Prize { Title = "Kit" });

        _mailer.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Never);
        Assert.DoesNotContain("bia@e2e.viralt.test", _log.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IsSuppressed_ShouldRequireEveryRecipientInTheTestDomain()
    {
        var sut = CreateSut("Homologation");
        MailerInfo Mail(params string[] to) => new() { To = to.Select(e => new MailerRecipientInfo { Email = e }).ToList() };

        Assert.True(sut.IsSuppressed(Mail(TestEmail)));
        Assert.False(sut.IsSuppressed(Mail(TestEmail, "ana@example.com")));
        Assert.False(sut.IsSuppressed(Mail()));
        Assert.False(sut.IsSuppressed(null));
    }
}
