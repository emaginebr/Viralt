using Microsoft.Extensions.Options;
using Moq;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Billing;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T015 (feature 017, research R5, FR-015) — the "Viralt" line of the e-mail layout
/// (<c>{{#showViraltBadge}}</c> in <c>_layout.html</c>/<c>.txt</c>): participant e-mails show it only when the
/// plan of the campaign owner has the badge (Gratuito), organizer e-mails always show it, and without
/// <see cref="IPlanLimitService"/> (legacy wiring) the default is to show it. Real templates
/// (<see cref="EmailFixture"/>), only MailerSend is faked.
/// </summary>
public class EmailViraltBadgeTests : IDisposable
{
    private const string BadgeHtml = "Viralt: campanhas virais com sorteios, concursos e tarefas.";
    private const string BadgeText = "Viralt: campanhas virais com sorteios, concursos e tarefas.";
    private const long CampaignOwner = 1; // EmailFixture.NewCampaign → UserId = 1

    private readonly EmailFixture _f = new();
    private readonly Dictionary<long, PlanDefinition> _plans = new();

    public void Dispose() => _f.Dispose();

    private EmailNotificationService Sut(bool withPlans = true) => new(
        _f.Templates, _f.Mailer.Object, Options.Create(new FrontendSetting { BaseUrl = EmailFixture.BaseUrl }), null, null,
        withPlans
            ? new PlanLimitService(TestPlans.ServiceMock(id => _plans.TryGetValue(id, out var p) ? p : PlanCatalog.Free).Object,
                new Mock<Viralt.Infra.Interfaces.Repository.ICampaignRepository<Campaign>>().Object,
                new Mock<Viralt.Infra.Interfaces.Repository.IBrandRepository<Brand>>().Object,
                new Mock<Viralt.Infra.Interfaces.Repository.ITeamMemberRepository<TeamMember>>().Object)
            : null);

    private static void AssertBadge(MailerInfo mail, bool shown)
    {
        if (shown)
        {
            Assert.Contains(BadgeHtml, mail.Html);
            Assert.Contains(BadgeText, mail.Text);
        }
        else
        {
            Assert.DoesNotContain(BadgeHtml, mail.Html);
            Assert.DoesNotContain(BadgeText, mail.Text);
            Assert.DoesNotContain("{{", mail.Html);
            Assert.DoesNotContain("showViraltBadge", mail.Text);
        }
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, true)]
    [InlineData(PlanCatalog.BASIC, false)]
    [InlineData(PlanCatalog.BUSINESS, false)]
    [InlineData(PlanCatalog.ENTERPRISE, false)]
    public async Task FriendInvite_ShouldShowTheBadge_OnlyWhenTheOwnerPlanHasIt(string planKey, bool shown)
    {
        _plans[CampaignOwner] = PlanCatalog.Get(planKey);
        var campaign = _f.NewCampaign();
        var inviter = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        Assert.True(await Sut().SendFriendInviteAsync(inviter, campaign, "amigo@example.com"));

        AssertBadge(Assert.Single(_f.Sent), shown);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, true)]
    [InlineData(PlanCatalog.BUSINESS, false)]
    public async Task ParticipantConfirmation_ShouldFollowThePlanOfTheCampaignOwner(string planKey, bool shown)
    {
        _plans[CampaignOwner] = PlanCatalog.Get(planKey);
        var campaign = _f.NewCampaign(language: "en");
        var client = _f.NewClient(campaign, "ana@example.com");

        Assert.True(await Sut().SendParticipantConfirmationAsync(client, campaign, "code-123"));

        var mail = Assert.Single(_f.Sent);
        Assert.Equal(shown, mail.Text.Contains("Viralt: viral campaigns with giveaways, contests and tasks."));
    }

    [Fact]
    public async Task WinnerNotification_ShouldHideTheBadge_OnPaidPlans()
    {
        _plans[CampaignOwner] = PlanCatalog.Basic;
        var campaign = _f.NewCampaign();
        var client = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        await Sut().SendWinnerNotificationAsync(client, campaign, new Prize { PrizeId = 1, CampaignId = campaign.CampaignId, Title = "Kit" });

        AssertBadge(Assert.Single(_f.Sent), shown: false);
    }

    [Fact]
    public async Task ParticipantMail_ShouldShowTheBadge_WhenThereIsNoPlanLimitService()
    {
        var campaign = _f.NewCampaign();
        var inviter = _f.NewClient(campaign, "ana@example.com", name: "Ana");

        await Sut(withPlans: false).SendFriendInviteAsync(inviter, campaign, "amigo@example.com");

        AssertBadge(Assert.Single(_f.Sent), shown: true);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE)]
    [InlineData(PlanCatalog.ENTERPRISE)]
    public async Task OrganizerMail_ShouldAlwaysShowTheBadge(string planKey)
    {
        _plans[7] = PlanCatalog.Get(planKey);
        var user = new User { UserId = 7, Name = "Dona", Email = "dona@example.com" };

        Assert.True(await Sut().SendAccountWelcomeAsync(user, "code-123"));

        AssertBadge(Assert.Single(_f.Sent), shown: true);
    }
}
