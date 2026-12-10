using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.AccessToken;

/// <summary>
/// Answer of <c>POST api/AccessToken/insert</c>. <see cref="Value"/> is the only moment the token
/// value exists outside the client: it is never stored (only its SHA-256) nor returned again.
/// </summary>
public class AccessTokenCreatedResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("mensagem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Mensagem { get; set; }

    [JsonPropertyName("erros")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IEnumerable<string> Erros { get; set; }

    [JsonPropertyName("token")]
    public AccessTokenInfo Token { get; set; }

    /// <summary><c>vrt_pat_</c> + 43 base64url characters (51 in total).</summary>
    [JsonPropertyName("value")]
    public string Value { get; set; }
}
