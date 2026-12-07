using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Viralt.Domain.Exceptions;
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
/// T022 (feature 009, US2) — <see cref="EntrySubmissionService"/>: <c>submit-entry</c> (rules 1–7 with
/// moderation, file rules, pending row with 0 points) and the owner's moderation (list, file, approve
/// with the <b>current</b> points, reject with reason, 409 codes, other owner → 404). Real repositories
/// and <see cref="EntryCompletionService"/> over an in-memory context; the storage is mocked.
/// </summary>
public class EntrySubmissionServiceTests : IDisposable
{
    private const long Owner = 1;
    private const long OtherOwner = 2;
    private const string TokenA = "secret-token-a";
    private const string TokenB = "secret-token-b";

    private static readonly DateTimeOffset Now = new(2026, 12, 6, 18, 0, 0, TimeSpan.Zero);

    private readonly ViraltContext _context;
    private readonly FixedTimeProvider _clock = new(Now);
    private readonly Mock<IImageAppService> _storage = new();
    private readonly List<string> _uploadFolders = new();
    private readonly EntrySubmissionService _sut;
    private readonly EntryCompletionService _completion;

    private readonly Campaign _campaign;
    private readonly Client _clientA;
    private readonly Client _clientB;
    private readonly CampaignEntry _upload;
    private readonly CampaignEntry _purchase;
    private int _uploadSequence;

    public EntrySubmissionServiceTests()
    {
        var options = new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"entry-submission-{Guid.NewGuid():N}")
            .Options;
        _context = new ViraltContext(options);

        _campaign = new Campaign { UserId = Owner, Title = "Campanha", Slug = "campanha", Status = 2, IsPublished = true, Timezone = "America/Sao_Paulo" };
        _context.Campaigns.Add(_campaign);
        _context.SaveChanges();

