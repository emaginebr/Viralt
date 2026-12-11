using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Performance of a campaign (feature 015, <c>GET api/Campaign/performance/{campaignId}</c>, owner
/// only): new valid participants per day in the campaign time zone (zero days included) and the
/// return of every current entry method (approved completions of non-disqualified participants).
/// </summary>
public class CampaignPerformanceInfo
{
    [JsonPropertyName("campaignId")]
    public long CampaignId { get; set; }

    /// <summary>IANA time zone used for the days (the campaign's or <c>America/Sao_Paulo</c>).</summary>
    [JsonPropertyName("timezone")]
    public string Timezone { get; set; }

    /// <summary>First day of the series (<c>yyyy-MM-dd</c>); null when the series is empty.</summary>
    [JsonPropertyName("from")]
    public string From { get; set; }

    /// <summary>Last day of the series (<c>yyyy-MM-dd</c>); null when the series is empty.</summary>
    [JsonPropertyName("to")]
    public string To { get; set; }

    /// <summary>Valid (not disqualified) participants, without the 366-day cut of the series.</summary>
    [JsonPropertyName("totalParticipants")]
    public int TotalParticipants { get; set; }

    [JsonPropertyName("daily")]
    public IList<DailyRegistrationInfo> Daily { get; set; } = new List<DailyRegistrationInfo>();

    /// <summary>Every current entry of the campaign, best first.</summary>
    [JsonPropertyName("entries")]
    public IList<EntryPerformanceInfo> Entries { get; set; } = new List<EntryPerformanceInfo>();

    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("mensagem")]
    public string Mensagem { get; set; }

    [JsonPropertyName("erros")]
    public IEnumerable<string> Erros { get; set; }
}

/// <summary>New valid participants on one day of the campaign time zone.</summary>
public class DailyRegistrationInfo
{
    /// <summary>Day in the campaign time zone (<c>yyyy-MM-dd</c>).</summary>
    [JsonPropertyName("date")]
    public string Date { get; set; }

    [JsonPropertyName("registrations")]
    public int Registrations { get; set; }
}

/// <summary>Return of one entry method: approved completions, points and distinct participants.</summary>
public class EntryPerformanceInfo
{
    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; }

    /// <summary><c>EntryActionType</c> value.</summary>
    [JsonPropertyName("entryType")]
    public int EntryType { get; set; }

    /// <summary>Approved completions (a daily entry counts one per day).</summary>
    [JsonPropertyName("completions")]
    public int Completions { get; set; }

    /// <summary>Sum of the points earned by those completions.</summary>
    [JsonPropertyName("points")]
    public long Points { get; set; }

    /// <summary>Distinct participants with at least one approved completion.</summary>
    [JsonPropertyName("participants")]
    public int Participants { get; set; }
}
