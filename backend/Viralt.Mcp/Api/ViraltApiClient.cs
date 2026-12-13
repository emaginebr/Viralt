using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;
using Viralt.Mcp.Auth;
using Viralt.Mcp.Limits;

namespace Viralt.Mcp.Api;

/// <summary>Address of the Viralt API (<c>ViraltApi:BaseUrl</c>; in the cluster <c>http://viralt-api:8080</c>).</summary>
public sealed class ViraltApiOptions
{
    public const string SECTION = "ViraltApi";

    public string BaseUrl { get; set; } = "http://localhost:5000";
}

/// <summary>File returned by the API (submission file).</summary>
public sealed record ApiFile(byte[] Content, string ContentType);

/// <summary>
/// Typed <see cref="HttpClient"/> of the Viralt API (research R1/R6). Every call forwards the personal
/// access token of the MCP request (<see cref="ICurrentToken"/>) in <c>Authorization: Bearer</c>, so the
/// API applies the same ownership rules, validations, codes and limits as the panel. Failures become
/// <see cref="ViraltApiException"/> following contracts/mcp-tools.md:
/// 400 → <c>code</c>/<c>mensagem</c>/<c>erros</c> of the API; 401 → <c>TOKEN_INVALID</c> (create a new
/// token in Conta > Tokens de acesso); 403 → code of the API or <c>FORBIDDEN</c> (feature 017:
/// <c>PLAN_LIMIT_REACHED</c> keeps the message and adds the limit and the required plan); 404 → <c>NOT_FOUND</c>;
/// 409 → code of the API; 429 → <c>RATE_LIMITED</c> with <c>Retry-After</c>; 5xx → <c>UPSTREAM_ERROR</c>
/// without details. A 200 with <c>{ sucesso: false }</c> is a failure too.
/// The request/response logging of <c>IHttpClientFactory</c> is removed in <c>Program</c> (headers
/// carry the token).
/// </summary>
public class ViraltApiClient
{
    /// <summary>Largest error body read from the API.</summary>
    private const int MAX_ERROR_BODY = 64 * 1024;

    private static readonly JsonSerializerOptions BodyOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly ICurrentToken _token;
    private readonly AuthFailureTracker _authFailures;
    private readonly IHttpContextAccessor _httpContext;
    private readonly ILogger<ViraltApiClient> _logger;

    public ViraltApiClient(HttpClient http, ICurrentToken token, AuthFailureTracker authFailures,
        IHttpContextAccessor httpContext, ILogger<ViraltApiClient> logger)
    {
        _http = http;
        _token = token;
        _authFailures = authFailures;
        _httpContext = httpContext;
        _logger = logger;
    }

    /// <summary>Configures the base address (trailing slash) and timeout of the typed client.</summary>
    public static void Configure(HttpClient http, ViraltApiOptions options)
    {
        var baseUrl = string.IsNullOrWhiteSpace(options.BaseUrl) ? "http://localhost:5000" : options.BaseUrl.Trim();
        http.BaseAddress = new Uri(baseUrl.EndsWith('/') ? baseUrl : baseUrl + "/");
        http.Timeout = TimeSpan.FromSeconds(60);
    }

    // ---------------------------------------------------------------- REST

    public Task<JsonNode?> GetJsonAsync(string path, CancellationToken cancellationToken) =>
        SendJsonAsync(HttpMethod.Get, path, null, cancellationToken);

    public Task<JsonNode?> PostJsonAsync(string path, object? body, CancellationToken cancellationToken) =>
        SendJsonAsync(HttpMethod.Post, path, body ?? new JsonObject(), cancellationToken);

    public Task<JsonNode?> PutJsonAsync(string path, object? body, CancellationToken cancellationToken) =>
        SendJsonAsync(HttpMethod.Put, path, body ?? new JsonObject(), cancellationToken);

    public Task<JsonNode?> DeleteAsync(string path, CancellationToken cancellationToken) =>
        SendJsonAsync(HttpMethod.Delete, path, null, cancellationToken);

    /// <summary>POST <c>multipart/form-data</c> with a single file field.</summary>
    public async Task<JsonNode?> PostMultipartAsync(string path, string fieldName, string fileName, byte[] content,
        string contentType, CancellationToken cancellationToken, IReadOnlyDictionary<string, string>? fields = null)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(file, fieldName, fileName);
        foreach (var (name, value) in fields ?? new Dictionary<string, string>())
            form.Add(new StringContent(value), name);

