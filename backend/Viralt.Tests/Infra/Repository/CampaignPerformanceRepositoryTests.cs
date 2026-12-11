using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Infra.Repository;

/// <summary>
/// T010 (feature 015, research R2/R3) — the two performance queries over EFCore.InMemory
/// (<see cref="ReferralFixture"/>: campaign X with Ana and an approved completion of <c>EntryOfX</c> worth 2;
/// campaign Y with Carla): <see cref="ClientRepository.ListCreatedAtByCampaign"/> (valid participants of the
/// campaign only) and <see cref="CampaignEntryRepository.SummarizeApprovedCompletions"/> (approved only, every
/// daily completion, distinct participants, no disqualified, no deleted entry, no other campaign).
/// </summary>
public class CampaignPerformanceRepositoryTests : IDisposable
{
    private readonly ReferralFixture _db = new();
    private readonly ClientRepository _clients;
    private readonly CampaignEntryRepository _entries;

    public CampaignPerformanceRepositoryTests()
    {
        _clients = new ClientRepository(_db.Context);
        _entries = new CampaignEntryRepository(_db.Context);
    }

    public void Dispose() => _db.Dispose();

    private Client AddClient(string name, DateTime createdAt, bool disqualified = false, long? campaignId = null)
    {
        var client = new Client
        {
            CampaignId = campaignId ?? _db.CampaignX.CampaignId,
            Token = $"secret-{name}-{Guid.NewGuid():N}",
            ReferralToken = name.ToUpperInvariant(),
            Name = name,
            Email = $"{name}@example.com",
            CreatedAt = createdAt,
            IsDisqualified = disqualified
        };
        _db.Context.Clients.Add(client);
        _db.Context.SaveChanges();
        return client;
    }

    private CampaignEntry AddEntry(string title, int points, bool daily = false, long? campaignId = null)
    {
        var entry = new CampaignEntry
        {
            CampaignId = campaignId ?? _db.CampaignX.CampaignId,
            EntryType = (int)EntryActionType.VisitPage,
            Title = title,
            Entries = points,
            Daily = daily,
            TargetUrl = "https://exemplo.com"
        };
        _db.Context.CampaignEntries.Add(entry);
        _db.Context.SaveChanges();
        return entry;
    }

