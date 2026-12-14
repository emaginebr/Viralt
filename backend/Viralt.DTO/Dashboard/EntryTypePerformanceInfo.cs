using System.Text.Json.Serialization;

namespace Viralt.DTO.Dashboard;

/// <summary>Return of one entry action type in the period (feature 018): approved completions only.</summary>
public class EntryTypePerformanceInfo
{
    /// <summary>Value of <c>EntryActionType</c>.</summary>
    [JsonPropertyName("entryType")]
    public int EntryType { get; set; }

    [JsonPropertyName("completions")]
    public int Completions { get; set; }

    [JsonPropertyName("points")]
    public long Points { get; set; }

    /// <summary>Distinct participants.</summary>
    [JsonPropertyName("participants")]
    public int Participants { get; set; }

    /// <summary>Distinct campaigns with this type completed.</summary>
    [JsonPropertyName("campaigns")]
    public int Campaigns { get; set; }
}
