using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Answer of <c>POST api/Public/complete-entry</c> (contracts/entry-methods-api.md §4). Refusals
/// keep HTTP 200 with <c>sucesso: false</c> plus <see cref="Code"/> (one of
/// <see cref="EntryCompletionCodes"/>); the fields that do not apply are omitted from the JSON.
/// </summary>
public class EntryCompletionResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; }

    [JsonPropertyName("mensagem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Mensagem { get; set; }

    [JsonPropertyName("code")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Code { get; set; }

    [JsonPropertyName("entriesEarned")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EntriesEarned { get; set; }

    [JsonPropertyName("totalEntries")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TotalEntries { get; set; }

    /// <summary>UTC (timestamp without time zone, as stored).</summary>
    [JsonPropertyName("completedAt")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? CompletedAt { get; set; }

    /// <summary>Only with <see cref="EntryCompletionCodes.LOCKED"/>: points still needed to unlock the entry.</summary>
    [JsonPropertyName("pointsMissing")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? PointsMissing { get; set; }

    public static EntryCompletionResult Success(int entriesEarned, int totalEntries, DateTime completedAt) => new()
    {
        Sucesso = true,
        EntriesEarned = entriesEarned,
        TotalEntries = totalEntries,
        CompletedAt = completedAt
    };

    public static EntryCompletionResult Refuse(string code, string mensagem, int? pointsMissing = null) => new()
    {
        Sucesso = false,
        Code = code,
        Mensagem = mensagem,
        PointsMissing = pointsMissing
    };
}

/// <summary>Refusal codes of <c>complete-entry</c>, evaluated in this order.</summary>
public static class EntryCompletionCodes
{
    public const string INVALID_REQUEST = "invalid_request";
    public const string CLIENT_NOT_FOUND = "client_not_found";
    public const string ENTRY_NOT_FOUND = "entry_not_found";
    public const string CAMPAIGN_CLOSED = "campaign_closed";
    public const string ENTRY_TYPE_UNAVAILABLE = "entry_type_unavailable";
    public const string MANDATORY_PENDING = "mandatory_pending";
    public const string LOCKED = "locked";
    public const string ALREADY_COMPLETED = "already_completed";
    public const string ALREADY_COMPLETED_TODAY = "already_completed_today";
}
