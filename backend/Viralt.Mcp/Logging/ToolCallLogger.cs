using System.Diagnostics;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Viralt.Mcp.Auth;
using Viralt.Mcp.Tools;

namespace Viralt.Mcp.Logging;

/// <summary>
/// Call log of the tools (research R10, FR-025): token prefix (12 characters), tool name, status
/// (<c>ok</c> or the error code) and duration in ms. Never the token value, the arguments, file
/// contents or the responses.
/// </summary>
public static class ToolCallLogger
{
    public const string LOGGER_CATEGORY = "Viralt.Mcp.ToolCalls";

    /// <summary>Filter for <c>WithRequestFilters(f =&gt; f.AddCallToolFilter(...))</c>.</summary>
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> Filter(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
        async (context, cancellationToken) =>
        {
            var services = context.Services;
            var logger = services?.GetService<ILoggerFactory>()?.CreateLogger(LOGGER_CATEGORY);
            var prefix = services?.GetService<ICurrentToken>()?.Prefix ?? "-";
            var tool = context.Params?.Name ?? "-";
            var watch = Stopwatch.StartNew();

            try
            {
                var result = await next(context, cancellationToken);
                Log(logger, prefix, tool, ToolResults.ErrorCode(result) ?? "ok", watch.ElapsedMilliseconds);
                return result;
            }
            catch (OperationCanceledException)
            {
                Log(logger, prefix, tool, "CANCELLED", watch.ElapsedMilliseconds);
                throw;
            }
            catch (Exception ex)
            {
                Log(logger, prefix, tool, "EXCEPTION:" + ex.GetType().Name, watch.ElapsedMilliseconds);
                throw;
            }
        };

    private static void Log(ILogger? logger, string prefix, string tool, string status, long elapsedMs) =>
        logger?.LogInformation("MCP tool call token={TokenPrefix} tool={Tool} status={Status} durationMs={DurationMs}",
            prefix, tool, status, elapsedMs);
}
