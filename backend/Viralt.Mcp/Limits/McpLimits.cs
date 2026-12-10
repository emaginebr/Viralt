using System.Globalization;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Viralt.Mcp.Api;
using Viralt.Mcp.Auth;

namespace Viralt.Mcp.Limits;

/// <summary>
/// Usage limits of the MCP server (research R5, FR-023): 60 requests per minute per token
/// (partitioned by the SHA-256 of the token, never by its value) and blocking by IP after repeated
/// 401 responses of the API (<see cref="AuthFailureTracker"/>). Every 429 carries <c>Retry-After</c>.
/// </summary>
public static class McpLimits
{
    public const int PERMITS_PER_MINUTE = 60;
    public const string RATE_LIMITED_CODE = "RATE_LIMITED";
    public const string RATE_LIMITED_MESSAGE = "Limite de 60 chamadas por minuto atingido para este token. Tente novamente em instantes.";
    public const string IP_BLOCKED_CODE = "TOO_MANY_INVALID_TOKENS";
    public const string IP_BLOCKED_MESSAGE = "Muitas tentativas com token inválido a partir deste endereço. Tente novamente em alguns minutos.";

    /// <summary>Fixed window of 60 permits per minute per token hash on <c>/mcp</c>.</summary>
    public static IServiceCollection AddMcpRateLimiter(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var token = context.Items[CurrentToken.ITEM_KEY] as TokenInfo;
                if (token == null || !context.Request.Path.StartsWithSegments(McpPaths.MCP))
                    return RateLimitPartition.GetNoLimiter("none");

                return RateLimitPartition.GetFixedWindowLimiter(token.Hash, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = PERMITS_PER_MINUTE,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                    AutoReplenishment = true
                });
            });

            options.OnRejected = async (rejected, cancellationToken) =>
            {
                var retryAfter = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var value)
                    ? value
                    : TimeSpan.FromMinutes(1);
                await WriteTooManyRequestsAsync(rejected.HttpContext, RATE_LIMITED_CODE, RATE_LIMITED_MESSAGE,
                    retryAfter, cancellationToken);
            };
        });
        return services;
    }

    /// <summary>429 with <c>Retry-After</c> (whole seconds, at least 1) and the API error body.</summary>
    public static async Task WriteTooManyRequestsAsync(HttpContext context, string code, string message,
        TimeSpan retryAfter, CancellationToken cancellationToken = default)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds));
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            sucesso = false,
            code,
            mensagem = message,
            erros = Array.Empty<string>(),
            retryAfterSeconds = seconds
        }, McpJson.ErrorBody), cancellationToken);
    }
}

/// <summary>Refuses <c>/mcp</c> requests from an IP blocked by <see cref="AuthFailureTracker"/> (429).</summary>
public sealed class IpBlockMiddleware
{
    private readonly RequestDelegate _next;

    public IpBlockMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, AuthFailureTracker tracker)
    {
        if (tracker.IsBlocked(context.Connection.RemoteIpAddress, out var retryAfter))
        {
            await McpLimits.WriteTooManyRequestsAsync(context, McpLimits.IP_BLOCKED_CODE, McpLimits.IP_BLOCKED_MESSAGE,
                retryAfter, context.RequestAborted);
            return;
        }

        await _next(context);
    }
}

/// <summary>Paths of the MCP server.</summary>
public static class McpPaths
{
    public const string MCP = "/mcp";
    public const string HEALTH = "/health";
}
