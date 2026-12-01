using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Context;

namespace Viralt.Tests.Helpers;

/// <summary>
/// In-memory <see cref="ViraltContext"/> (no PostgreSQL) seeded with two active campaigns and one
/// participant per campaign. Participant A has distinct secret <c>Token</c> and public
/// <c>ReferralToken</c>, which is what the referral contract tests rely on.
/// </summary>
public sealed class ReferralFixture : IDisposable
{
    public const string SlugX = "campanha-x";
    public const string SlugY = "campanha-y";
    public const string SecretTokenA = "secret-token-of-a-0000000000000000";
    public const string ReferralTokenA = "PUBLICCODEAA";
    public const string SecretTokenC = "secret-token-of-c-0000000000000000";
    public const string ReferralTokenC = "PUBLICCODECC";
    public const string EmailA = "ana@example.com";

    public ViraltContext Context { get; }
    public Campaign CampaignX { get; }
    public Campaign CampaignY { get; }
    public Client ClientA { get; }
    public Client ClientC { get; }
    public CampaignEntry EntryOfX { get; }
    public ClientEntry CompletedEntryOfA { get; }

    public ReferralFixture()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"viralt-tests-{Guid.NewGuid():N}")
            .Options;
        Context = new ViraltContext(options);

        CampaignX = new Campaign { UserId = 1, Title = "Campanha X", Slug = SlugX, Status = 2, IsPublished = true };
        CampaignY = new Campaign { UserId = 2, Title = "Campanha Y", Slug = SlugY, Status = 2, IsPublished = true };
        Context.Campaigns.AddRange(CampaignX, CampaignY);
        Context.SaveChanges();

        ClientA = new Client
        {
            CampaignId = CampaignX.CampaignId,
            Token = SecretTokenA,
            ReferralToken = ReferralTokenA,
            Name = "Ana",
            Email = EmailA,
            CreatedAt = new DateTime(2026, 11, 1),
            TotalEntries = 3
        };
        ClientC = new Client
        {
            CampaignId = CampaignY.CampaignId,
            Token = SecretTokenC,
            ReferralToken = ReferralTokenC,
            Name = "Carla",
            Email = "carla@example.com",
            CreatedAt = new DateTime(2026, 11, 1),
            TotalEntries = 5
        };
        Context.Clients.AddRange(ClientA, ClientC);

        EntryOfX = new CampaignEntry
        {
            CampaignId = CampaignX.CampaignId,
            EntryType = (int)EntryActionType.VisitPage,
            Title = "Visite nosso site",
            Entries = 2,
            TargetUrl = "https://exemplo.com"
        };
        Context.CampaignEntries.Add(EntryOfX);
        Context.SaveChanges();

        CompletedEntryOfA = new ClientEntry
        {
            ClientId = ClientA.ClientId,
            EntryId = EntryOfX.EntryId,
            Status = 1,
            EntriesEarned = 2,
            CompletedAt = new DateTime(2026, 11, 2)
        };
        Context.ClientEntries.Add(CompletedEntryOfA);
        Context.SaveChanges();
    }

    public void Dispose() => Context.Dispose();
}
