using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Answer stored by a participant for an answer-type entry (bonus question, secret code, crypto
/// wallet, survey), returned to the campaign owner by <c>GET api/Client/answers/{campaignId}</c>
/// (feature 008 research R7; feature 009 research R8). <see cref="Value"/> and <see cref="Answers"/>
/// are plain text and must always be rendered escaped.
/// </summary>
public class EntryAnswerInfo
{
    [JsonPropertyName("clientId")]
    public long ClientId { get; set; }

    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    /// <summary>One of <see cref="EntryActionTypes.AnswerTypes"/> (7, 8, 22 or 46).</summary>
    [JsonPropertyName("entryType")]
    public int EntryType { get; set; }

    /// <summary>Entry label (<c>campaign_entries.title</c>).</summary>
    [JsonPropertyName("entryTitle")]
    public string EntryTitle { get; set; }

    /// <summary>Trimmed answer (<c>client_entries.entry_value</c>); null for the survey.</summary>
    [JsonPropertyName("value")]
    public string Value { get; set; }

    /// <summary>Survey (46) only: snapshot of <c>client_entries.answer_data</c> (question text of the time).</summary>
    [JsonPropertyName("answers")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<EntrySurveyAnswerSnapshot> Answers { get; set; }

    /// <summary>UTC (timestamp without time zone, as stored).</summary>
    [JsonPropertyName("completedAt")]
    public DateTime CompletedAt { get; set; }
}
