using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.AccessToken;

/// <summary>Body of <c>POST api/AccessToken/insert</c>.</summary>
public class AccessTokenInsertInfo
{
    /// <summary>1–60 characters after trim.</summary>
    [JsonPropertyName("name")]
    public string Name { get; set; }

    /// <summary>
    /// Expiration (the panel sends the end of the chosen day in the browser time zone, as UTC).
    /// Must be more than 1 hour and at most 366 days from now.
    /// </summary>
    [JsonPropertyName("expiresAt")]
    public DateTime ExpiresAt { get; set; }
}
