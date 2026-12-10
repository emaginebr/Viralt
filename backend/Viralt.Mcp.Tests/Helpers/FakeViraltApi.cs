using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Viralt.Mcp.Tests.Helpers;

/// <summary>Part of a multipart request captured by <see cref="FakeViraltApi"/>.</summary>
public sealed record RecordedPart(string? Name, string? FileName, string? ContentType, byte[] Content);

/// <summary>Request received by <see cref="FakeViraltApi"/> (content already read, so it survives disposal).</summary>
public sealed class RecordedRequest
{
    public required string Method { get; init; }

    /// <summary>Path without the leading slash, e.g. <c>api/Campaign/get/7</c>.</summary>
    public required string Path { get; init; }

    /// <summary>Query string including <c>?</c> (empty when none).</summary>
    public required string Query { get; init; }

    public string? Authorization { get; init; }

    public string? ContentType { get; init; }

    public string? BodyText { get; init; }

    public IReadOnlyList<RecordedPart> Parts { get; init; } = Array.Empty<RecordedPart>();

    public string PathAndQuery => Path + Query;

    public bool IsGraphQL => Method == "POST" && Path == "graphql";

    /// <summary>Body parsed as JSON (null when empty or not JSON).</summary>
    public JsonNode? Json
    {
        get
        {
            if (string.IsNullOrWhiteSpace(BodyText))
                return null;
            try { return JsonNode.Parse(BodyText); }
            catch { return null; }
        }
    }

    public JsonObject BodyObject => Json as JsonObject ?? throw new InvalidOperationException($"Body of {Method} {Path} is not a JSON object: {BodyText}");

    /// <summary>GraphQL document of the request.</summary>
    public string GraphQLQuery => Json?["query"]?.GetValue<string>() ?? string.Empty;

    /// <summary>GraphQL variables of the request.</summary>
    public JsonObject GraphQLVariables => Json?["variables"] as JsonObject ?? new JsonObject();
}

/// <summary>
/// Fake Viralt API: an <see cref="HttpMessageHandler"/> that records every request and answers with
/// the first matching responder. Unmatched requests get a 599 so the test fails loudly.
/// </summary>
public sealed class FakeViraltApi : HttpMessageHandler
{
    private readonly List<(Func<RecordedRequest, bool> Match, Func<RecordedRequest, HttpResponseMessage> Respond)> _responders = new();
    private readonly object _sync = new();

    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Exception thrown by every call instead of answering (network failure).</summary>
    public Exception? Failure { get; set; }

    public FakeViraltApi On(string method, string pathAndQuery, Func<RecordedRequest, HttpResponseMessage> respond)
    {
        _responders.Add((r => r.Method == method && string.Equals(r.PathAndQuery, pathAndQuery, StringComparison.OrdinalIgnoreCase), respond));
        return this;
    }

    public FakeViraltApi On(string method, string pathAndQuery, HttpStatusCode status, string? json) =>
        On(method, pathAndQuery, _ => Json(status, json));

    public FakeViraltApi OnJson(string method, string pathAndQuery, string json) =>
        On(method, pathAndQuery, HttpStatusCode.OK, json);

    /// <summary>GraphQL: <paramref name="respond"/> gets the request (query + variables) and returns the <c>data</c> object.</summary>
    public FakeViraltApi OnGraphQL(Func<RecordedRequest, JsonObject> respond)
    {
        _responders.Add((r => r.IsGraphQL, r => Json(HttpStatusCode.OK, new JsonObject { ["data"] = respond(r) }.ToJsonString())));
        return this;
    }

    /// <summary>GraphQL answering a raw body (e.g. with <c>errors</c>).</summary>
    public FakeViraltApi OnGraphQLRaw(string json)
    {
        _responders.Add((r => r.IsGraphQL, _ => Json(HttpStatusCode.OK, json)));
        return this;
    }

    public FakeViraltApi OnAny(Func<RecordedRequest, HttpResponseMessage> respond)
    {
        _responders.Add((_ => true, respond));
        return this;
    }

    public IEnumerable<RecordedRequest> GraphQLRequests => Requests.Where(r => r.IsGraphQL);

    public static HttpResponseMessage Json(HttpStatusCode status, string? json) => new(status)
    {
        Content = json == null ? new ByteArrayContent(Array.Empty<byte>()) : new StringContent(json, Encoding.UTF8, "application/json")
    };

    public static HttpResponseMessage Bytes(byte[] content, string contentType)
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = body };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var parts = new List<RecordedPart>();
        string? bodyText = null;
        if (request.Content is MultipartFormDataContent multipart)
        {
            foreach (var part in multipart)
            {
                parts.Add(new RecordedPart(
                    part.Headers.ContentDisposition?.Name?.Trim('"'),
                    part.Headers.ContentDisposition?.FileName?.Trim('"'),
                    part.Headers.ContentType?.MediaType,
                    await part.ReadAsByteArrayAsync(cancellationToken)));
            }
        }
        else if (request.Content != null)
        {
            bodyText = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        var recorded = new RecordedRequest
        {
            Method = request.Method.Method,
            Path = request.RequestUri!.AbsolutePath.TrimStart('/'),
            Query = request.RequestUri.Query,
            Authorization = request.Headers.Authorization?.ToString(),
            ContentType = request.Content?.Headers.ContentType?.MediaType,
            BodyText = bodyText,
            Parts = parts
        };
        lock (_sync)
            Requests.Add(recorded);

        if (Failure != null)
            throw Failure;

        foreach (var (match, respond) in _responders)
        {
            if (match(recorded))
                return respond(recorded);
        }

        return new HttpResponseMessage((HttpStatusCode)599)
        {
            Content = new StringContent($"FakeViraltApi: no responder for {recorded.Method} {recorded.PathAndQuery}")
        };
    }
}
