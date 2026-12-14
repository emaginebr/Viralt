using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Infra.Repository;

/// <summary>
/// T009 (feature 018, research R5) — the aggregate queries of the dashboard over EFCore.InMemory
/// (<see cref="ReferralFixture"/>: campaign X of owner 1 with Ana (3 points) and an approved completion of
/// <c>EntryOfX</c> worth 2 on 2026-11-02; campaign Y of owner 2 with Carla (5 points)): disqualified participants and
/// pending/rejected completions are never counted, the period start is inclusive and other campaigns stay out.
/// </summary>
public class DashboardRepositoryTests : IDisposable
{
    private readonly ReferralFixture _db = new();
    private readonly CampaignRepository _campaigns;
    private readonly ClientRepository _clients;
    private readonly CampaignEntryRepository _entries;
    private readonly ReferralRepository _referrals;

    public DashboardRepositoryTests()
    {
        _campaigns = new CampaignRepository(_db.Context);
        _clients = new ClientRepository(_db.Context);
        _entries = new CampaignEntryRepository(_db.Context);
        _referrals = new ReferralRepository(_db.Context);
    }

    public void Dispose() => _db.Dispose();

    private long X => _db.CampaignX.CampaignId;
    private long Y => _db.CampaignY.CampaignId;

    private Client AddClient(string name, DateTime createdAt, bool disqualified = false, long? campaignId = null, int points = 0)
    {
        var client = new Client
        {
            CampaignId = campaignId ?? X,
            Token = $"secret-{name}-{Guid.NewGuid():N}",
            ReferralToken = name.ToUpperInvariant(),
            Name = name,
            Email = $"{name}@example.com",
            CreatedAt = createdAt,
            IsDisqualified = disqualified,
            TotalEntries = points
        };
        _db.Context.Clients.Add(client);
        _db.Context.SaveChanges();
        return client;
    }

    private CampaignEntry AddEntry(int type, int points, long? campaignId = null)
    {
        var entry = new CampaignEntry
        {
            CampaignId = campaignId ?? X,
            EntryType = type,
            Title = $"Tarefa {type}",
            Entries = points,
            TargetUrl = "https://exemplo.com"
        };
        _db.Context.CampaignEntries.Add(entry);
        _db.Context.SaveChanges();
        return entry;
    }

