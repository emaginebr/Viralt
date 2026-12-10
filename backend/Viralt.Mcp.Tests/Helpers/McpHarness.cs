using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Protocol;
using Viralt.Mcp.Api;
using Viralt.Mcp.Auth;
using Viralt.Mcp.Limits;

namespace Viralt.Mcp.Tests.Helpers;

/// <summary>
/// Wires a <see cref="ViraltApiClient"/> to a <see cref="FakeViraltApi"/> as <c>Program</c> does, with the
/// token of the current request in <see cref="HttpContext.Items"/> (set by <see cref="BearerPassthrough"/>).
/// </summary>
public sealed class McpHarness
{
    public const string TOKEN = "vrt_pat_AbCdEfGhIjKlMnOpQrStUvWxYz0123456789-_abcdefg";

    public McpHarness(string? token = TOKEN, IPAddress? ip = null)
    {
        HttpContext = new DefaultHttpContext();
        HttpContext.Connection.RemoteIpAddress = ip ?? IPAddress.Parse("203.0.113.10");
        if (token != null)
            HttpContext.Items[CurrentToken.ITEM_KEY] = TokenInfo.From(token);

        Cache = new MemoryCache(new MemoryCacheOptions());
        Tracker = new AuthFailureTracker(Cache, Clock);
        var accessor = new HttpContextAccessor { HttpContext = HttpContext };
        var http = new HttpClient(Api);
        ViraltApiClient.Configure(http, new ViraltApiOptions { BaseUrl = "http://viralt-api:8080" });
        Client = new ViraltApiClient(http, new CurrentToken(accessor), Tracker, accessor, ClientLogger);
    }

    public FakeViraltApi Api { get; } = new();

    public DefaultHttpContext HttpContext { get; }

    public MemoryCache Cache { get; }

    public FixedTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));

    public AuthFailureTracker Tracker { get; }

    public ViraltApiClient Client { get; }

    public CapturingLogger<ViraltApiClient> ClientLogger { get; } = new();

    /// <summary>Tool class (ctor <c>(ViraltApiClient, ILogger&lt;T&gt;)</c>).</summary>
    public T Tool<T>() where T : class =>
        (T)Activator.CreateInstance(typeof(T), Client, NullLogger<T>.Instance)!;

    public static JsonObject Structured(CallToolResult result) =>
        JsonSerializer.SerializeToNode(result.StructuredContent) as JsonObject
            ?? throw new InvalidOperationException("Result has no structured content.");

    public static string Text(CallToolResult result) =>
        result.Content.OfType<TextContentBlock>().First().Text;

    public static string ErrorCode(CallToolResult result)
    {
        result.IsError.Should().BeTrue($"the tool should fail, got: {Text(result)}");
        return Structured(result)["code"]!.GetValue<string>();
    }

    public static void ShouldSucceed(CallToolResult result) =>
        result.IsError.Should().NotBe(true, $"the tool should succeed, got: {Text(result)}");
}

/// <summary><see cref="ILogger{T}"/> that keeps every formatted message.</summary>
public sealed class CapturingLogger<T> : ILogger<T>
{
    public List<string> Messages { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Messages.Add(formatter(state, exception) + " " + exception);
}
