using System.Text.Json.Serialization;

namespace Viralt.DTO.Dashboard;

/// <summary>Campaign in the dashboard ranking (feature 018).</summary>
public class TopCampaignInfo
{
    [JsonPropertyName("campaignId")]
    public long CampaignId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; }

    [JsonPropertyName("slug")]
    public string Slug { get; set; }

    [JsonPropertyName("status")]
    public int Status { get; set; }

    [JsonPropertyName("periodParticipants")]
    public int PeriodParticipants { get; set; }

    [JsonPropertyName("totalParticipants")]
    public int TotalParticipants { get; set; }
}
