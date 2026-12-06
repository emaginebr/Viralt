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

    [JsonPropertyName("targetUrl")]
    public string TargetUrl { get; set; }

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
}

public class CampaignEntryReorderInfo
{
    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    [JsonPropertyName("sortOrder")]
    public int SortOrder { get; set; }
}
