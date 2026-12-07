namespace Viralt.Domain.Models;

public class ClientEntry
{
    public long ClientEntryId { get; set; }
    public long ClientId { get; set; }
    /// <summary>Completed entry; null when the entry was deleted afterwards (the completion and its points are kept).</summary>
    public long? EntryId { get; set; }
    /// <summary>Moderation status (<c>ClientEntryStatus</c>): 1 approved (default), 2 pending, 3 rejected.</summary>
    public int Status { get; set; }
    /// <summary>
    /// Participant value: level 2 answers (7, 8, 22), order number of the manual purchase (16) or
    /// the consent text accepted for the newsletter (4).
    /// </summary>
    public string EntryValue { get; set; }
    /// <summary>UTC wall clock (<see cref="Utils.DbClock"/>).</summary>
    public DateTime CompletedAt { get; set; }
    public bool Verified { get; set; }
    public string VerificationData { get; set; }
    public int EntriesEarned { get; set; }
    /// <summary>Upload file / manual purchase: private S3 key relative to the prefix. Never exposed.</summary>
    public string FileKey { get; set; }
    /// <summary>Content-Type detected on upload. Never exposed by GraphQL.</summary>
    public string FileContentType { get; set; }
    /// <summary>Optional reason of a rejected submission (shown to the participant).</summary>
    public string RejectionReason { get; set; }
    /// <summary>Moderation decision date, UTC wall clock.</summary>
    public DateTime? ReviewedAt { get; set; }
    /// <summary>Survey (46): snapshot of the answers as JSON (<c>jsonb</c>). Never exposed by GraphQL.</summary>
    public string AnswerData { get; set; }

    public virtual Client Client { get; set; }
    public virtual CampaignEntry Entry { get; set; }
}
