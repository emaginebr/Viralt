using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Controllers;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.Campaign;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;

namespace Viralt.Tests.Helpers;

/// <summary>
/// Feature 010 — the participant e-mail flows wired as in production: real repositories over an
/// in-memory <see cref="ViraltContext"/>, real <see cref="EntryCompletionService"/>,
/// <see cref="EmailConfirmationService"/>, <see cref="EmailInviteService"/>,
/// <see cref="EmailNotificationService"/> and <see cref="EmailTemplateService"/> (embedded templates),
/// and the <see cref="PublicController"/>. Only the MailerSend provider is faked: every accepted
/// e-mail goes to <see cref="Sent"/>, every attempt to <see cref="Attempts"/>, and
/// <see cref="FailWhen"/> makes the provider throw <see cref="MailerSendException"/>.
/// </summary>
public sealed class EmailFixture : IDisposable
{
    public const string BaseUrl = "https://app.viralt.test";
    public const string SaoPaulo = "America/Sao_Paulo";

    // 2026-12-07 15:00 UTC = 12:00 in São Paulo.
    public static readonly DateTimeOffset Start = new(2026, 12, 7, 15, 0, 0, TimeSpan.Zero);

    private int _sequence;

    public ViraltContext Context { get; }
    public FixedTimeProvider Clock { get; } = new(Start);
    public MemoryCache Cache { get; } = new(new MemoryCacheOptions());
    public Mock<IMailerSendAppService> Mailer { get; } = new();
    public List<MailerInfo> Sent { get; } = new();
    public List<MailerInfo> Attempts { get; } = new();
    /// <summary>When it returns true for a message, the provider throws (HTTP 500).</summary>
    public Func<MailerInfo, bool> FailWhen { get; set; } = _ => false;

    public ListLogger<EmailNotificationService> NotificationLog { get; } = new();
    public ListLogger<EmailConfirmationService> ConfirmationLog { get; } = new();
    public ListLogger<EmailInviteService> InviteLog { get; } = new();

    public ClientRepository Clients { get; }
    public CampaignRepository Campaigns { get; }
    public CampaignEntryRepository Entries { get; }
    public ClientEntryRepository ClientEntries { get; }
    public ReferralRepository Referrals { get; }
    public EmailConfirmationTokenRepository Tokens { get; }
    public EmailInviteRepository Invites { get; }

    public EmailTemplateService Templates { get; }
    public EntryCompletionService Completion { get; }
    public EmailNotificationService Notifications { get; }
    public EmailConfirmationService Confirmation { get; }
    public EmailInviteService InviteService { get; }
    public PublicController Controller { get; }

