using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Viralt.Mcp.Api;
using Viralt.Mcp.Limits;

namespace Viralt.Mcp.Auth;

/// <summary>
/// Personal access token of the current MCP request (research R1): the MCP server never validates it
/// by itself, it only forwards it to the Viralt API in <c>Authorization: Bearer</c>.
/// </summary>
public interface ICurrentToken
{
    /// <summary>Raw token (<c>vrt_pat_…</c>); null outside an authenticated <c>/mcp</c> request. Never log it.</summary>
    string? Value { get; }

    /// <summary>SHA-256 (hex, lowercase) of <see cref="Value"/>: partition key of the limits.</summary>
    string? Hash { get; }

    /// <summary>First 12 characters (<c>vrt_pat_XXXX</c>), the only part that may be logged.</summary>
    string Prefix { get; }
}

/// <summary>
/// Scoped <see cref="ICurrentToken"/>. The value is kept in <see cref="HttpContext.Items"/> (set by
/// <see cref="BearerPassthrough"/>), so it is the same whichever DI scope the MCP SDK uses to resolve
/// the tools.
/// </summary>
public sealed class CurrentToken : ICurrentToken
{
    internal const string ITEM_KEY = "viralt.mcp.token";

    private readonly IHttpContextAccessor _accessor;

    public CurrentToken(IHttpContextAccessor accessor)
    {
        _accessor = accessor;
    }

    private TokenInfo? Info => _accessor.HttpContext?.Items[ITEM_KEY] as TokenInfo;

    public string? Value => Info?.Value;

    public string? Hash => Info?.Hash;

    public string Prefix => Info?.Prefix ?? "-";
}

/// <summary>Token captured from the request header.</summary>
public sealed record TokenInfo(string Value, string Hash, string Prefix)
{
    public static TokenInfo From(string value) =>
        new(value, TokenFormat.Sha256Hex(value), TokenFormat.PrefixOf(value));
}

/// <summary>Format rules of the personal access token (contracts/api-access-tokens.md).</summary>
public static class TokenFormat
{
    public const string TOKEN_PREFIX = "vrt_pat_";
    public const int DISPLAY_PREFIX_LENGTH = 12;
    public const int MAX_TOKEN_LENGTH = 200;

    /// <summary>Token from <c>Authorization: Bearer vrt_pat_…</c>; null when missing or malformed.</summary>
    public static string? FromAuthorizationHeader(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return null;

        const string scheme = "Bearer ";
        if (!header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase))
            return null;

        var token = header[scheme.Length..].Trim();
        if (token.Length <= TOKEN_PREFIX.Length || token.Length > MAX_TOKEN_LENGTH
            || !token.StartsWith(TOKEN_PREFIX, StringComparison.Ordinal)
            || token.Any(char.IsWhiteSpace))
            return null;

        return token;
    }

    public static string Sha256Hex(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    public static string PrefixOf(string value) =>
        value.Length <= DISPLAY_PREFIX_LENGTH ? value : value[..DISPLAY_PREFIX_LENGTH];
}

/// <summary>
/// Middleware of <c>/mcp</c> (contracts/mcp-tools.md, "Transporte e autenticação"): requires
/// <c>Authorization: Bearer vrt_pat_…</c> and answers 401 + <c>WWW-Authenticate: Bearer</c> without
/// calling the API when it is missing or malformed. A token the API already refused (kept by
/// <see cref="AuthFailureTracker"/>) gets 401 <c>TOKEN_INVALID</c> straight away: a revoked, expired or
/// unknown token never becomes valid again.
/// </summary>
public sealed class BearerPassthrough
{
    public const string MISSING_TOKEN_CODE = "TOKEN_REQUIRED";
    public const string MISSING_TOKEN_MESSAGE =
        "Envie o cabeçalho Authorization: Bearer vrt_pat_… com um token de acesso criado em Conta > Tokens de acesso.";

    private readonly RequestDelegate _next;

    public BearerPassthrough(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, AuthFailureTracker tracker)
    {
        var token = TokenFormat.FromAuthorizationHeader(context.Request.Headers.Authorization.ToString());
        if (token == null)
        {
            await WriteUnauthorizedAsync(context, MISSING_TOKEN_CODE, MISSING_TOKEN_MESSAGE, "Bearer");
            return;
        }

        var info = TokenInfo.From(token);
        if (tracker.IsKnownInvalid(info.Hash))
        {
            await WriteUnauthorizedAsync(context, ApiErrorCodes.TOKEN_INVALID, ApiErrorCodes.TOKEN_INVALID_MESSAGE,
                "Bearer error=\"invalid_token\"");
            return;
        }

        context.Items[CurrentToken.ITEM_KEY] = info;
        await _next(context);
    }

    internal static async Task WriteUnauthorizedAsync(HttpContext context, string code, string message, string challenge)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate = challenge;
        context.Response.ContentType = "application/json; charset=utf-8";
        await context.Response.WriteAsync(JsonSerializer.Serialize(new
        {
            sucesso = false,
            code,
            mensagem = message,
            erros = Array.Empty<string>()
        }, McpJson.ErrorBody));
    }
}
