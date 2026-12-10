using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Results of the tools (contracts/mcp-tools.md, "Convenções"): success → <c>structuredContent</c>
/// (camelCase JSON, the same as the API) + a short text; failure → <c>isError: true</c>, text
/// <c>"{code}: {mensagem}"</c> and <c>structuredContent { code, mensagem, erros }</c>.
/// </summary>
public static class ToolResults
{
    /// <summary>Success with <paramref name="structured"/> (wrapped in <c>{ result }</c> when it is not an object).</summary>
    public static CallToolResult Ok(JsonNode? structured, string text)
    {
        var obj = structured switch
        {
            JsonObject o => o,
            null => new JsonObject { ["sucesso"] = true },
            _ => new JsonObject { ["result"] = structured }
        };

        return new CallToolResult
        {
            StructuredContent = ToElement(obj),
            Content = new List<ContentBlock> { new TextContentBlock { Text = text } }
        };
    }

    /// <summary>Failure result of a mapped API (or MCP-side) error.</summary>
    public static CallToolResult Error(ViraltApiException error)
    {
        var structured = new JsonObject
        {
            ["code"] = error.Code,
            ["mensagem"] = error.Mensagem,
            ["erros"] = new JsonArray(error.Erros.Select(e => (JsonNode?)JsonValue.Create(e)).ToArray())
        };
        if (error.RetryAfterSeconds is int retry)
            structured["retryAfterSeconds"] = retry;

        var text = $"{error.Code}: {error.Mensagem}";
        if (error.Erros.Count > 0)
            text += " (" + string.Join("; ", error.Erros) + ")";
        if (error.RetryAfterSeconds is int seconds)
            text += $" Retry after {seconds} s.";

        return new CallToolResult
        {
            IsError = true,
            StructuredContent = ToElement(structured),
            Content = new List<ContentBlock> { new TextContentBlock { Text = text } }
        };
    }

    /// <summary>
    /// Runs a tool body and turns <see cref="ViraltApiException"/> into an error result. Unexpected
    /// exceptions become <c>INTERNAL_ERROR</c> without details (only the type is logged).
    /// </summary>
    public static async Task<CallToolResult> RunAsync(Func<Task<CallToolResult>> body, ILogger logger)
    {
        try
        {
            return await body();
        }
        catch (ViraltApiException ex)
        {
            return Error(ex);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogError("Unexpected failure in an MCP tool ({ExceptionType})", ex.GetType().Name);
            return Error(new ViraltApiException(ApiErrorCodes.INTERNAL_ERROR, ApiErrorCodes.INTERNAL_ERROR_MESSAGE));
        }
    }

    /// <summary>Code of an error result (<c>structuredContent.code</c>), for the call log.</summary>
    public static string? ErrorCode(CallToolResult result)
    {
        if (result.IsError != true)
            return null;
        if (result.StructuredContent is JsonElement { ValueKind: JsonValueKind.Object } element
            && element.TryGetProperty("code", out var code) && code.ValueKind == JsonValueKind.String)
            return code.GetString();
        return "ERROR";
    }

    private static JsonElement ToElement(JsonObject obj) => JsonSerializer.SerializeToElement(obj);
}