    private void AddCompletion(Client client, CampaignEntry entry, DateTime completedAt, int status = 1)
    {
        _db.Context.ClientEntries.Add(new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = status,
            EntriesEarned = entry.Entries,
            CompletedAt = completedAt
        });
        _db.Context.SaveChanges();
    }

    // ---------- ListSummariesByOwners ----------

    [Fact]
    public void ListSummariesByOwners_ShouldReturnOnlyTheCampaignsOfTheOwners()
    {
        _db.CampaignX.ViewCount = 42;
        _db.Context.SaveChanges();

        var own = _campaigns.ListSummariesByOwners(new long[] { 1 });
        var both = _campaigns.ListSummariesByOwners(new long[] { 1, 2 });
        var none = _campaigns.ListSummariesByOwners(new long[] { 99 });

        var row = Assert.Single(own);
        Assert.Equal((X, "Campanha X", ReferralFixture.SlugX, 2, 42L), row);
        Assert.Equal(new[] { X, Y }.OrderBy(i => i), both.Select(c => c.CampaignId).OrderBy(i => i));
        Assert.Empty(none);
    }

    // ---------- SummarizeByCampaigns ----------

    [Fact]
    public void SummarizeByCampaigns_ShouldExcludeTheDisqualified()
    {
        AddClient("bruno", new DateTime(2026, 11, 3), points: 4);
        AddClient("dani", new DateTime(2026, 11, 3), disqualified: true, points: 100);

        var summary = _clients.SummarizeByCampaigns(new[] { X }).ToDictionary(s => s.CampaignId);

        Assert.Single(summary);
        Assert.Equal(2, summary[X].Participants);
        Assert.Equal(7, summary[X].Points); // Ana 3 + Bruno 4
    }

    [Fact]
    public void SummarizeByCampaigns_ShouldNotReturnCampaignsOutsideTheList()
    {
        var summary = _clients.SummarizeByCampaigns(new[] { Y });

        var row = Assert.Single(summary);
        Assert.Equal((Y, 1, 5L), row);
    }

    // ---------- ListCreatedAtByCampaigns ----------

    [Fact]
    public void ListCreatedAtByCampaigns_ShouldReturnValidRegistrationsSinceTheStart_Inclusive()
    {
        var since = new DateTime(2026, 11, 5, 3, 0, 0);
        AddClient("antes", new DateTime(2026, 11, 5, 2, 59, 59));
        AddClient("limite", since);
        AddClient("depois", new DateTime(2026, 11, 6));
        AddClient("desq", new DateTime(2026, 11, 6), disqualified: true);
        AddClient("outra", new DateTime(2026, 11, 6), campaignId: Y);

        var rows = _clients.ListCreatedAtByCampaigns(new[] { X }, since);

        Assert.Equal(new[] { since, new DateTime(2026, 11, 6) }, rows.Select(r => r.CreatedAt).OrderBy(d => d));
        Assert.All(rows, r => Assert.Equal(X, r.CampaignId));
    }

    // ---------- SummarizeApprovedCompletionsByType ----------

    [Fact]
    public void SummarizeByType_ShouldCountOnlyApprovedCompletionsOfValidParticipants_SinceTheStart()
    {
        var since = new DateTime(2026, 11, 2);
        var upload = AddEntry((int)EntryActionType.UploadFile, 5);
        var bruno = AddClient("bruno", new DateTime(2026, 11, 2));
        var dani = AddClient("dani", new DateTime(2026, 11, 2), disqualified: true);
        AddCompletion(bruno, upload, new DateTime(2026, 11, 3), status: 1);
        AddCompletion(_db.ClientA, upload, new DateTime(2026, 11, 3), status: 2); // pending
        AddCompletion(_db.ClientA, upload, new DateTime(2026, 11, 4), status: 3); // rejected
        AddCompletion(dani, upload, new DateTime(2026, 11, 3), status: 1);       // disqualified
        AddCompletion(_db.ClientA, upload, new DateTime(2026, 11, 1), status: 1); // before the period

        var rows = _entries.SummarizeApprovedCompletionsByType(new[] { X }, since)
            .ToDictionary(r => r.EntryType);

        Assert.Equal((int)EntryActionType.UploadFile, rows[(int)EntryActionType.UploadFile].EntryType);
        Assert.Equal(1, rows[(int)EntryActionType.UploadFile].Completions);
        Assert.Equal(5, rows[(int)EntryActionType.UploadFile].Points);
        Assert.Equal(1, rows[(int)EntryActionType.UploadFile].Participants);
        Assert.Equal(1, rows[(int)EntryActionType.UploadFile].Campaigns);
        // the fixture completion (2026-11-02, inclusive start) is counted under VisitPage
        Assert.Equal(1, rows[(int)EntryActionType.VisitPage].Completions);
    }

    [Fact]
    public void SummarizeByType_ShouldGroupTheSameTypeAcrossCampaigns()
    {
        var visitY = AddEntry((int)EntryActionType.VisitPage, 3, campaignId: Y);
        AddCompletion(_db.ClientC, visitY, new DateTime(2026, 11, 3));

        var row = Assert.Single(_entries.SummarizeApprovedCompletionsByType(new[] { X, Y }, new DateTime(2026, 11, 1)));

        Assert.Equal(((int)EntryActionType.VisitPage, 2, 5L, 2, 2), row);
    }

    [Fact]
    public void SummarizeByType_ShouldIgnoreOtherCampaigns()
    {
        var visitY = AddEntry((int)EntryActionType.VisitPage, 3, campaignId: Y);
        AddCompletion(_db.ClientC, visitY, new DateTime(2026, 11, 3));

        Assert.Empty(_entries.SummarizeApprovedCompletionsByType(new[] { 987654L }, new DateTime(2026, 11, 1)));
        Assert.Equal(1, Assert.Single(_entries.SummarizeApprovedCompletionsByType(new[] { Y }, new DateTime(2026, 11, 1))).Completions);
    }

    // ---------- CountByCampaigns ----------

    [Fact]
    public void CountByCampaigns_ShouldCountTheReferralsOfTheCampaigns()
    {
        var bruno = AddClient("bruno", new DateTime(2026, 11, 3));
        var edu = AddClient("edu", new DateTime(2026, 11, 3));
        var fabi = AddClient("fabi", new DateTime(2026, 11, 3), campaignId: Y);
        _db.Context.Referrals.AddRange(
            new Referral { CampaignId = X, ReferrerClientId = _db.ClientA.ClientId, ReferredClientId = bruno.ClientId, CreatedAt = new DateTime(2026, 11, 3) },
            new Referral { CampaignId = X, ReferrerClientId = _db.ClientA.ClientId, ReferredClientId = edu.ClientId, CreatedAt = new DateTime(2026, 11, 3) },
            new Referral { CampaignId = Y, ReferrerClientId = _db.ClientC.ClientId, ReferredClientId = fabi.ClientId, CreatedAt = new DateTime(2026, 11, 3) });
        _db.Context.SaveChanges();

        Assert.Equal(2, _referrals.CountByCampaigns(new[] { X }));
        Assert.Equal(3, _referrals.CountByCampaigns(new[] { X, Y }));
        Assert.Equal(0, _referrals.CountByCampaigns(new[] { 987654L }));
    }
}