    private void AddCompletion(Client client, CampaignEntry entry, int status = 1, int day = 3, int? earned = null)
    {
        _db.Context.ClientEntries.Add(new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = status,
            EntriesEarned = earned ?? entry.Entries,
            CompletedAt = new DateTime(2026, 11, day, 12, 0, 0)
        });
        _db.Context.SaveChanges();
    }

    private Dictionary<long, (long EntryId, int Completions, long Points, int Participants)> Summary() =>
        _entries.SummarizeApprovedCompletions(_db.CampaignX.CampaignId).ToDictionary(s => s.EntryId);

    // ---------- ListCreatedAtByCampaign ----------

    [Fact]
    public void ListCreatedAtByCampaign_ShouldReturnTheDatesOfTheValidParticipantsOfTheCampaign()
    {
        AddClient("bruno", new DateTime(2026, 11, 5, 2, 30, 0));
        AddClient("dani", new DateTime(2026, 11, 6), disqualified: true);
        AddClient("edu", new DateTime(2026, 11, 7), campaignId: _db.CampaignY.CampaignId);

        var dates = _clients.ListCreatedAtByCampaign(_db.CampaignX.CampaignId);

        Assert.Equal(new[] { new DateTime(2026, 11, 1), new DateTime(2026, 11, 5, 2, 30, 0) }, dates.OrderBy(d => d));
    }

    [Fact]
    public void ListCreatedAtByCampaign_ShouldReturnEmpty_WhenTheCampaignHasNoParticipants()
    {
        Assert.Empty(_clients.ListCreatedAtByCampaign(987654));
    }

    // ---------- SummarizeApprovedCompletions ----------

    [Fact]
    public void Summarize_ShouldCountTheApprovedCompletion_OfTheFixture()
    {
        var summary = Summary();

        var row = Assert.Single(summary.Values);
        Assert.Equal((_db.EntryOfX.EntryId, 1, 2L, 1), row);
    }

    [Fact]
    public void Summarize_ShouldIgnorePendingAndRejectedCompletions()
    {
        var upload = AddEntry("Upload", 5);
        var bruno = AddClient("bruno", new DateTime(2026, 11, 2));
        var carla = AddClient("carla2", new DateTime(2026, 11, 2));
        AddCompletion(bruno, upload, status: 2);
        AddCompletion(carla, upload, status: 3);
        AddCompletion(_db.ClientA, upload, status: 1);

        var row = Summary()[upload.EntryId];

        Assert.Equal(1, row.Completions);
        Assert.Equal(5, row.Points);
        Assert.Equal(1, row.Participants);
    }

    [Fact]
    public void Summarize_ShouldNotReturnAnEntry_WhenItsOnlyCompletionsArePendingOrRejected()
    {
        var upload = AddEntry("Upload", 5);
        AddCompletion(_db.ClientA, upload, status: 2);
        AddCompletion(_db.ClientA, upload, status: 3, day: 4);

        Assert.False(Summary().ContainsKey(upload.EntryId));
    }

    [Fact]
    public void Summarize_ShouldCountEveryDailyCompletion_AndTheParticipantOnce()
    {
        var daily = AddEntry("Visita diária", 1, daily: true);
        AddCompletion(_db.ClientA, daily, day: 3);
        AddCompletion(_db.ClientA, daily, day: 4);
        AddCompletion(_db.ClientA, daily, day: 5);

        var row = Summary()[daily.EntryId];

        Assert.Equal(3, row.Completions);
        Assert.Equal(3, row.Points);
        Assert.Equal(1, row.Participants);
    }

    [Fact]
    public void Summarize_ShouldCountDistinctParticipants_AndSumThePointsEarned()
    {
        var daily = AddEntry("Visita diária", 2, daily: true);
        var bruno = AddClient("bruno", new DateTime(2026, 11, 2));
        var dani = AddClient("dani", new DateTime(2026, 11, 2));
        AddCompletion(_db.ClientA, daily, day: 3);
        AddCompletion(_db.ClientA, daily, day: 4);
        AddCompletion(bruno, daily, day: 3, earned: 4);
        AddCompletion(dani, daily, day: 3);

        var row = Summary()[daily.EntryId];

        Assert.Equal(4, row.Completions);
        Assert.Equal(10, row.Points);
        Assert.Equal(3, row.Participants);
    }

    [Fact]
    public void Summarize_ShouldIgnoreDisqualifiedParticipants()
    {
        var bruno = AddClient("bruno", new DateTime(2026, 11, 2), disqualified: true);
        AddCompletion(bruno, _db.EntryOfX);

        var row = Summary()[_db.EntryOfX.EntryId];

        Assert.Equal(1, row.Completions);
        Assert.Equal(2, row.Points);
        Assert.Equal(1, row.Participants);
    }

    [Fact]
    public void Summarize_ShouldIgnoreCompletionsOfDeletedEntries()
    {
        var removed = AddEntry("Removida", 3);
        AddCompletion(_db.ClientA, removed);
        _entries.Delete(removed.EntryId); // keeps the completion with entry_id null

        Assert.Contains(_db.Context.ClientEntries, c => c.EntryId == null);
        var summary = Summary();
        Assert.False(summary.ContainsKey(removed.EntryId));
        Assert.Single(summary);
    }

    [Fact]
    public void Summarize_ShouldIgnoreCompletionsOfOtherCampaigns()
    {
        var entryOfY = AddEntry("Tarefa Y", 7, campaignId: _db.CampaignY.CampaignId);
        AddCompletion(_db.ClientC, entryOfY);

        var summaryOfX = Summary();
        var summaryOfY = _entries.SummarizeApprovedCompletions(_db.CampaignY.CampaignId);

        Assert.False(summaryOfX.ContainsKey(entryOfY.EntryId));
        Assert.Single(summaryOfX);
        Assert.Equal((entryOfY.EntryId, 1, 7L, 1), Assert.Single(summaryOfY));
    }

    [Fact]
    public void Summarize_ShouldReturnEmpty_WhenTheCampaignHasNoCompletions()
    {
        Assert.Empty(_entries.SummarizeApprovedCompletions(987654));
    }
}