        using var request = CreateRequest(HttpMethod.Post, path);
        request.Content = form;
        using var response = await SendAsync(request, cancellationToken);
        return await ReadJsonAsync(response, cancellationToken);
    }

    /// <summary>GET of a text file (CSV): UTF-8, BOM removed.</summary>
    public async Task<string> GetTextAsync(string path, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, path);
        using var response = await SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
        var text = Encoding.UTF8.GetString(bytes);
        return text.Length > 0 && text[0] == '﻿' ? text[1..] : text;
    }

    /// <summary>GET of a binary file, refused above <paramref name="maxBytes"/> (<c>FILE_TOO_LARGE</c>).</summary>
    public async Task<ApiFile> GetFileAsync(string path, long maxBytes, CancellationToken cancellationToken)
    {
        using var request = CreateRequest(HttpMethod.Get, path);
        using var response = await SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);

        var tooLarge = new ViraltApiException(ApiErrorCodes.FILE_TOO_LARGE,
            $"O arquivo tem mais de {maxBytes / (1024 * 1024)} MB e não pode ser devolvido pelo MCP; abra-o no painel.");
        if (response.Content.Headers.ContentLength is long length && length > maxBytes)
            throw tooLarge;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
                throw tooLarge;
            buffer.Write(chunk, 0, read);
        }

        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        return new ApiFile(buffer.ToArray(), contentType);
    }

    // ---------------------------------------------------------------- GraphQL

    /// <summary>GraphQL error codes forwarded as is (403 of the API, feature 016); others → <c>UPSTREAM_ERROR</c>.</summary>
    private static readonly HashSet<string> FORWARDED_GRAPHQL_CODES = new(StringComparer.Ordinal)
    {
        "EMAIL_NOT_CONFIRMED",
        "ACCESS_WRITE_REQUIRED",
        "ACCESS_OWNER_REQUIRED",
        ApiErrorCodes.PLAN_LIMIT_REACHED
    };

    /// <summary>
    /// Runs one of the fixed queries of <see cref="GraphQLQueries"/> on <c>/graphql</c> and returns
    /// <c>data</c>. Authentication errors (<c>AUTH_NOT_AUTHENTICATED</c>/<c>AUTH_NOT_AUTHORIZED</c>) →
    /// <c>TOKEN_INVALID</c>; <c>EMAIL_NOT_CONFIRMED</c>/<c>ACCESS_WRITE_REQUIRED</c>/<c>ACCESS_OWNER_REQUIRED</c>
    /// are forwarded with their code; any other GraphQL error → <c>UPSTREAM_ERROR</c> (the server includes
    /// exception details, which are never forwarded).
    /// </summary>
    public async Task<JsonObject> GraphQLAsync(string query, IReadOnlyDictionary<string, object?>? variables,
        CancellationToken cancellationToken)
    {
        var body = new JsonObject
        {
            ["query"] = query,
            ["variables"] = variables == null
                ? new JsonObject()
                : JsonSerializer.SerializeToNode(variables, BodyOptions)
        };

        var node = await SendJsonAsync(HttpMethod.Post, ApiRoutes.GRAPHQL, body, cancellationToken, checkSucesso: false);
        if (node is not JsonObject response)
            throw Upstream("graphql: empty response");

        if (response["errors"] is JsonArray errors && errors.Count > 0)
        {
            var codes = errors
                .Select(e => e?["extensions"]?["code"]?.GetValue<string>())
                .Where(c => c != null)
                .ToList();
            if (codes.Any(c => c is "AUTH_NOT_AUTHENTICATED" or "AUTH_NOT_AUTHORIZED"))
                throw Unauthorized(null);

            // Feature 016: access refusals of the admin GraphQL are forwarded like the REST 403 (the
            // message is the API's own user-facing text, never exception details).
            var forwarded = errors.FirstOrDefault(e => e?["extensions"]?["code"]?.GetValue<string>() is { } code
                                                       && FORWARDED_GRAPHQL_CODES.Contains(code));
            if (forwarded != null)
            {
                var code = forwarded["extensions"]!["code"]!.GetValue<string>();
                var message = forwarded["message"]?.GetValue<string>() ?? code;
                throw new ViraltApiException(code, message, statusCode: 403);
            }

            _logger.LogWarning("GraphQL error from the Viralt API (codes: {Codes})",
                codes.Count == 0 ? "-" : string.Join(",", codes));
            throw Upstream(null);
        }

        return response["data"] as JsonObject ?? throw Upstream("graphql: no data");
    }

    /// <summary>
    /// Offset-paged GraphQL list (<c>UseOffsetPaging</c>: <c>{ items, totalCount }</c>) read in blocks of
    /// <see cref="Paging.GRAPHQL_MAX_PAGE_SIZE"/> until <paramref name="take"/> items. The query must
    /// declare <c>$skip: Int</c> and <c>$take: Int</c>. <paramref name="onFirstData"/> inspects the first
    /// <c>data</c> (e.g. ownership check of the campaign through an extra root field).
    /// </summary>
    public async Task<JsonObject> GraphQLOffsetPageAsync(string query, string rootField,
        IDictionary<string, object?> variables, int skip, int take, CancellationToken cancellationToken,
        Action<JsonObject>? onFirstData = null)
    {
        var items = new JsonArray();
        var totalCount = 0;
        var first = true;

        while (items.Count < take)
        {
            var block = Math.Min(Paging.GRAPHQL_MAX_PAGE_SIZE, take - items.Count);
            variables["skip"] = skip + items.Count;
            variables["take"] = block;

            var data = await GraphQLAsync(query, new Dictionary<string, object?>(variables), cancellationToken);
            if (first)
            {
                onFirstData?.Invoke(data);
                first = false;
            }

            var root = data[rootField] as JsonObject;
            totalCount = root?["totalCount"]?.GetValue<int>() ?? 0;
            var page = root?["items"] as JsonArray ?? new JsonArray();
            foreach (var item in page)
                items.Add(item?.DeepClone());

            if (page.Count < block || skip + items.Count >= totalCount)
                break;
        }

        return Paging.Build(items, skip, totalCount);
    }

    // ---------------------------------------------------------------- plumbing

    private async Task<JsonNode?> SendJsonAsync(HttpMethod method, string path, object? body,
        CancellationToken cancellationToken, bool checkSucesso = true)
    {
        using var request = CreateRequest(method, path);
        if (body != null)
        {
            var json = body is JsonNode node ? node.ToJsonString() : JsonSerializer.Serialize(body, body.GetType(), BodyOptions);
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        using var response = await SendAsync(request, cancellationToken);
        return await ReadJsonAsync(response, cancellationToken, checkSucesso);
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        var token = _token.Value;
        if (string.IsNullOrEmpty(token))
            throw new ViraltApiException(BearerPassthrough.MISSING_TOKEN_CODE, BearerPassthrough.MISSING_TOKEN_MESSAGE, statusCode: 401);

        var request = new HttpRequestMessage(method, path.TrimStart('/'));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            // Never logs the request (it carries the token): only the failure type.
            _logger.LogWarning("Viralt API unreachable ({ExceptionType})", ex.GetType().Name);
            throw Upstream(null);
        }
    }

    private async Task<JsonNode?> ReadJsonAsync(HttpResponseMessage response, CancellationToken cancellationToken,
        bool checkSucesso = true)
    {
        await EnsureSuccessAsync(response, cancellationToken);

        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
            return null;

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(text);
        }
        catch (JsonException)
        {
            throw Upstream("invalid JSON");
        }

        if (checkSucesso && node is JsonObject obj && obj["sucesso"] is JsonValue sucesso
            && sucesso.TryGetValue(out bool ok) && !ok)
        {
            var (code, mensagem, erros) = ReadError(obj);
            throw new ViraltApiException(code ?? ApiErrorCodes.REQUEST_FAILED,
                mensagem ?? "A operação não foi concluída.", erros, (int)response.StatusCode);
        }

        return node;
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
            return;

        var status = (int)response.StatusCode;
        JsonObject? body = null;
        if (status < 500)
            body = await TryReadErrorBodyAsync(response, cancellationToken);
        var (code, mensagem, erros) = body == null ? (null, null, Array.Empty<string>()) : ReadError(body);

        switch (response.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                throw Unauthorized(mensagem);

            case HttpStatusCode.Forbidden:
                if (code == ApiErrorCodes.PLAN_LIMIT_REACHED)
                    throw PlanLimit(body!, mensagem, status);
                throw new ViraltApiException(code ?? ApiErrorCodes.FORBIDDEN, mensagem ?? ApiErrorCodes.FORBIDDEN_MESSAGE, erros, status);

            case HttpStatusCode.NotFound:
                throw new ViraltApiException(ApiErrorCodes.NOT_FOUND, mensagem ?? ApiErrorCodes.NOT_FOUND_MESSAGE, erros, status);

            case HttpStatusCode.Conflict:
                throw new ViraltApiException(code ?? ApiErrorCodes.CONFLICT, mensagem ?? "Conflito com o estado atual do registro.", erros, status);

            case HttpStatusCode.TooManyRequests:
                var retry = RetryAfterSeconds(response) ?? ReadInt(body, "retryAfterSeconds") ?? 60;
                throw new ViraltApiException(code ?? ApiErrorCodes.RATE_LIMITED, mensagem ?? ApiErrorCodes.RATE_LIMITED_MESSAGE,
                    erros, status, retry);
        }

        if (status >= 500)
        {
            _logger.LogWarning("Viralt API answered {Status}", status);
            throw Upstream(null, status);
        }

        // 400 and any other 4xx: the API validation message and codes, unchanged.
        throw new ViraltApiException(code ?? ApiErrorCodes.VALIDATION_ERROR,
            mensagem ?? "Dados inválidos.", erros, status, ReadInt(body, "retryAfterSeconds"));
    }

    private ViraltApiException Unauthorized(string? apiMessage)
    {
        _authFailures.RecordUnauthorized(_httpContext.HttpContext?.Connection.RemoteIpAddress, _token.Hash);
        // The API message already guides the organizer (contracts/api-access-tokens.md); the fallback says the same.
        var message = string.IsNullOrWhiteSpace(apiMessage) || !apiMessage.Contains("Tokens de acesso", StringComparison.Ordinal)
            ? ApiErrorCodes.TOKEN_INVALID_MESSAGE
            : apiMessage;
        return new ViraltApiException(ApiErrorCodes.TOKEN_INVALID, message, statusCode: 401);
    }

    /// <summary>
    /// Feature 017: 403 <c>PLAN_LIMIT_REACHED</c> of the API (plan of the account owner). The code and the
    /// message go unchanged; <c>erros</c> carries the limit, the usage and the plan that unlocks it so the
    /// agent can tell the user to upgrade.
    /// </summary>
    private static ViraltApiException PlanLimit(JsonObject body, string? mensagem, int status)
    {
        var details = new List<string>();
        var limit = ReadString(body, "limit");
        if (!string.IsNullOrWhiteSpace(limit))
            details.Add($"limit: {limit}");
        var current = ReadInt(body, "current");
        var max = ReadInt(body, "max");
        if (current.HasValue || max.HasValue)
            details.Add($"usage: {current?.ToString() ?? "-"} of {max?.ToString() ?? "unlimited"}");
        var required = ReadString(body, "requiredPlan");
        if (!string.IsNullOrWhiteSpace(required))
            details.Add($"requiredPlan: {required}");
        return new ViraltApiException(ApiErrorCodes.PLAN_LIMIT_REACHED,
            mensagem ?? ApiErrorCodes.PLAN_LIMIT_REACHED_MESSAGE, details, status);
    }

    private ViraltApiException Upstream(string? reason, int? status = null)
    {
        if (reason != null)
            _logger.LogWarning("Unexpected answer from the Viralt API: {Reason}", reason);
        return new ViraltApiException(ApiErrorCodes.UPSTREAM_ERROR, ApiErrorCodes.UPSTREAM_ERROR_MESSAGE, statusCode: status);
    }

    private static async Task<JsonObject?> TryReadErrorBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        try
        {
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0 || bytes.Length > MAX_ERROR_BODY)
                return null;
            return JsonNode.Parse(bytes) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// <c>code</c>, <c>mensagem</c> and <c>erros</c> of an API body: <c>StatusResult</c>/<c>CodedStatusResult</c>
    /// or ASP.NET <c>ValidationProblemDetails</c> (<c>title</c> + <c>errors { field: [..] }</c>).
    /// </summary>
    internal static (string? Code, string? Mensagem, IReadOnlyList<string> Erros) ReadError(JsonObject body)
    {
        var code = ReadString(body, "code");
        var mensagem = ReadString(body, "mensagem") ?? ReadString(body, "message") ?? ReadString(body, "title");
        var erros = new List<string>();

        switch (body["erros"])
        {
            case JsonArray array:
                erros.AddRange(array.Select(e => e is JsonValue v && v.TryGetValue(out string? s) ? s : null)
                    .Where(s => !string.IsNullOrWhiteSpace(s))!);
                break;
        }

        if (body["errors"] is JsonObject problems)
        {
            foreach (var (field, messages) in problems)
            {
                if (messages is JsonArray list)
                    erros.AddRange(list.Select(m => $"{field}: {m}"));
            }
        }

        return (code, mensagem, erros);
    }

    private static string? ReadString(JsonObject body, string key) =>
        body[key] is JsonValue v && v.TryGetValue(out string? s) && !string.IsNullOrWhiteSpace(s) ? s : null;

    private static int? ReadInt(JsonObject? body, string key) =>
        body?[key] is JsonValue v && v.TryGetValue(out int n) ? n : null;

    private static int? RetryAfterSeconds(HttpResponseMessage response)
    {
        var header = response.Headers.RetryAfter;
        if (header?.Delta is TimeSpan delta)
            return Math.Max(1, (int)Math.Ceiling(delta.TotalSeconds));
        if (header?.Date is DateTimeOffset date)
            return Math.Max(1, (int)Math.Ceiling((date - DateTimeOffset.UtcNow).TotalSeconds));
        return null;
    }
}
