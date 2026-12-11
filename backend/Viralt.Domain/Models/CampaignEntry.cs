namespace Viralt.Domain.Models;

public class CampaignEntry
{
    public long EntryId { get; set; }
    public long CampaignId { get; set; }
    public int EntryType { get; set; }
    public string Title { get; set; }
    public int Entries { get; set; }
    public bool Daily { get; set; }
    public bool Mandatory { get; set; }
    public string EntryLabel { get; set; }
    public string EntryValue { get; set; }
    public int SortOrder { get; set; }
    /// <summary>Points (<c>Client.TotalEntries</c>) the participant needs before this entry is available; 0 = from the start.</summary>
    public int UnlockAfterPoints { get; set; }
    public string Icon { get; set; }
    public string Instructions { get; set; }
    public bool RequireVerification { get; set; }
    public string TargetUrl { get; set; }
    public string ExternalProvider { get; set; }
    public string ExternalEntryId { get; set; }
    /// <summary>Event start of AddToCalendar (49), UTC wall clock; null = campaign start.</summary>
    public DateTime? EventStartAt { get; set; }
    /// <summary>Event end of AddToCalendar (49), UTC wall clock; null = campaign end.</summary>
    public DateTime? EventEndAt { get; set; }
    /// <summary>Refer a friend (3): referrals that earn points; null = no limit (feature 009).</summary>
    public int? ReferralLimit { get; set; }
    /// <summary>Loyalty bonus (47): minimum previous campaigns of the same organizer; null = 1.</summary>
    public int? MinPreviousCampaigns { get; set; }
    /// <summary>Survey (46): definition as JSON (<c>jsonb</c>), see <c>EntrySurveyInfo</c>.</summary>
    public string SurveyData { get; set; }
    /// <summary>Instagram tag friends (55, feature 011): minimum friends to tag (1–5); null in every other type.</summary>
    public int? MinMentions { get; set; }
    /// <summary>
    /// Feature 014 (research R3): the target is the brand profile of the entry network (or the brand
    /// website for VisitPage), resolved on read; <see cref="TargetUrl"/> stays null.
    /// </summary>
    public bool UseBrandProfile { get; set; }

    public virtual Campaign Campaign { get; set; }
    public virtual ICollection<CampaignEntryOption> CampaignEntryOptions { get; set; } = new List<CampaignEntryOption>();
    /// <summary>Completions of this entry (one per participant, or one per day when <see cref="Daily"/>).</summary>
    public virtual ICollection<ClientEntry> ClientEntries { get; set; } = new List<ClientEntry>();
}
