using Viralt.DTO.Campaign;
using Viralt.DTO.Storage;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// File submissions of the moderated entries (upload file 5, manual purchase 16) and their
/// moderation by the campaign owner (feature 009, research R1–R5, contracts/api.md §3–§4).
/// </summary>
public interface IEntrySubmissionService
{
    /// <summary>
    /// <c>submit-entry</c>: completion rules 1–7 (with moderation), moderated type, file present,
    /// ≤ 10 MB, order number ≤ 100 (manual purchase only), signature JPG/PNG/WEBP/GIF/PDF, private
    /// upload and a pending row with 0 points. Refusals are answered with a <c>code</c>.
    /// </summary>
    /// <exception cref="S3StorageException">Provider failure (the API answers 502).</exception>
    Task<EntryCompletionResult> SubmitAsync(string token, long entryId, Stream file, long fileLength,
        string orderNumber, CancellationToken ct = default);

    /// <summary>Submissions of an owned campaign, most recent first, optionally filtered by status.</summary>
    /// <exception cref="Exceptions.NotFoundException">Missing campaign or campaign of another owner.</exception>
    Task<List<EntrySubmissionInfo>> ListAsync(long campaignId, long userId, int? status);

    /// <summary>File of an owned submission, read from the private storage (authenticated proxy).</summary>
    /// <exception cref="Exceptions.NotFoundException">Missing, not a submission or of another owner.</exception>
    Task<StoredFileResult> OpenFileAsync(long clientEntryId, long userId, CancellationToken ct = default);

    /// <summary>Pending → approved: credits the <b>current</b> points of the entry.</summary>
    /// <exception cref="Exceptions.NotFoundException">Missing, not a submission or of another owner.</exception>
    /// <exception cref="Exceptions.ConflictException">Already reviewed or entry deleted.</exception>
    EntrySubmissionInfo Approve(long clientEntryId, long userId);

    /// <summary>Pending → rejected, with an optional reason (≤ 300). No points.</summary>
    /// <exception cref="Exceptions.DomainValidationException">Reason longer than 300 characters.</exception>
    /// <exception cref="Exceptions.NotFoundException">Missing, not a submission or of another owner.</exception>
    /// <exception cref="Exceptions.ConflictException">Already reviewed or entry deleted.</exception>
    EntrySubmissionInfo Reject(long clientEntryId, long userId, string reason);
}
