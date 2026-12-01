namespace Viralt.Domain.Models;

public class ClientEntry
{
    public long ClientEntryId { get; set; }
    public long ClientId { get; set; }
    /// <summary>Completed entry; null when the entry was deleted afterwards (the completion and its points are kept).</summary>
    public long? EntryId { get; set; }
    public int Status { get; set; }
    public string EntryValue { get; set; }
    /// <summary>UTC wall clock (<see cref="Utils.DbClock"/>).</summary>
    public DateTime CompletedAt { get; set; }
    public bool Verified { get; set; }
    public string VerificationData { get; set; }
    public int EntriesEarned { get; set; }

    public virtual Client Client { get; set; }
    public virtual CampaignEntry Entry { get; set; }
}
