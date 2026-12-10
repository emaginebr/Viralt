using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Viralt.Mcp.Api;

namespace Viralt.Mcp.Tests.Helpers;

/// <summary>
/// In-process <c>Viralt.Mcp</c> (the real <c>Program</c>) whose typed API client talks to a
/// <see cref="FakeViraltApi"/>. The client IP of each request comes from the test header
/// <see cref="TEST_IP_HEADER"/> (TestServer has no remote address), and every log entry is captured.
/// </summary>
public sealed class McpServerFactory : WebApplicationFactory<Program>
{
    public const string TEST_IP_HEADER = "X-Test-Remote-IP";

    public FakeViraltApi Api { get; } = new();

    public ListLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureLogging(logging =>
        {
            logging.AddProvider(Logs);
            logging.SetMinimumLevel(LogLevel.Trace);
            logging.AddFilter<ListLoggerProvider>(null, LogLevel.Trace);
        });
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient<ViraltApiClient>().ConfigurePrimaryHttpMessageHandler(() => Api);
            services.AddSingleton<IStartupFilter, TestRemoteIpStartupFilter>();
        });
    }

    public static string NewToken() => "vrt_pat_" + Guid.NewGuid().ToString("N") + "XyZ01";

    /// <summary>POST /mcp with a JSON-RPC request; returns the HTTP response and the JSON-RPC message (SSE or JSON).</summary>
    public async Task<(HttpResponseMessage Response, JsonObject? Message)> RpcAsync(string? token, string method,
        JsonObject? parameters = null, string ip = "198.51.100.1", int id = 1)
    {
        var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Headers.Add(TEST_IP_HEADER, ip);
        if (token != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var body = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method };
        if (parameters != null)
            body["params"] = parameters;
        request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

        var response = await client.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        return (response, ParseMessage(text));
    }

    public Task<(HttpResponseMessage Response, JsonObject? Message)> CallToolAsync(string token, string tool, JsonObject? arguments = null,
        string ip = "198.51.100.1") =>
        RpcAsync(token, "tools/call", new JsonObject { ["name"] = tool, ["arguments"] = arguments ?? new JsonObject() }, ip);

    private static JsonObject? ParseMessage(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;
        var trimmed = text.TrimStart();
        if (trimmed.StartsWith('{'))
            return JsonNode.Parse(trimmed) as JsonObject;

        // text/event-stream: the JSON-RPC response is in the last "data:" line with an id.
        JsonObject? last = null;
        foreach (var line in text.Split('\n'))
        {
            if (!line.StartsWith("data:", StringComparison.Ordinal))
                continue;
            if (JsonNode.Parse(line["data:".Length..].Trim()) is JsonObject message && message.ContainsKey("id"))
                last = message;
        }
        return last;
    }

    private sealed class TestRemoteIpStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                if (IPAddress.TryParse(context.Request.Headers[TEST_IP_HEADER].ToString(), out var ip))
                    context.Connection.RemoteIpAddress = ip;
                return nextMiddleware(context);
            });
            next(app);
        };
    }
}
