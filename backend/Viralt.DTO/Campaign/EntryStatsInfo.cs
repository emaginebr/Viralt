using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Completions of one entry by moderation status (feature 011, research R9), returned to the owner
/// by <c>GET api/CampaignEntry/list/{campaignId}</c>. Rows of <c>client_entries</c>, so a daily entry
/// counts one per day.
/// </summary>
public class EntryStatsInfo
{
    [JsonPropertyName("approved")]
    public int Approved { get; set; }

    [JsonPropertyName("pending")]
    public int Pending { get; set; }

    [JsonPropertyName("rejected")]
    public int Rejected { get; set; }
}
