using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Answer stored by a participant for an answer-type entry (bonus question, secret code, crypto
/// wallet), returned to the campaign owner by <c>GET api/Client/answers/{campaignId}</c>
/// (feature 008, research R7). <see cref="Value"/> is plain text and must always be rendered escaped.
/// </summary>
public class EntryAnswerInfo
{
    [JsonPropertyName("clientId")]
    public long ClientId { get; set; }

    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    /// <summary>One of <see cref="EntryActionTypes.AnswerTypes"/> (7, 8 or 22).</summary>
    [JsonPropertyName("entryType")]
    public int EntryType { get; set; }

    /// <summary>Entry label (<c>campaign_entries.title</c>).</summary>
    [JsonPropertyName("entryTitle")]
    public string EntryTitle { get; set; }

    /// <summary>Trimmed answer (<c>client_entries.entry_value</c>).</summary>
    [JsonPropertyName("value")]
    public string Value { get; set; }

    /// <summary>UTC (timestamp without time zone, as stored).</summary>
    [JsonPropertyName("completedAt")]
    public DateTime CompletedAt { get; set; }
}