    public EmailFixture()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"viralt-email-{Guid.NewGuid():N}")
            .Options;
        Context = new ViraltContext(options);

        Mailer
            .Setup(m => m.SendMail(It.IsAny<MailerInfo>()))
            .Returns<MailerInfo>(mail =>
            {
                Attempts.Add(mail);
                if (FailWhen(mail))
                    return Task.FromException<MailerSendResult>(
                        new MailerSendException("MailerSend: HTTP 500", HttpStatusCode.InternalServerError));
                Sent.Add(mail);
                return Task.FromResult(new MailerSendResult { MessageId = "msg-" + Sent.Count });
            });

        Clients = new ClientRepository(Context);
        Campaigns = new CampaignRepository(Context);
        Entries = new CampaignEntryRepository(Context);
        ClientEntries = new ClientEntryRepository(Context);
        Referrals = new ReferralRepository(Context);
        Tokens = new EmailConfirmationTokenRepository(Context);
        Invites = new EmailInviteRepository(Context);

        Templates = new EmailTemplateService(Options.Create(new FrontendSetting { BaseUrl = BaseUrl }));
        Completion = new EntryCompletionService(Clients, Entries, Campaigns, ClientEntries, Clock, Cache);
        Notifications = new EmailNotificationService(Templates, Mailer.Object,
            Options.Create(new FrontendSetting { BaseUrl = BaseUrl }), NotificationLog);
        Confirmation = new EmailConfirmationService(Tokens, Clients, Campaigns, Entries, Referrals, Completion,
            Notifications, Cache, Clock, ConfirmationLog);
        InviteService = new EmailInviteService(Completion, Invites, Clients, Notifications, Clock, InviteLog);

        Controller = new PublicController(
            new ClientService(Clients, Campaigns),
            new CampaignService(Campaigns, new BrandRepository(Context), Entries, new UserRepository(Context), new Mock<IImageAppService>().Object,
                new Mock<ICampaignImageCleanupService>().Object, new CampaignValidator(), TestPlans.Unlimited()),
            new ReferralService(Referrals, Clients),
            Completion,
            new Mock<ICampaignViewRepository<CampaignView>>().Object,
            Campaigns,
            new Mock<ISubmissionService>().Object,
            Confirmation,
            InviteService);
    }

    public void Dispose()
    {
        Context.Dispose();
        Cache.Dispose();
    }

    // ---------- data ----------

    public Campaign NewCampaign(
        bool requireVerification = false,
        bool welcome = false,
        string language = null,
        string welcomeSubject = null,
        string welcomeBody = null,
        string title = null,
        DateTime? endTime = null)
    {
        var slug = "campanha-" + (++_sequence);
        var campaign = new Campaign
        {
            UserId = 1,
            Title = title ?? "Campanha " + _sequence,
            Slug = slug,
            Status = 2,
            IsPublished = true,
            Timezone = SaoPaulo,
            RequireEmailVerification = requireVerification,
            WelcomeEmailEnabled = welcome,
            WelcomeEmailSubject = welcomeSubject,
            WelcomeEmailBody = welcomeBody,
            Language = language,
            EndTime = endTime
        };
        Context.Campaigns.Add(campaign);
        Context.SaveChanges();
        return campaign;
    }

    public Client NewClient(Campaign campaign, string email, bool verified = false, string language = null,
        string name = null, int totalEntries = 0)
    {
        var n = ++_sequence;
        var client = new Client
        {
            CampaignId = campaign.CampaignId,
            Token = $"secret-token-{n:D4}-0000000000000000",
            ReferralToken = $"PUBLIC{n:D6}",
            Name = name ?? (email == null ? "Sem e-mail" : "Participante " + n),
            Email = email,
            EmailVerified = verified,
            Language = language,
            CreatedAt = new DateTime(2026, 12, 1),
            TotalEntries = totalEntries,
            Status = 1
        };
        Context.Clients.Add(client);
        Context.SaveChanges();
        return client;
    }

    public CampaignEntry AddEntry(Campaign campaign, EntryActionType type, int entries = 3, bool mandatory = false,
        int? referralLimit = null)
    {
        var entry = new CampaignEntry
        {
            CampaignId = campaign.CampaignId,
            EntryType = (int)type,
            Title = "Tarefa " + type,
            Entries = entries,
            Mandatory = mandatory,
            ReferralLimit = referralLimit,
            TargetUrl = EntryActionTypes.IsLink((int)type) ? "https://exemplo.com" : null,
            SortOrder = ++_sequence
        };
        Context.CampaignEntries.Add(entry);
        Context.SaveChanges();
        return entry;
    }

    public Client Reload(Client client)
    {
        Context.Entry(client).Reload();
        return client;
    }

    public List<ClientEntry> RowsOf(Client client, CampaignEntry entry) =>
        Context.ClientEntries.Where(c => c.ClientId == client.ClientId && c.EntryId == entry.EntryId).ToList();

    // ---------- e-mails ----------

    /// <summary>Template id sent as the MailerSend tag.</summary>
    public static string TemplateOf(MailerInfo mail) => mail.Tags?.FirstOrDefault();

    public List<MailerInfo> SentWith(string templateId) => Sent.Where(m => TemplateOf(m) == templateId).ToList();

    /// <summary>Code of the confirmation link (<c>…/confirm-email?code=…</c>) of the text version.</summary>
    public static string CodeOf(MailerInfo mail)
    {
        var match = Regex.Match(mail.Text ?? string.Empty, @"confirm-email\?code=([A-Za-z0-9_\-%]+)");
        Assert.True(match.Success, "The e-mail has no confirmation link.");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    public string LastCode() => CodeOf(Sent.Last());
}
