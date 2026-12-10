using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tools;

/// <summary>Shared plumbing of the tool classes (API client, error handling, argument checks).</summary>
public abstract class ToolBase
{
    protected ToolBase(ViraltApiClient api, ILogger logger)
    {
        Api = api;
        Logger = logger;
    }

    protected ViraltApiClient Api { get; }

    protected ILogger Logger { get; }

    protected Task<CallToolResult> Run(Func<Task<CallToolResult>> body) => ToolResults.RunAsync(body, Logger);

    protected static void RequirePositive(long value, string name)
    {
        if (value <= 0)
            throw ViraltApiException.InvalidArgument($"{name} must be a positive id taken from a list/get tool.");
    }

    protected static void RequireText(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw ViraltApiException.InvalidArgument($"{name} is required.");
    }

    /// <summary>First item of a GraphQL list root field (<c>campaignById</c>, <c>clientById</c>…) or NOT_FOUND.</summary>
    protected static JsonObject FirstOrNotFound(JsonObject data, string rootField, string? message = null)
    {
        if (data[rootField] is JsonArray list && list.Count > 0 && list[0] is JsonObject item)
            return item;
        throw ViraltApiException.NotFound(message);
    }

    /// <summary>NOT_FOUND when <c>campaignById</c> of the same query is empty (campaign missing or of another owner).</summary>
    protected static void EnsureCampaignOwned(JsonObject data) =>
        FirstOrNotFound(data, "campaignById", "Campanha não encontrada (ou não pertence a esta conta).");

    protected static string PageText(JsonObject page, string what)
    {
        var count = (page["items"] as JsonArray)?.Count ?? 0;
        var total = page["totalCount"]?.GetValue<int>() ?? count;
        var more = page["hasMore"]?.GetValue<bool>() == true ? $" More available: call again with skip={page["nextSkip"]}." : string.Empty;
        return $"{count} of {total} {what}.{more}";
    }
}
