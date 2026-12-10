using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;

namespace Viralt.Mcp.Api;

/// <summary>Serializer of the HTTP error bodies written by the MCP middlewares (accents kept readable).</summary>
public static class McpJson
{
    public static readonly JsonSerializerOptions ErrorBody = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };
}
