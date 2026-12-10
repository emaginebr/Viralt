using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.AccessToken;

/// <summary>
/// Personal access token of the organizer as listed in the panel (feature 013, data-model). Never
/// carries the value nor the hash: only the 12-character display prefix (<c>vrt_pat_XXXX</c>).
/// </summary>
public class AccessTokenInfo
{
    [JsonPropertyName("patId")]
    public long PatId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("tokenPrefix")]
    public string TokenPrefix { get; set; }

    /// <summary>UTC.</summary>
    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC.</summary>
    [JsonPropertyName("expiresAt")]
    public DateTime ExpiresAt { get; set; }

    /// <summary>UTC; updated at most once per minute.</summary>
    [JsonPropertyName("lastUsedAt")]
    public DateTime? LastUsedAt { get; set; }

    /// <summary>UTC; definitive once filled.</summary>
    [JsonPropertyName("revokedAt")]
    public DateTime? RevokedAt { get; set; }

    /// <summary>Derived status: <see cref="AccessTokenStatus"/> (<c>active</c>, <c>expiring</c>, <c>expired</c>, <c>revoked</c>).</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }
}

/// <summary>Values of <see cref="AccessTokenInfo.Status"/> (derived, never stored).</summary>
public static class AccessTokenStatus
{
    public const string ACTIVE = "active";
    /// <summary>Active and expiring in 7 days or less.</summary>
    public const string EXPIRING = "expiring";
    public const string EXPIRED = "expired";
    public const string REVOKED = "revoked";
}

/// <summary>Machine-readable codes of the access token routes and of the token authentication (feature 013).</summary>
public static class AccessTokenCodes
{
    public const string NAME_REQUIRED = "NAME_REQUIRED";
    public const string NAME_TOO_LONG = "NAME_TOO_LONG";
    public const string EXPIRES_AT_INVALID = "EXPIRES_AT_INVALID";
    public const string TOO_MANY_TOKENS = "TOO_MANY_TOKENS";
    /// <summary>401: invalid, expired or revoked token, or missing/blocked user (one answer for every case).</summary>
    public const string TOKEN_INVALID = "TOKEN_INVALID";
    /// <summary>403: route that only accepts the panel session (JWT), called with a personal access token.</summary>
    public const string INTERACTIVE_SESSION_REQUIRED = "INTERACTIVE_SESSION_REQUIRED";
}
