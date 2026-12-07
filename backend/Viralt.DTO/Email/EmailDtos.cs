using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Viralt.DTO.Campaign;

namespace Viralt.DTO.Email;

/// <summary>Body of <c>POST api/auth/confirm-email</c> and <c>POST api/Public/confirm-email</c>.</summary>
public class ConfirmEmailRequest
{
    /// <summary>Code of the confirmation link (never stored; only its SHA-256 is).</summary>
    [JsonPropertyName("code")]
    public string Code { get; set; }
}

/// <summary>
/// Answer of the confirm-email endpoints (feature 010, contracts/api.md §1 and §2). Errors carry
/// <see cref="Code"/> (<c>INVALID_CONFIRMATION_LINK</c>, <c>CONFIRMATION_LINK_EXPIRED</c>,
/// <c>CONFIRMATION_LINK_USED</c>); fields that do not apply are omitted from the JSON.
/// </summary>
public class ConfirmEmailResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; }

    [JsonPropertyName("mensagem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Mensagem { get; set; }

    [JsonPropertyName("code")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Code { get; set; }

    /// <summary>Participant only: slug of the campaign (also on expired/used links, to offer a new one).</summary>
    [JsonPropertyName("campaignSlug")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string CampaignSlug { get; set; }

    /// <summary>Participant only: points of the confirm-e-mail entry (50) credited by this call (0 = none).</summary>
    [JsonPropertyName("entriesEarned")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? EntriesEarned { get; set; }

    [JsonPropertyName("totalEntries")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TotalEntries { get; set; }

    public static ConfirmEmailResult Fail(string code, string mensagem, string campaignSlug = null) => new()
    {
        Sucesso = false,
        Code = code,
        Mensagem = mensagem,
        CampaignSlug = campaignSlug
    };
}

/// <summary>Body of <c>POST api/Public/send-confirmation</c>.</summary>
public class SendConfirmationRequest
{
    /// <summary>Secret participant token.</summary>
    [JsonPropertyName("token")]
    public string Token { get; set; }
}

/// <summary>
/// Answer of the "send me the link" endpoints (<c>api/Public/send-confirmation</c>,
/// <c>api/auth/resend-confirmation</c>). Refusals carry <see cref="Code"/> and, for
/// <c>CONFIRMATION_RATE_LIMITED</c>, <see cref="RetryAfterSeconds"/>.
/// </summary>
public class EmailSendResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; }

    [JsonPropertyName("mensagem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Mensagem { get; set; }

    [JsonPropertyName("code")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Code { get; set; }

    [JsonPropertyName("retryAfterSeconds")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? RetryAfterSeconds { get; set; }

    public static EmailSendResult Sent(string mensagem = null) => new() { Sucesso = true, Mensagem = mensagem };

    public static EmailSendResult Fail(string code, string mensagem, int? retryAfterSeconds = null) => new()
    {
        Sucesso = false,
        Code = code,
        Mensagem = mensagem,
        RetryAfterSeconds = retryAfterSeconds
    };
}

/// <summary>Body of <c>POST api/Public/invite-friends</c> (feature 010, contracts/api.md §3).</summary>
public class InviteFriendsRequest
{
    /// <summary>Secret participant token.</summary>
    [JsonPropertyName("token")]
    public string Token { get; set; }

    /// <summary>Invite-by-e-mail entry (51) of the participant's campaign.</summary>
    [JsonPropertyName("entryId")]
    public long EntryId { get; set; }

    /// <summary>1 to 5 friend e-mails.</summary>
    [JsonPropertyName("emails")]
    public List<string> Emails { get; set; }
}

/// <summary>Outcome of one e-mail of <c>invite-friends</c>; <see cref="Status"/> is one of <see cref="EmailInviteStatus"/>.</summary>
public class InviteEmailResult
{
    [JsonPropertyName("email")]
    public string Email { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; }
}

/// <summary>
/// Answer of <c>invite-friends</c>: the <see cref="EntryCompletionResult"/> shape (refusals of the
/// completion rules keep their <c>code</c>) plus one <see cref="Results"/> item per e-mail.
/// </summary>
public class InviteFriendsResult : EntryCompletionResult
{
    [JsonPropertyName("results")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<InviteEmailResult> Results { get; set; }

    /// <summary>Copy of a refusal of the shared completion rules.</summary>
    public static InviteFriendsResult FromRefusal(EntryCompletionResult refusal) => new()
    {
        Sucesso = false,
        Code = refusal.Code,
        Mensagem = refusal.Mensagem,
        PointsMissing = refusal.PointsMissing,
        RetryAfterSeconds = refusal.RetryAfterSeconds,
        Erros = refusal.Erros
    };
}

/// <summary>Per-e-mail status of <c>invite-friends</c>, checked in this order (contracts/api.md §3).</summary>
public static class EmailInviteStatus
{
    public const string SENT = "sent";
    public const string INVALID_EMAIL = "INVALID_EMAIL";
    public const string SELF = "SELF";
    public const string DUPLICATE = "DUPLICATE";
    public const string ALREADY_INVITED = "ALREADY_INVITED";
    public const string ALREADY_REGISTERED = "ALREADY_REGISTERED";
    public const string LIMIT_REACHED = "LIMIT_REACHED";
    public const string SEND_FAILED = "SEND_FAILED";
}

/// <summary>Owner of an e-mail confirmation token (<c>email_confirmation_tokens.purpose</c>).</summary>
public enum EmailConfirmationPurpose
{
    /// <summary>Organizer account (<c>user_id</c>).</summary>
    Account = 1,
    /// <summary>Campaign participant (<c>client_id</c>).</summary>
    Participant = 2
}