        _clientA = new Client { CampaignId = _campaign.CampaignId, Token = TokenA, ReferralToken = "REFAAAAAAAAA", Name = "Ana", Email = "ana@example.com", CreatedAt = new DateTime(2026, 11, 1), TotalEntries = 2 };
        _clientB = new Client { CampaignId = _campaign.CampaignId, Token = TokenB, ReferralToken = "REFBBBBBBBBB", Name = "Bruno", Email = "bruno@example.com", CreatedAt = new DateTime(2026, 11, 1) };
        _context.Clients.AddRange(_clientA, _clientB);
        _upload = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.UploadFile, Title = "Foto com o produto", Entries = 5, Instructions = "Envie uma foto" };
        _purchase = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.ManualPurchase, Title = "Comprovante", Entries = 10 };
        _context.CampaignEntries.AddRange(_upload, _purchase);
        _context.SaveChanges();

        _storage
            .Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Stream _, string folder, CancellationToken _) =>
            {
                _uploadFolders.Add(folder);
                return new ImageUploadResult { Key = $"{folder}/{++_uploadSequence:D32}.jpg", ContentType = "image/jpeg", Size = 2048 };
            });

        var clientRepository = new ClientRepository(_context);
        var entryRepository = new CampaignEntryRepository(_context);
        var campaignRepository = new CampaignRepository(_context);
        var clientEntryRepository = new ClientEntryRepository(_context);
        _completion = new EntryCompletionService(clientRepository, entryRepository, campaignRepository, clientEntryRepository, _clock);
        _sut = new EntrySubmissionService(_completion, clientEntryRepository, clientRepository, entryRepository,
            campaignRepository, _storage.Object, _clock);
    }

    public void Dispose() => _context.Dispose();

    // ---------- helpers ----------

    private static Stream SampleFile() => new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });

    private Task<EntryCompletionResult> Submit(string token, CampaignEntry entry, string orderNumber = null, long length = 2048) =>
        _sut.SubmitAsync(token, entry.EntryId, SampleFile(), length, orderNumber);

    private ClientEntry RowOf(Client client, CampaignEntry entry) =>
        _context.ClientEntries.Where(c => c.ClientId == client.ClientId && c.EntryId == entry.EntryId)
            .OrderByDescending(c => c.ClientEntryId).First();

    private async Task<ClientEntry> PendingOf(Client client, CampaignEntry entry, string orderNumber = null)
    {
        var result = await Submit(client.Token, entry, orderNumber);
        Assert.True(result.Sucesso, result.Code);
        return RowOf(client, entry);
    }

    private int ReloadTotal(Client client)
    {
        _context.Entry(client).Reload();
        return client.TotalEntries;
    }

    private void VerifyNoUpload() =>
        _storage.Verify(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);

    private static void AssertRefused(EntryCompletionResult result, string code)
    {
        Assert.False(result.Sucesso);
        Assert.Equal(code, result.Code);
        Assert.False(string.IsNullOrWhiteSpace(result.Mensagem));
        Assert.Null(result.Status);
    }

    // ---------- submit-entry ----------

    [Fact]
    public async Task SubmitAsync_ShouldStorePendingRowWithZeroPoints_WhenFileIsAccepted()
    {
        var result = await Submit(TokenA, _upload);

        Assert.True(result.Sucesso);
        Assert.Equal(ClientEntryStatus.PENDING, result.Status);
        Assert.Equal(0, result.EntriesEarned);
        Assert.Equal(2, result.TotalEntries);
        Assert.Equal(_clock.NowUnspecified, result.CompletedAt);

        var row = RowOf(_clientA, _upload);
        Assert.Equal(ClientEntryStatus.PENDING, row.Status);
        Assert.Equal(0, row.EntriesEarned);
        Assert.StartsWith($"submissions/{_campaign.CampaignId}/", row.FileKey);
        Assert.Equal("image/jpeg", row.FileContentType);
        Assert.Null(row.ReviewedAt);
        Assert.Equal(2, ReloadTotal(_clientA)); // pending never counts in the total
        Assert.Equal(new[] { $"submissions/{_campaign.CampaignId}" }, _uploadFolders);
    }

    [Fact]
    public async Task SubmitAsync_ShouldReturnSubmissionPending_WhenPreviousSubmissionIsUnderReview()
    {
        await PendingOf(_clientA, _upload);

        AssertRefused(await Submit(TokenA, _upload), EntryCompletionCodes.SUBMISSION_PENDING);
        Assert.Single(_uploadFolders);
        Assert.Equal(1, _context.ClientEntries.Count(c => c.ClientId == _clientA.ClientId));
    }

    [Fact]
    public async Task SubmitAsync_ShouldAllowNewSubmission_WhenPreviousWasRejected()
    {
        var first = await PendingOf(_clientA, _upload);
        _sut.Reject(first.ClientEntryId, Owner, "Foto ilegível");

        var result = await Submit(TokenA, _upload);

        Assert.True(result.Sucesso);
        Assert.Equal(2, _context.ClientEntries.Count(c => c.ClientId == _clientA.ClientId && c.EntryId == _upload.EntryId));
    }

    [Fact]
    public async Task SubmitAsync_ShouldReturnAlreadyCompleted_WhenSubmissionWasApproved()
    {
        var first = await PendingOf(_clientA, _upload);
        _sut.Approve(first.ClientEntryId, Owner);

        AssertRefused(await Submit(TokenA, _upload), EntryCompletionCodes.ALREADY_COMPLETED);
    }

    [Fact]
    public async Task SubmitAsync_ShouldReturnFileTooLarge_WhenLengthExceeds10MB()
    {
        AssertRefused(await Submit(TokenA, _upload, length: SubmissionFileRules.MAX_BYTES + 1), EntryCompletionCodes.FILE_TOO_LARGE);
        VerifyNoUpload();
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public async Task SubmitAsync_ShouldReturnFileRequired_WhenFileIsMissingOrEmpty()
    {
        AssertRefused(await _sut.SubmitAsync(TokenA, _upload.EntryId, null, 0, null), EntryCompletionCodes.FILE_REQUIRED);
        AssertRefused(await _sut.SubmitAsync(TokenA, _upload.EntryId, new MemoryStream(), 0, null), EntryCompletionCodes.FILE_REQUIRED);
        VerifyNoUpload();
    }

    [Theory]
    [InlineData(false, EntryCompletionCodes.INVALID_FILE_TYPE)]
    [InlineData(true, EntryCompletionCodes.FILE_TOO_LARGE)]
    public async Task SubmitAsync_ShouldMapStorageRefusal_WhenSignatureOrSizeIsRefused(bool tooLarge, string code)
    {
        _storage
            .Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidSubmissionFileException(tooLarge));

        AssertRefused(await Submit(TokenA, _upload), code);
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public async Task SubmitAsync_ShouldPropagateStorageFailure_WhenProviderFails()
    {
        _storage
            .Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new S3StorageException("provider down"));

        await Assert.ThrowsAsync<S3StorageException>(() => Submit(TokenA, _upload));
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public async Task SubmitAsync_ShouldReturnEntryTypeUnavailable_WhenEntryIsNotModerated()
    {
        var link = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.VisitPage, Title = "Site", Entries = 1, TargetUrl = "https://exemplo.com" };
        _context.CampaignEntries.Add(link);
        _context.SaveChanges();

        AssertRefused(await Submit(TokenA, link), EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE);
        VerifyNoUpload();
    }

    [Fact]
    public async Task SubmitAsync_ShouldApplyCompletionRulesFirst_WhenCampaignIsClosed()
    {
        _campaign.Status = 4;
        _context.SaveChanges();

        AssertRefused(await Submit(TokenA, _upload), EntryCompletionCodes.CAMPAIGN_CLOSED);
        VerifyNoUpload();
    }

    [Fact]
    public async Task SubmitAsync_ShouldReturnClientNotFound_WhenTokenIsUnknown()
    {
        AssertRefused(await Submit("nao-existe", _upload), EntryCompletionCodes.CLIENT_NOT_FOUND);
        VerifyNoUpload();
    }

    [Fact]
    public async Task SubmitAsync_ShouldRefuseOrderNumberLongerThan100_WhenManualPurchase()
    {
        AssertRefused(await Submit(TokenA, _purchase, new string('9', 101)), EntryCompletionCodes.INVALID_ANSWER);
        VerifyNoUpload();
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public async Task SubmitAsync_ShouldStoreTrimmedOrderNumber_WhenManualPurchaseHas100Characters()
    {
        var order = new string('9', 100);

        var row = await PendingOf(_clientA, _purchase, "  " + order + "  ");

        Assert.Equal(order, row.EntryValue);
    }

    [Fact]
    public async Task SubmitAsync_ShouldIgnoreOrderNumber_WhenEntryIsUploadFile()
    {
        var row = await PendingOf(_clientA, _upload, new string('9', 150));

        Assert.Null(row.EntryValue);
    }

    [Fact]
    public async Task SubmitAsync_ShouldCheckOrderNumberBeforeSignature_WhenBothAreInvalid()
    {
        // contracts/api.md §3: file present → size → orderNumber ≤ 100 → signature (on upload).
        _storage
            .Setup(s => s.UploadSubmissionAsync(It.IsAny<Stream>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidSubmissionFileException(tooLarge: false));

        AssertRefused(await Submit(TokenA, _purchase, new string('9', 101)), EntryCompletionCodes.INVALID_ANSWER);
        VerifyNoUpload();
        Assert.Empty(_context.ClientEntries);
    }

    [Fact]
    public async Task CompleteEntry_ShouldAllowOtherEntries_WhenMandatorySubmissionIsPending()
    {
        _upload.Mandatory = true;
        var link = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.VisitPage, Title = "Site", Entries = 1, TargetUrl = "https://exemplo.com" };
        _context.CampaignEntries.Add(link);
        _context.SaveChanges();

        // Before sending the mandatory file, the optional entry is blocked.
        Assert.Equal(EntryCompletionCodes.MANDATORY_PENDING, _completion.Complete(TokenA, link.EntryId, null).Code);

        await PendingOf(_clientA, _upload);

        Assert.True(_completion.Complete(TokenA, link.EntryId, null).Sucesso);
    }

    // ---------- moderation: approve / reject ----------

    [Fact]
    public async Task Approve_ShouldCreditCurrentEntryPointsAndSetReviewedAt()
    {
        var pending = await PendingOf(_clientA, _upload);
        _upload.Entries = 8; // the organizer changed the points after the submission
        _context.SaveChanges();
        _clock.Advance(TimeSpan.FromHours(3));

        var info = _sut.Approve(pending.ClientEntryId, Owner);

        Assert.Equal(ClientEntryStatus.APPROVED, info.Status);
        Assert.Equal(_clock.NowUnspecified, info.ReviewedAt);
        Assert.Equal(_upload.EntryId, info.EntryId);
        Assert.Equal((int)EntryActionType.UploadFile, info.EntryType);
        Assert.Equal("Ana", info.ClientName);
        var row = RowOf(_clientA, _upload);
        Assert.Equal(ClientEntryStatus.APPROVED, row.Status);
        Assert.Equal(8, row.EntriesEarned);
        Assert.Equal(_clock.NowUnspecified, row.ReviewedAt);
        Assert.Null(row.RejectionReason);
        Assert.Equal(2 + 8, ReloadTotal(_clientA));
    }

    [Fact]
    public async Task Reject_ShouldStoreTrimmedReasonWithoutPoints()
    {
        var pending = await PendingOf(_clientA, _upload);

        var info = _sut.Reject(pending.ClientEntryId, Owner, "  Foto ilegível  ");

        Assert.Equal(ClientEntryStatus.REJECTED, info.Status);
        Assert.Equal("Foto ilegível", info.RejectionReason);
        var row = RowOf(_clientA, _upload);
        Assert.Equal(ClientEntryStatus.REJECTED, row.Status);
        Assert.Equal(0, row.EntriesEarned);
        Assert.Equal(_clock.NowUnspecified, row.ReviewedAt);
        Assert.Equal(2, ReloadTotal(_clientA));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public async Task Reject_ShouldAcceptMissingReason(string reason)
    {
        var pending = await PendingOf(_clientA, _upload);

        Assert.Null(_sut.Reject(pending.ClientEntryId, Owner, reason).RejectionReason);
    }

    [Fact]
    public async Task Reject_ShouldThrowValidation_WhenReasonHas301Characters()
    {
        var pending = await PendingOf(_clientA, _upload);

        var ex = Assert.Throws<DomainValidationException>(() => _sut.Reject(pending.ClientEntryId, Owner, new string('r', 301)));

        Assert.Equal(new[] { EntrySubmissionService.REASON_TOO_LONG }, ex.Errors);
        Assert.Equal(ClientEntryStatus.PENDING, RowOf(_clientA, _upload).Status);
    }

    [Fact]
    public async Task Reject_ShouldAccept_WhenReasonHas300Characters()
    {
        var pending = await PendingOf(_clientA, _upload);

        Assert.Equal(300, _sut.Reject(pending.ClientEntryId, Owner, new string('r', 300)).RejectionReason.Length);
    }

    [Fact]
    public async Task Approve_ShouldThrowConflictAlreadyReviewed_WhenApprovedTwice()
    {
        var pending = await PendingOf(_clientA, _upload);
        _sut.Approve(pending.ClientEntryId, Owner);

        var ex = Assert.Throws<ConflictException>(() => _sut.Approve(pending.ClientEntryId, Owner));

        Assert.Equal(EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED, ex.Code);
        Assert.Equal(2 + 5, ReloadTotal(_clientA)); // credited once
    }

    [Fact]
    public async Task Reject_ShouldThrowConflictAlreadyReviewed_WhenAlreadyApproved()
    {
        var pending = await PendingOf(_clientA, _upload);
        _sut.Approve(pending.ClientEntryId, Owner);

        var ex = Assert.Throws<ConflictException>(() => _sut.Reject(pending.ClientEntryId, Owner, "tarde demais"));

        Assert.Equal(EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED, ex.Code);
        Assert.Equal(ClientEntryStatus.APPROVED, RowOf(_clientA, _upload).Status);
        Assert.Equal(2 + 5, ReloadTotal(_clientA)); // points of approved rows are never taken back
    }

    [Fact]
    public async Task Approve_ShouldThrowConflictAlreadyReviewed_WhenAlreadyRejected()
    {
        var pending = await PendingOf(_clientA, _upload);
        _sut.Reject(pending.ClientEntryId, Owner, null);

        var ex = Assert.Throws<ConflictException>(() => _sut.Approve(pending.ClientEntryId, Owner));

        Assert.Equal(EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED, ex.Code);
        Assert.Equal(2, ReloadTotal(_clientA));
    }

    [Fact]
    public async Task ApproveAndReject_ShouldThrowConflictEntryDeleted_WhenEntryWasRemoved()
    {
        var pending = await PendingOf(_clientA, _upload);
        new CampaignEntryRepository(_context).Delete(_upload.EntryId);

        var approve = Assert.Throws<ConflictException>(() => _sut.Approve(pending.ClientEntryId, Owner));
        var reject = Assert.Throws<ConflictException>(() => _sut.Reject(pending.ClientEntryId, Owner, null));

        Assert.Equal(EntryCompletionCodes.SUBMISSION_ENTRY_DELETED, approve.Code);
        Assert.Equal(EntryCompletionCodes.SUBMISSION_ENTRY_DELETED, reject.Code);
        Assert.Equal(2, ReloadTotal(_clientA));
    }

    // ---------- ownership: other owner → 404 ----------

    [Fact]
    public async Task Moderation_ShouldThrowNotFound_WhenUserIsNotCampaignOwner()
    {
        var pending = await PendingOf(_clientA, _upload);

        await Assert.ThrowsAsync<NotFoundException>(() => _sut.ListAsync(_campaign.CampaignId, OtherOwner, null));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.OpenFileAsync(pending.ClientEntryId, OtherOwner));
        Assert.Throws<NotFoundException>(() => _sut.Approve(pending.ClientEntryId, OtherOwner));
        Assert.Throws<NotFoundException>(() => _sut.Reject(pending.ClientEntryId, OtherOwner, null));

        Assert.Equal(ClientEntryStatus.PENDING, RowOf(_clientA, _upload).Status);
        _storage.Verify(s => s.OpenReadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Moderation_ShouldThrowNotFound_WhenRowIsMissingOrNotASubmission()
    {
        var link = new CampaignEntry { CampaignId = _campaign.CampaignId, EntryType = (int)EntryActionType.VisitPage, Title = "Site", Entries = 1, TargetUrl = "https://exemplo.com" };
        _context.CampaignEntries.Add(link);
        _context.SaveChanges();
        Assert.True(_completion.Complete(TokenA, link.EntryId, null).Sucesso);
        var honorRow = RowOf(_clientA, link);

        Assert.Throws<NotFoundException>(() => _sut.Approve(honorRow.ClientEntryId, Owner));
        Assert.Throws<NotFoundException>(() => _sut.Reject(987654, Owner, null));
        await Assert.ThrowsAsync<NotFoundException>(() => _sut.OpenFileAsync(honorRow.ClientEntryId, Owner));
    }

    // ---------- list and file ----------

    [Fact]
    public async Task ListAsync_ShouldReturnSubmissionsMostRecentFirstWithoutFileKey()
    {
        var first = await PendingOf(_clientA, _upload);
        _clock.Advance(TimeSpan.FromMinutes(5));
        await PendingOf(_clientB, _purchase, "PED-123");
        _clock.Advance(TimeSpan.FromMinutes(5));
        _sut.Reject(first.ClientEntryId, Owner, "Foto ilegível");

        var list = await _sut.ListAsync(_campaign.CampaignId, Owner, null);

        Assert.Equal(2, list.Count);
        Assert.Equal("Bruno", list[0].ClientName);
        Assert.Equal("PED-123", list[0].OrderNumber);
        Assert.Equal((int)EntryActionType.ManualPurchase, list[0].EntryType);
        Assert.Equal(ClientEntryStatus.REJECTED, list[1].Status);
        Assert.Equal("Foto ilegível", list[1].RejectionReason);

        var json = JsonSerializer.Serialize(list);
        Assert.DoesNotContain("submissions/", json);
        Assert.DoesNotContain("fileKey", json, StringComparison.OrdinalIgnoreCase);
        Assert.Null(typeof(EntrySubmissionInfo).GetProperty("FileKey"));
    }

    [Theory]
    [InlineData(ClientEntryStatus.PENDING, "Bruno")]
    [InlineData(ClientEntryStatus.REJECTED, "Ana")]
    public async Task ListAsync_ShouldFilterByStatus(int status, string expectedClient)
    {
        var first = await PendingOf(_clientA, _upload);
        await PendingOf(_clientB, _upload);
        _sut.Reject(first.ClientEntryId, Owner, null);

        var list = await _sut.ListAsync(_campaign.CampaignId, Owner, status);

        Assert.Equal(expectedClient, Assert.Single(list).ClientName);
    }

    [Fact]
    public async Task OpenFileAsync_ShouldReadStoredKeyAndUseDetectedContentType()
    {
        var pending = await PendingOf(_clientA, _upload);
        var content = new MemoryStream(new byte[] { 1, 2, 3 });
        _storage.Setup(s => s.OpenReadAsync(pending.FileKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StoredFileResult { Content = content, ContentType = "binary/octet-stream", Length = 3 });

        var file = await _sut.OpenFileAsync(pending.ClientEntryId, Owner);

        Assert.Same(content, file.Content);
        Assert.Equal("image/jpeg", file.ContentType);
    }
}
