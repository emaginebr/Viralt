using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

public class CampaignEntryDefinitionInfo
{
    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    [JsonPropertyName("campaignId")]
    public long CampaignId { get; set; }

    [JsonPropertyName("entryType")]
    public int EntryType { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; }

    [JsonPropertyName("entries")]
    public int Entries { get; set; }

    [JsonPropertyName("daily")]
    public bool Daily { get; set; }

    [JsonPropertyName("mandatory")]
    public bool Mandatory { get; set; }

    [JsonPropertyName("entryLabel")]
    public string EntryLabel { get; set; }

    /// <summary>
    /// Private organizer value (secret code of <see cref="EntryActionType.SecretCode"/>). Only in
    /// this organizer DTO: never exposed by GraphQL or by the public endpoints.
    /// </summary>
    [JsonPropertyName("entryValue")]
    public string EntryValue { get; set; }

    [JsonPropertyName("unlockAfterPoints")]
    public int UnlockAfterPoints { get; set; }

    [JsonPropertyName("sortOrder")]
    public int SortOrder { get; set; }

    [JsonPropertyName("icon")]
    public string Icon { get; set; }

    [JsonPropertyName("instructions")]
    public string Instructions { get; set; }

    [JsonPropertyName("requireVerification")]
    public bool RequireVerification { get; set; }

    /// <summary>
    /// Target of the entry. With <see cref="UseBrandProfile"/> it is ignored on input (stored null) and,
    /// on read, resolved from the brand profile of the entry network (or the brand website for VisitPage).
    /// </summary>
    [JsonPropertyName("targetUrl")]
    public string TargetUrl { get; set; }

    /// <summary>
    /// Feature 014 (research R3): the entry points to the brand profile of its network (or the brand
    /// website for VisitPage) instead of a URL of its own. Always true for Instagram follow/visit profile
    /// (2, 52) in campaigns with a brand; false = content link, which must belong to the brand.
    /// </summary>
    [JsonPropertyName("useBrandProfile")]
    public bool UseBrandProfile { get; set; }

    [JsonPropertyName("externalProvider")]
    public string ExternalProvider { get; set; }

    [JsonPropertyName("externalEntryId")]
    public string ExternalEntryId { get; set; }

    /// <summary>Event start of <see cref="EntryActionType.AddToCalendar"/> (optional; default = campaign start).</summary>
    [JsonPropertyName("eventStartAt")]
    public DateTime? EventStartAt { get; set; }

    /// <summary>Event end of <see cref="EntryActionType.AddToCalendar"/> (optional; default = campaign end, which must then exist).</summary>
    [JsonPropertyName("eventEndAt")]
    public DateTime? EventEndAt { get; set; }

    /// <summary>Refer a friend (3): referrals that earn points (1–1000); null = no limit.</summary>
    [JsonPropertyName("referralLimit")]
    public int? ReferralLimit { get; set; }

    /// <summary>Loyalty bonus (47): minimum previous campaigns of the same organizer (1–10; null → 1).</summary>
    [JsonPropertyName("minPreviousCampaigns")]
    public int? MinPreviousCampaigns { get; set; }

    /// <summary>Survey (46): 1–10 questions (stored as jsonb in <c>campaign_entries.survey_data</c>).</summary>
    [JsonPropertyName("survey")]
    public EntrySurveyInfo Survey { get; set; }

    /// <summary>Instagram tag friends (55, feature 011): minimum friends to tag (1–5); null in every other type.</summary>
    [JsonPropertyName("minMentions")]
    public int? MinMentions { get; set; }

    /// <summary>
    /// Owner only (<c>GET api/CampaignEntry/list/{campaignId}</c>, feature 011 research R9): completions
    /// of this entry by status. Null (omitted) in the insert/update answers.
    /// </summary>
    [JsonPropertyName("stats")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public EntryStatsInfo Stats { get; set; }
}

public class CampaignEntryReorderInfo
{
    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    [JsonPropertyName("sortOrder")]
    public int SortOrder { get; set; }
}
