using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.AccessToken;

/// <summary>Answer of <c>GET api/AccessToken/list</c>: tokens of the current organizer, newest first.</summary>
public class AccessTokenListResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("mensagem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Mensagem { get; set; }

    [JsonPropertyName("erros")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IEnumerable<string> Erros { get; set; }

    [JsonPropertyName("tokens")]
    public IEnumerable<AccessTokenInfo> Tokens { get; set; }

    /// <summary>Tokens neither revoked nor expired (they count towards <see cref="MaxActive"/>).</summary>
    [JsonPropertyName("activeCount")]
    public int ActiveCount { get; set; }

    [JsonPropertyName("maxActive")]
    public int MaxActive { get; set; }
}
