using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// A file submission (upload file 5 / manual purchase 16) as seen by the campaign owner in the
/// moderation list (feature 009, contracts/api.md §4). The S3 key is never part of it: the file
/// is opened through <c>GET api/Client/submission-file/{clientEntryId}</c>.
/// </summary>
public class EntrySubmissionInfo
{
    [JsonPropertyName("clientEntryId")]
    public long ClientEntryId { get; set; }

    [JsonPropertyName("clientId")]
    public long ClientId { get; set; }

    [JsonPropertyName("clientName")]
    public string ClientName { get; set; }

    [JsonPropertyName("clientEmail")]
    public string ClientEmail { get; set; }

    /// <summary>Null when the entry was deleted afterwards.</summary>
    [JsonPropertyName("entryId")]
    public long? EntryId { get; set; }

    [JsonPropertyName("entryType")]
    public int? EntryType { get; set; }

    [JsonPropertyName("entryTitle")]
    public string EntryTitle { get; set; }

    /// <summary><see cref="ClientEntryStatus"/>: 1 approved, 2 pending, 3 rejected.</summary>
    [JsonPropertyName("status")]
    public int Status { get; set; }

    /// <summary>Manual purchase only (optional, up to 100 characters); plain text.</summary>
    [JsonPropertyName("orderNumber")]
    public string OrderNumber { get; set; }

    /// <summary>Type detected on upload (<c>image/jpeg</c>, <c>application/pdf</c>…).</summary>
    [JsonPropertyName("fileContentType")]
    public string FileContentType { get; set; }

    /// <summary>UTC (timestamp without time zone, as stored).</summary>
    [JsonPropertyName("submittedAt")]
    public DateTime SubmittedAt { get; set; }

    /// <summary>UTC; null while pending.</summary>
    [JsonPropertyName("reviewedAt")]
    public DateTime? ReviewedAt { get; set; }

    [JsonPropertyName("rejectionReason")]
    public string RejectionReason { get; set; }
}

/// <summary>Body of <c>POST api/Client/submissions/{clientEntryId}/reject</c>.</summary>
public class RejectSubmissionRequest
{
    /// <summary>Optional, up to 300 characters.</summary>
    [JsonPropertyName("reason")]
    public string Reason { get; set; }
}

/// <summary>
/// Participant input of <c>complete-entry</c> besides the token and the entry (feature 009):
/// <see cref="EntryValue"/> (level 2 answers), <see cref="Consent"/> (newsletter) and
/// <see cref="SurveyAnswers"/> (survey).
/// </summary>
public class EntryCompletionInput
{
    [JsonPropertyName("entryValue")]
    public string EntryValue { get; set; }

    [JsonPropertyName("consent")]
    public bool? Consent { get; set; }

    [JsonPropertyName("surveyAnswers")]
    public List<EntrySurveyAnswerInput> SurveyAnswers { get; set; }
}
