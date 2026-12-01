using Viralt.Domain.Models;
using Viralt.DTO.Campaign;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Infra.Repository;

/// <summary>
/// T012 — <c>client_entries</c> is 1:N (data-model.md, research R4): several participants per entry,
/// several rows of the same daily entry, credit in a single <c>SaveChanges</c>, and completions kept
/// with a null FK when the entry is deleted. EFCore.InMemory over <see cref="ReferralFixture"/>.
/// </summary>
public class ClientEntryRepositoryTests : IDisposable
{
    private readonly ReferralFixture _db = new();
    private readonly ClientEntryRepository _sut;

    public ClientEntryRepositoryTests()
    {
        _sut = new ClientEntryRepository(_db.Context);
    }

    public void Dispose() => _db.Dispose();

    private Client AddClientB()
    {
        var clientB = new Client
        {
            CampaignId = _db.CampaignX.CampaignId,
            Token = "secret-token-of-b-0000000000000000",
            ReferralToken = "PUBLICCODEBB",
            Name = "Bruno",
            Email = "bruno@example.com",
            CreatedAt = new DateTime(2026, 11, 1),
            TotalEntries = 0
        };
        _db.Context.Clients.Add(clientB);
        _db.Context.SaveChanges();
        return clientB;
    }

    private CampaignEntry AddDailyEntry()
    {
        var entry = new CampaignEntry
        {
            CampaignId = _db.CampaignX.CampaignId,
            EntryType = (int)EntryActionType.VisitPage,
            Title = "Visita diária",
            Entries = 1,
            Daily = true,
            TargetUrl = "https://exemplo.com"
        };
        _db.Context.CampaignEntries.Add(entry);
        _db.Context.SaveChanges();
        return entry;
    }

    private static ClientEntry Completion(Client client, CampaignEntry entry, DateTime completedAt) => new()
    {
        ClientId = client.ClientId,
        EntryId = entry.EntryId,
        Status = 1,
        CompletedAt = completedAt,
        EntriesEarned = entry.Entries
    };

    [Fact]
    public void Insert_ShouldKeepOneRowPerParticipant_WhenTwoParticipantsCompleteSameEntry()
    {
        // Arrange: A already completed EntryOfX in the fixture
        var clientB = AddClientB();

        // Act
        _sut.Insert(Completion(clientB, _db.EntryOfX, new DateTime(2026, 11, 3)));

        // Assert
        var rows = _db.Context.ClientEntries.Where(c => c.EntryId == _db.EntryOfX.EntryId).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(new[] { _db.ClientA.ClientId, clientB.ClientId }.OrderBy(x => x), rows.Select(r => r.ClientId).OrderBy(x => x));
        Assert.Single(_sut.ListByClient(_db.ClientA.ClientId));
        Assert.Single(_sut.ListByClient(clientB.ClientId));
        Assert.Equal(2, _db.Context.CampaignEntries.Single(e => e.EntryId == _db.EntryOfX.EntryId).ClientEntries.Count);
    }

    [Fact]
    public void Insert_ShouldKeepTwoRows_WhenSameParticipantCompletesDailyEntryOnTwoDays()
    {
        // Arrange
        var daily = AddDailyEntry();

        // Act
        _sut.Insert(Completion(_db.ClientA, daily, new DateTime(2026, 11, 3, 12, 0, 0)));
        _sut.Insert(Completion(_db.ClientA, daily, new DateTime(2026, 11, 4, 12, 0, 0)));

        // Assert
        var rows = _sut.ListByClientAndEntry(_db.ClientA.ClientId, daily.EntryId).ToList();
        Assert.Equal(2, rows.Count);
        Assert.Equal(new DateTime(2026, 11, 4, 12, 0, 0), rows[0].CompletedAt); // most recent first
        Assert.Equal(new DateTime(2026, 11, 3, 12, 0, 0), rows[1].CompletedAt);
        Assert.Equal(3, _sut.ListByClient(_db.ClientA.ClientId).Count()); // + fixture completion of EntryOfX
    }

    [Fact]
    public void ListByClient_ShouldNotReturnOtherParticipantsRows_WhenSeveralParticipantsExist()
    {
        // Arrange
        var clientB = AddClientB();
        _sut.Insert(Completion(clientB, _db.EntryOfX, new DateTime(2026, 11, 3)));

        // Act
        var ofC = _sut.ListByClient(_db.ClientC.ClientId);

        // Assert
        Assert.Empty(ofC);
        Assert.All(_sut.ListByClient(clientB.ClientId), r => Assert.Equal(clientB.ClientId, r.ClientId));
    }

    [Fact]
    public void InsertAndCredit_ShouldInsertRowAndAddPointsToTotal_WhenClientExists()
    {
        // Arrange: A starts with 3 points
        var daily = AddDailyEntry();
        var completion = Completion(_db.ClientA, daily, new DateTime(2026, 11, 3));
        completion.EntriesEarned = 4;

        // Act
        var saved = _sut.InsertAndCredit(completion, 4);

        // Assert
        Assert.True(saved.ClientEntryId > 0);
        Assert.NotNull(_sut.GetById(saved.ClientEntryId));
        _db.Context.Entry(_db.ClientA).Reload();
        Assert.Equal(7, _db.ClientA.TotalEntries);
    }

    [Fact]
    public void InsertAndCredit_ShouldWriteNothing_WhenClientDoesNotExist()
    {
        // Arrange
        var before = _db.Context.ClientEntries.Count();
        var completion = new ClientEntry { ClientId = 987654, EntryId = _db.EntryOfX.EntryId, CompletedAt = new DateTime(2026, 11, 3) };

        // Act + Assert
        Assert.Throws<KeyNotFoundException>(() => _sut.InsertAndCredit(completion, 2));
        Assert.Equal(before, _db.Context.ClientEntries.Count());
    }

    [Fact]
    public void DeleteEntry_ShouldKeepCompletionsWithNullEntryAndTotals_WhenEntryWasCompleted()
    {
        // Arrange: EntryOfX completed by A (fixture) and by B
        var clientB = AddClientB();
        _sut.InsertAndCredit(Completion(clientB, _db.EntryOfX, new DateTime(2026, 11, 3)), 2);
        var entryId = _db.EntryOfX.EntryId;
        var entryRepository = new CampaignEntryRepository(_db.Context);

        // Act
        entryRepository.Delete(entryId);

        // Assert
        Assert.Null(entryRepository.GetById(entryId));
        var kept = _db.Context.ClientEntries.ToList();
        Assert.Equal(2, kept.Count);
        Assert.All(kept, c => Assert.Null(c.EntryId));
        Assert.All(kept, c => Assert.Equal(2, c.EntriesEarned));

        _db.Context.Entry(_db.ClientA).Reload();
        _db.Context.Entry(clientB).Reload();
        Assert.Equal(3, _db.ClientA.TotalEntries);
        Assert.Equal(2, clientB.TotalEntries);
    }
}
