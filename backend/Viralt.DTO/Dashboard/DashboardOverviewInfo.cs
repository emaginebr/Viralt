using System.Collections.Generic;
using System.Text.Json.Serialization;
using Viralt.DTO.Campaign;

namespace Viralt.DTO.Dashboard;

/// <summary>
/// Account overview (feature 018, <c>GET api/Dashboard/overview</c>): totals, new participants per day,
/// return per entry type and top campaigns of every readable campaign (own and teams). No personal data.
/// </summary>
public class DashboardOverviewInfo
{
    /// <summary>7, 30 or 90.</summary>
    [JsonPropertyName("days")]
    public int Days { get; set; }

    /// <summary>Effective IANA time zone.</summary>
    [JsonPropertyName("timezone")]
    public string Timezone { get; set; }

    /// <summary><c>yyyy-MM-dd</c>, first day of the period in the time zone.</summary>
    [JsonPropertyName("from")]
    public string From { get; set; }

    /// <summary><c>yyyy-MM-dd</c>, today in the time zone.</summary>
    [JsonPropertyName("to")]
    public string To { get; set; }

    [JsonPropertyName("totals")]
    public DashboardTotalsInfo Totals { get; set; } = new();

    [JsonPropertyName("periodParticipants")]
    public int PeriodParticipants { get; set; }

    [JsonPropertyName("daily")]
    public IList<DailyRegistrationInfo> Daily { get; set; } = new List<DailyRegistrationInfo>();

    [JsonPropertyName("entryTypes")]
    public IList<EntryTypePerformanceInfo> EntryTypes { get; set; } = new List<EntryTypePerformanceInfo>();

    [JsonPropertyName("topCampaigns")]
    public IList<TopCampaignInfo> TopCampaigns { get; set; } = new List<TopCampaignInfo>();

    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("mensagem")]
    public string Mensagem { get; set; }

    [JsonPropertyName("erros")]
    public IEnumerable<string> Erros { get; set; }
}
