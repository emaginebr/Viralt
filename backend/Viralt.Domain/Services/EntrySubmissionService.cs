using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Access;
using Viralt.DTO.Campaign;
using Viralt.DTO.Storage;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// File submissions of the moderated entries (upload file 5, manual purchase 16) and their
/// moderation (feature 009, research R1–R5):
/// <list type="bullet">
/// <item>submission: completion rules 1–7 of <see cref="IEntryCompletionService.CheckRules"/>, then the
/// file rules; the file goes to the private storage and the row is written as pending with 0 points;</item>
/// <item>moderation: only the campaign owner sees and decides (other owner → 404); only pending rows
/// can be decided (409 otherwise); approval credits the <b>current</b> points of the entry and the
/// participant's total in one <c>SaveChanges</c>; points of approved rows are never taken back.</item>
/// </list>
/// </summary>
public class EntrySubmissionService : IEntrySubmissionService
{
    public const int ORDER_NUMBER_MAX_LENGTH = 100;
    public const int REJECTION_REASON_MAX_LENGTH = 300;

    public const string SUBMISSION_NOT_FOUND = "Envio não encontrado";
    public const string INVALID_REJECTION = "Recusa inválida";
    public const string REASON_TOO_LONG = "reason: o motivo deve ter no máximo 300 caracteres";
    public const string MSG_ALREADY_REVIEWED = "Este envio já foi analisado";
    public const string MSG_ENTRY_DELETED = "A tarefa deste envio foi removida";
    public const string MSG_ORDER_NUMBER_TOO_LONG = "Order number must have at most 100 characters";

    private static readonly IReadOnlyCollection<int> MODERATED_TYPES =
        EntryActionTypes.ModeratedTypes.Select(t => (int)t).ToList();

    private readonly IEntryCompletionService _completionService;
    private readonly IClientEntryRepository<ClientEntry> _clientEntryRepository;
    private readonly IClientRepository<Client> _clientRepository;
    private readonly ICampaignEntryRepository<CampaignEntry> _entryRepository;
    private readonly IImageAppService _imageAppService;
    private readonly TimeProvider _timeProvider;
    private readonly IAccessService _access;

    /// <param name="access">Access by level (feature 016); without it, owner only (no team).</param>
    public EntrySubmissionService(
        IEntryCompletionService completionService,
        IClientEntryRepository<ClientEntry> clientEntryRepository,
        IClientRepository<Client> clientRepository,
        ICampaignEntryRepository<CampaignEntry> entryRepository,
        ICampaignRepository<Campaign> campaignRepository,
        IImageAppService imageAppService,
        TimeProvider timeProvider = null,
        IAccessService access = null)
    {
        _completionService = completionService;
        _clientEntryRepository = clientEntryRepository;
        _clientRepository = clientRepository;
        _entryRepository = entryRepository;
        _imageAppService = imageAppService;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _access = access ?? AccessService.OwnerOnly(campaignRepository);
    }

    public async Task<EntryCompletionResult> SubmitAsync(string token, long entryId, Stream file, long fileLength,
        string orderNumber, CancellationToken ct = default)
    {
        // 1–7. Same rules (and order) as complete-entry, with moderation (pending blocks, rejected ignored).
        var check = _completionService.CheckRules(token, entryId);
        if (!check.Passed)
            return check.Refusal;

        var client = check.Client;
        var entry = check.Entry;

        // Only the moderated types are sent as files.
        if (!EntryActionTypes.IsModerated(entry.EntryType))
            return EntryCompletionResult.Refuse(EntryCompletionCodes.ENTRY_TYPE_UNAVAILABLE,
                EntryCompletionService.MSG_ENTRY_TYPE_UNAVAILABLE);

        if (file == null || fileLength <= 0)
            return EntryCompletionResult.Refuse(EntryCompletionCodes.FILE_REQUIRED, EntryCompletionService.MSG_FILE_REQUIRED);

        if (fileLength > SubmissionFileRules.MAX_BYTES)
            return EntryCompletionResult.Refuse(EntryCompletionCodes.FILE_TOO_LARGE, EntryCompletionService.MSG_FILE_TOO_LARGE);

        // Order number: manual purchase only (ignored for upload file), trimmed, up to 100.
        string storedOrderNumber = null;
        if (entry.EntryType == (int)EntryActionType.ManualPurchase && !string.IsNullOrWhiteSpace(orderNumber))
        {
            storedOrderNumber = orderNumber.Trim();
            if (storedOrderNumber.Length > ORDER_NUMBER_MAX_LENGTH)
                return EntryCompletionResult.Refuse(EntryCompletionCodes.INVALID_ANSWER, MSG_ORDER_NUMBER_TOO_LONG);
        }

        // Signature (JPG/PNG/WEBP/GIF/PDF) and size are checked again by the storage before writing.
        ImageUploadResult upload;
        try
        {
            upload = await _imageAppService.UploadSubmissionAsync(file, SubmissionFileRules.FolderFor(entry.CampaignId), ct);
        }
        catch (InvalidSubmissionFileException ex)
        {
            return ex.TooLarge
                ? EntryCompletionResult.Refuse(EntryCompletionCodes.FILE_TOO_LARGE, EntryCompletionService.MSG_FILE_TOO_LARGE)
                : EntryCompletionResult.Refuse(EntryCompletionCodes.INVALID_FILE_TYPE, EntryCompletionService.MSG_INVALID_FILE_TYPE);
        }

        var row = new ClientEntry
        {
            ClientId = client.ClientId,
            EntryId = entry.EntryId,
            Status = ClientEntryStatus.PENDING,
            EntryValue = storedOrderNumber,
            FileKey = upload.Key,
            FileContentType = upload.ContentType,
            CompletedAt = check.Now,
            // Points only on approval (clarification Q1).
            EntriesEarned = 0,
            Verified = false
        };

        try
        {
            _clientEntryRepository.Insert(row);
        }
        catch
        {
            // Do not leave an orphan private file behind.
            try { await _imageAppService.DeleteAsync(upload.Key, CancellationToken.None); }
            catch (S3StorageException) { /* best effort */ }
            throw;
        }

        return EntryCompletionResult.Pending(client.TotalEntries, check.Now);
    }

