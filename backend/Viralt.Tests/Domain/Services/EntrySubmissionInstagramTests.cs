using Microsoft.EntityFrameworkCore;
using Moq;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Campaign;
using Viralt.DTO.Storage;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// Feature 011 — the Instagram actions (2, 52–57) are honor system only: <see cref="EntrySubmissionService"/>
/// (<c>submit-entry</c>) refuses them with <see cref="EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE"/>, like
/// any type that does not take submissions, whatever <c>require_verification</c> holds (legacy rows may
/// still have it true), without storing a row or uploading a file. Upload file (5) keeps the moderated
/// flow of feature 009. Real repositories and <see cref="EntryCompletionService"/> over an in-memory
/// context; the storage is mocked.
/// </summary>
public class EntrySubmissionInstagramTests : IDisposable
{
    private const string Token = "secret-token-a";
    private const string Profile = "https://www.instagram.com/marca/";
    private const string Post = "https://www.instagram.com/p/C1a2B3c4D5e/";

    // 2026-12-06 15:00 in São Paulo (UTC-3).
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 18, 0, 0, TimeSpan.Zero);

    private readonly ViraltContext _context;
    private readonly Mock<IImageAppService> _storage = new();
    private readonly EntrySubmissionService _sut;
    private readonly Campaign _campaign;
    private readonly Client _client;

    public EntrySubmissionInstagramTests()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-submission-instagram-{Guid.NewGuid():N}")
            .Options;
        _context = new ViraltContext(options);

        _campaign = new Campaign { UserId = 1, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true, Timezone = "America/Sao_Paulo" };
        _context.Campaigns.Add(_campaign);
        _context.SaveChanges();

        _client = new Client { CampaignId = _campaign.CampaignId, Token = Token, ReferralToken = "REFAAAAAAAAA", Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1), TotalEntries = 1 };
        _context.Clients.Add(_client);
        _context.SaveChanges();

        _storage
            .Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Stream _, string folder, CancellationToken _) =>
                new ImageUploadResult { Key = $"{folder}/{Guid.NewGuid():N}.png", ContentType = "image/png", Size = 4 });

        var clock = new FixedTimeProvider(Now);
        var clientRepository = new ClientRepository(_context);
        var entryRepository = new CampaignEntryRepository(_context);
        var campaignRepository = new CampaignRepository(_context);
        var clientEntryRepository = new ClientEntryRepository(_context);
        var completion = new EntryCompletionService(clientRepository, entryRepository, campaignRepository, clientEntryRepository, clock);
        _sut = new EntrySubmissionService(completion, clientEntryRepository, clientRepository, entryRepository,
            campaignRepository, _storage.Object, clock);
    }

    public void Dispose() => _context.Dispose();

    public static IEnumerable<object[]> InstagramTypesWithBothFlags() =>
        EntryActionTypes.InstagramTypes.SelectMany(t => new[]
        {
            new object[] { t, false },
            new object[] { t, true }
        });

    private CampaignEntry AddEntry(EntryActionType type, bool requireVerification = false)
    {
        var entry = new CampaignEntry
        {
            CampaignId = _campaign.CampaignId,
            EntryType = (int)type,
            Title = type.ToString(),
            Entries = 3,
            TargetUrl = EntryActionTypes.IsInstagramPost((int)type) ? Post : Profile,
            EntryLabel = type == EntryActionType.InstagramPublishPost ? "#marca" : null,
            MinMentions = type == EntryActionType.InstagramTagFriends ? 2 : null,
            RequireVerification = requireVerification
        };
        _context.CampaignEntries.Add(entry);
        _context.SaveChanges();
        return entry;
    }

    private static Stream SampleFile() => new MemoryStream(new byte[] { 0x89, 0x50, 0x4E, 0x47 });

    [Theory]
    [MemberData(nameof(InstagramTypesWithBothFlags))]
    public async Task SubmitAsync_ShouldReturnEntryTypeUnavailable_ForEveryInstagramType(EntryActionType type, bool requireVerification)
    {
        var entry = AddEntry(type, requireVerification);

        var result = await _sut.SubmitAsync(Token, entry.EntryId, SampleFile(), 4, null);

        Assert.False(result.Sucesso);
        Assert.Equal(EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Mensagem));
        Assert.Empty(_context.ClientEntries);
        _storage.Verify(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _context.Entry(_client).Reload();
        Assert.Equal(1, _client.TotalEntries);
    }

    [Fact]
    public async Task SubmitAsync_ShouldKeepModeratedUploadFlow_ForUploadFile()
    {
        var upload = AddEntry(EntryActionType.UploadFile);

        var result = await _sut.SubmitAsync(Token, upload.EntryId, SampleFile(), 4, null);

        Assert.True(result.Sucesso, result.Code);
        Assert.Equal(ClientEntryStatus.PENDING, result.Status);
        Assert.Equal(0, result.EntriesEarned);
        var row = Assert.Single(_context.ClientEntries);
        Assert.Equal(ClientEntryStatus.PENDING, row.Status);
        Assert.NotNull(row.FileKey);
    }
}
