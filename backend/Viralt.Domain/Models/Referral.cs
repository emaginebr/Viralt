namespace Viralt.Domain.Models;

public class Referral
{
    public long ReferralId { get; set; }
    public long CampaignId { get; set; }
    public long ReferrerClientId { get; set; }
    public long ReferredClientId { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>Points credited to the referrer (points of the refer-a-friend entry, or 0).</summary>
    public int BonusEntriesAwarded { get; set; }
    /// <summary>Refer-a-friend entry (3) that credited this referral; null when it earned no points.</summary>
    public long? EntryId { get; set; }

    public virtual Campaign Campaign { get; set; }
    public virtual Client ReferrerClient { get; set; }
    public virtual Client ReferredClient { get; set; }
}
