using System.Text.Json.Serialization;

namespace Viralt.DTO.AccessToken;

/// <summary>Answer of <c>GET api/AccessToken/settings</c>: what the "How to use" section of the panel needs.</summary>
public class McpSettingsInfo
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    /// <summary>Public address of the MCP server (<c>Mcp:PublicUrl</c>); empty when not configured.</summary>
    [JsonPropertyName("mcpUrl")]
    public string McpUrl { get; set; }

    [JsonPropertyName("tokenPrefix")]
    public string TokenPrefix { get; set; }

    [JsonPropertyName("maxActive")]
    public int MaxActive { get; set; }

    [JsonPropertyName("maxDays")]
    public int MaxDays { get; set; }
}
