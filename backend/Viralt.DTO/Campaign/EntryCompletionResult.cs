using System;
using System.Collections.Generic;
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

    /// <summary>Only with <see cref="EntryCompletionCodes.TOO_MANY_ATTEMPTS"/>: seconds until a new secret code attempt is accepted.</summary>
    [JsonPropertyName("retryAfterSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RetryAfterSeconds { get; set; }

    /// <summary>
    /// Only on <c>submit-entry</c> success (feature 009): moderation status of the new row
    /// (<see cref="ClientEntryStatus.PENDING"/>).
    /// </summary>
    [JsonPropertyName("status")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Status { get; set; }

    /// <summary>Only with <see cref="EntryCompletionCodes.INVALID_SURVEY"/>: one message per question, <c>"{questionId}: …"</c>.</summary>
    [JsonPropertyName("erros")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string> Erros { get; set; }

    public static EntryCompletionResult Success(int entriesEarned, int totalEntries, DateTime completedAt) => new()
    {
        Sucesso = true,
        EntriesEarned = entriesEarned,
        TotalEntries = totalEntries,
        CompletedAt = completedAt
    };

    /// <summary>File received and waiting for moderation: 0 points now, total unchanged (feature 009).</summary>
    public static EntryCompletionResult Pending(int totalEntries, DateTime completedAt) => new()
    {
        Sucesso = true,
        Status = ClientEntryStatus.PENDING,
        EntriesEarned = 0,
        TotalEntries = totalEntries,
        CompletedAt = completedAt
    };

    public static EntryCompletionResult Refuse(string code, string mensagem, int? pointsMissing = null,
        int? retryAfterSeconds = null, IReadOnlyList<string> erros = null) => new()
    {
        Sucesso = false,
        Code = code,
        Mensagem = mensagem,
        PointsMissing = pointsMissing,
        RetryAfterSeconds = retryAfterSeconds,
        Erros = erros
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

    // Per-type answer checks (feature 008, contracts/api.md), evaluated after the rules above.
    /// <summary>Secret code: too many wrong attempts in a row; see <c>retryAfterSeconds</c>.</summary>
    public const string TOO_MANY_ATTEMPTS = "TOO_MANY_ATTEMPTS";
    /// <summary>Secret code: the value does not match the organizer's code.</summary>
    public const string WRONG_CODE = "WRONG_CODE";
    /// <summary>Bonus question: blank answer or longer than 300 characters.</summary>
    public const string INVALID_ANSWER = "INVALID_ANSWER";
    /// <summary>Crypto wallet: not 26–128 characters of <c>[A-Za-z0-9:_-]</c>.</summary>
    public const string INVALID_WALLET = "INVALID_WALLET";

    // Level 3 (feature 009, research R11).
    /// <summary>Upload file / manual purchase: <c>complete-entry</c> used, or <c>submit-entry</c> without a file.</summary>
    public const string FILE_REQUIRED = "FILE_REQUIRED";
    /// <summary><c>submit-entry</c>: not JPG, PNG, WEBP, GIF or PDF (detected by the file signature).</summary>
    public const string INVALID_FILE_TYPE = "INVALID_FILE_TYPE";
    /// <summary><c>submit-entry</c>: file larger than 10 MB.</summary>
    public const string FILE_TOO_LARGE = "FILE_TOO_LARGE";
    /// <summary>A submission of the same entry is still waiting for moderation.</summary>
    public const string SUBMISSION_PENDING = "SUBMISSION_PENDING";
    /// <summary>Refer a friend: points are credited automatically when a friend signs up.</summary>
    public const string REFERRAL_AUTOMATIC = "REFERRAL_AUTOMATIC";
    /// <summary>Survey: missing required answer, unknown question/option or invalid cardinality; see <c>erros</c>.</summary>
    public const string INVALID_SURVEY = "INVALID_SURVEY";
    /// <summary>Newsletter: <c>consent</c> is not <c>true</c>.</summary>
    public const string CONSENT_REQUIRED = "CONSENT_REQUIRED";
    /// <summary>Newsletter / loyalty bonus: the participant has no e-mail.</summary>
    public const string EMAIL_REQUIRED = "EMAIL_REQUIRED";
    /// <summary>Loyalty bonus: not enough previous campaigns of the same organizer (fixed message, no numbers).</summary>
    public const string LOYALTY_NOT_ELIGIBLE = "LOYALTY_NOT_ELIGIBLE";

    // Moderation and builder (feature 009, contracts/api.md §1 and §4).
    /// <summary>Approve/reject of a submission already decided (HTTP 409).</summary>
    public const string SUBMISSION_ALREADY_REVIEWED = "SUBMISSION_ALREADY_REVIEWED";
    /// <summary>Approve/reject of a submission whose entry was deleted (HTTP 409).</summary>
    public const string SUBMISSION_ENTRY_DELETED = "SUBMISSION_ENTRY_DELETED";
    /// <summary>Builder: the campaign already has a refer-a-friend entry (HTTP 400).</summary>
    public const string DUPLICATE_REFERRAL_ENTRY = "DUPLICATE_REFERRAL_ENTRY";

    // E-mail confirmation and invites (feature 010, research R13).
    /// <summary>The campaign requires a confirmed e-mail (rule 4b), or confirm-email (50) before the link was opened.</summary>
    public const string EMAIL_NOT_CONFIRMED = "EMAIL_NOT_CONFIRMED";
    /// <summary>Send/resend of the confirmation link when the e-mail is already confirmed.</summary>
    public const string EMAIL_ALREADY_CONFIRMED = "EMAIL_ALREADY_CONFIRMED";
    /// <summary>Confirmation link unknown, tampered or for another e-mail.</summary>
    public const string INVALID_CONFIRMATION_LINK = "INVALID_CONFIRMATION_LINK";
    /// <summary>Confirmation link older than 24 hours.</summary>
    public const string CONFIRMATION_LINK_EXPIRED = "CONFIRMATION_LINK_EXPIRED";
    /// <summary>Confirmation link already used (or replaced by a newer one).</summary>
    public const string CONFIRMATION_LINK_USED = "CONFIRMATION_LINK_USED";
    /// <summary>Too many confirmation requests for the same owner; see <c>retryAfterSeconds</c>.</summary>
    public const string CONFIRMATION_RATE_LIMITED = "CONFIRMATION_RATE_LIMITED";
    /// <summary>Invite by e-mail (51): completed only through <c>invite-friends</c>.</summary>
    public const string USE_INVITE_FORM = "USE_INVITE_FORM";
    /// <summary><c>invite-friends</c>: none of the e-mails was sent; see <c>results</c>.</summary>
    public const string NO_INVITE_SENT = "NO_INVITE_SENT";
    /// <summary>Builder: the campaign already has an invite-by-e-mail entry (HTTP 400).</summary>
    public const string DUPLICATE_INVITE_ENTRY = "DUPLICATE_INVITE_ENTRY";
    /// <summary>Builder: the campaign already has a confirm-e-mail entry (HTTP 400).</summary>
    public const string DUPLICATE_CONFIRM_EMAIL_ENTRY = "DUPLICATE_CONFIRM_EMAIL_ENTRY";
    /// <summary>The e-mail provider refused or failed (send-confirmation / resend-confirmation).</summary>
    public const string SEND_FAILED = "SEND_FAILED";
}