    public async Task<List<EntrySubmissionInfo>> ListAsync(long campaignId, long userId, int? status)
    {
        _access.GetCampaign(campaignId, userId, AccessLevel.PersonalData);

        var rows = await _clientEntryRepository.ListByCampaignAndTypesAsync(campaignId, MODERATED_TYPES);
        return rows
            // Defensive: the repository already filters by campaign and type.
            .Where(r => r.Entry != null
                        && r.Entry.CampaignId == campaignId
                        && EntryActionTypes.IsModerated(r.Entry.EntryType)
                        && !string.IsNullOrEmpty(r.FileKey)
                        && (!status.HasValue || r.Status == status.Value))
            .OrderByDescending(r => r.CompletedAt)
            .ThenByDescending(r => r.ClientEntryId)
            .Select(r => MapToDto(r, r.Client, r.Entry))
            .ToList();
    }

    public async Task<StoredFileResult> OpenFileAsync(long clientEntryId, long userId, CancellationToken ct = default)
    {
        var (row, _) = GetOwnedSubmission(clientEntryId, userId);

        var file = await _imageAppService.OpenReadAsync(row.FileKey, ct);
        // The type detected on upload wins over whatever the provider returns.
        if (!string.IsNullOrWhiteSpace(row.FileContentType))
            file.ContentType = row.FileContentType;
        return file;
    }

    public EntrySubmissionInfo Approve(long clientEntryId, long userId)
    {
        var (row, client) = GetOwnedSubmission(clientEntryId, userId);
        var entry = GetReviewableEntry(row, client);

        // Current points of the entry (it may have changed since the submission).
        var points = entry.Entries;
        row.Status = ClientEntryStatus.APPROVED;
        row.EntriesEarned = points;
        row.RejectionReason = null;
        row.ReviewedAt = DbClock.UtcNow(_timeProvider);

        // Row + clients.total_entries in one SaveChanges.
        var saved = _clientEntryRepository.UpdateAndCredit(row, points);
        return MapToDto(saved, client, entry);
    }

    public EntrySubmissionInfo Reject(long clientEntryId, long userId, string reason)
    {
        var (row, client) = GetOwnedSubmission(clientEntryId, userId);
        var entry = GetReviewableEntry(row, client);

        var trimmed = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmed != null && trimmed.Length > REJECTION_REASON_MAX_LENGTH)
            throw new DomainValidationException(INVALID_REJECTION, new[] { REASON_TOO_LONG });

        row.Status = ClientEntryStatus.REJECTED;
        row.EntriesEarned = 0;
        row.RejectionReason = trimmed;
        row.ReviewedAt = DbClock.UtcNow(_timeProvider);

        var saved = _clientEntryRepository.Update(row);
        return MapToDto(saved, client, entry);
    }

    /// <summary>
    /// A row with a file whose participant belongs to a campaign where <paramref name="userId"/> sees
    /// personal data (owner or member with write permission, feature 016). Anything else (missing, not
    /// a submission, no access) is the same 404; a team reader gets 403 <c>ACCESS_WRITE_REQUIRED</c>.
    /// </summary>
    private (ClientEntry Row, Client Client) GetOwnedSubmission(long clientEntryId, long userId)
    {
        var row = _clientEntryRepository.GetById(clientEntryId);
        if (row == null || string.IsNullOrEmpty(row.FileKey))
            throw new NotFoundException(SUBMISSION_NOT_FOUND);

        var client = _clientRepository.GetById(row.ClientId);
        _access.GetCampaignOf(client?.CampaignId, userId, AccessLevel.PersonalData, () => new NotFoundException(SUBMISSION_NOT_FOUND));

        return (row, client);
    }

    /// <summary>Only pending rows of an existing entry can be decided (409 otherwise).</summary>
    private CampaignEntry GetReviewableEntry(ClientEntry row, Client client)
    {
        if (row.Status != ClientEntryStatus.PENDING)
            throw new ConflictException(MSG_ALREADY_REVIEWED, EntryCompletionCodes.SUBMISSION_ALREADY_REVIEWED);

        var entry = row.EntryId.HasValue ? _entryRepository.GetById(row.EntryId.Value) : null;
        if (entry == null || entry.CampaignId != client.CampaignId)
            throw new ConflictException(MSG_ENTRY_DELETED, EntryCompletionCodes.SUBMISSION_ENTRY_DELETED);

        return entry;
    }

    private static EntrySubmissionInfo MapToDto(ClientEntry row, Client client, CampaignEntry entry) => new()
    {
        ClientEntryId = row.ClientEntryId,
        ClientId = row.ClientId,
        ClientName = client?.Name,
        ClientEmail = client?.Email,
        EntryId = row.EntryId,
        EntryType = entry?.EntryType,
        EntryTitle = entry?.Title,
        Status = row.Status,
        OrderNumber = row.EntryValue,
        FileContentType = row.FileContentType,
        SubmittedAt = row.CompletedAt,
        ReviewedAt = row.ReviewedAt,
        RejectionReason = row.RejectionReason
    };
}
