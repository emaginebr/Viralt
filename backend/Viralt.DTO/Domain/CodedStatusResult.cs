using System.Text.Json.Serialization;

namespace Viralt.DTO.Domain;

/// <summary><see cref="StatusResult"/> plus a machine-readable <c>code</c> (e.g. 409 of the moderation).</summary>
public class CodedStatusResult : StatusResult
{
    [JsonPropertyName("code")]
    public string Code { get; set; }
}
