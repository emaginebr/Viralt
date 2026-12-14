using System.Text.Json.Serialization;

namespace Viralt.DTO.Dashboard;

/// <summary>Whole-history totals of the readable campaigns (feature 018).</summary>
public class DashboardTotalsInfo
{
    [JsonPropertyName("campaigns")]
    public int Campaigns { get; set; }

    /// <summary>Published campaigns (status 2).</summary>
    [JsonPropertyName("activeCampaigns")]
    public int ActiveCampaigns { get; set; }

    /// <summary>Participants that are not disqualified.</summary>
    [JsonPropertyName("participants")]
    public int Participants { get; set; }

    [JsonPropertyName("points")]
    public long Points { get; set; }

    [JsonPropertyName("referrals")]
    public int Referrals { get; set; }

    [JsonPropertyName("views")]
    public long Views { get; set; }
}
