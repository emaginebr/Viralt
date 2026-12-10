using System.Net;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Viralt.Mcp.Limits;
using Viralt.Mcp.Logging;
using Viralt.Mcp.Tests.Helpers;

namespace Viralt.Mcp.Tests.Limits;

/// <summary>
/// T041 (MCP part, FR-023/FR-025, research R5/R10): 60 calls per minute per token (61st → 429 +
/// <c>Retry-After</c>), 10 responses 401 of the API from the same IP within 1 minute → 429 for 5 minutes,
/// and the call log with only the 12-character token prefix (no token, no arguments).
/// </summary>
public class RateLimitTests : IClassFixture<McpServerFactory>
{
    private readonly McpServerFactory _factory;

    public RateLimitTests(McpServerFactory factory)
    {
        _factory = factory;
    }

    // ---------------------------------------------------------------- per token (real pipeline)

    [Fact]
    public async Task The61stCallOfTheSameTokenInAMinute_ShouldGet429WithRetryAfter()
    {
        var token = McpServerFactory.NewToken();

        for (var i = 1; i <= McpLimits.PERMITS_PER_MINUTE; i++)
        {
            var (ok, _) = await _factory.RpcAsync(token, "tools/list", id: i);
            ok.StatusCode.Should().Be(HttpStatusCode.OK, $"call {i} is within the limit");
        }

        var (response, _) = await _factory.RpcAsync(token, "tools/list", id: 61);

        response.StatusCode.Should().Be((HttpStatusCode)429);
        var retryAfter = int.Parse(response.Headers.GetValues("Retry-After").Single());
        retryAfter.Should().BeInRange(1, 60);
        var body = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        body["code"]!.GetValue<string>().Should().Be(McpLimits.RATE_LIMITED_CODE);
        body["retryAfterSeconds"]!.GetValue<int>().Should().Be(retryAfter);

        // Another token is not affected (partition by token hash).
        var (other, _) = await _factory.RpcAsync(McpServerFactory.NewToken(), "tools/list");
        other.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---------------------------------------------------------------- per IP (real pipeline)

    [Fact]
    public async Task TenUnauthorizedAnswersFromTheSameIp_ShouldBlockTheIpWith429()
    {
        const string ip = "192.0.2.50";
        _factory.Api.On("GET", "api/auth/me", r => r.Authorization!.Contains("bad")
            ? FakeViraltApi.Json(HttpStatusCode.Unauthorized, null)
            : FakeViraltApi.Json(HttpStatusCode.OK, """{"userId":1,"name":"x","email":"x@x"}"""));

        for (var i = 0; i < AuthFailureTracker.MAX_FAILURES; i++)
        {
            var (response, message) = await _factory.CallToolAsync("vrt_pat_bad" + Guid.NewGuid().ToString("N"), "account_get_profile", ip: ip);
            response.StatusCode.Should().Be(HttpStatusCode.OK, $"failure {i + 1} is still answered");
            message!["result"]!["structuredContent"]!["code"]!.GetValue<string>().Should().Be("TOKEN_INVALID");
        }

        var (blocked, _) = await _factory.CallToolAsync(McpServerFactory.NewToken(), "account_get_profile", ip: ip);
        var (otherIp, _) = await _factory.CallToolAsync(McpServerFactory.NewToken(), "account_get_profile", ip: "192.0.2.51");

        blocked.StatusCode.Should().Be((HttpStatusCode)429);
        int.Parse(blocked.Headers.GetValues("Retry-After").Single()).Should().BeInRange(290, 300);
        JsonNode.Parse(await blocked.Content.ReadAsStringAsync())!["code"]!.GetValue<string>().Should().Be(McpLimits.IP_BLOCKED_CODE);
        otherIp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---------------------------------------------------------------- AuthFailureTracker / IpBlockMiddleware (clock)

    private static (AuthFailureTracker Tracker, FixedTimeProvider Clock) NewTracker()
    {
        var clock = new FixedTimeProvider(new DateTimeOffset(2026, 12, 9, 12, 0, 0, TimeSpan.Zero));
        return (new AuthFailureTracker(new MemoryCache(new MemoryCacheOptions { Clock = new CacheClock(clock) }), clock), clock);
    }

    private static readonly IPAddress Ip = IPAddress.Parse("203.0.113.9");

    [Fact]
    public void NineFailures_ShouldNotBlock_AndTheTenthShouldBlockForFiveMinutes()
    {
        var (tracker, clock) = NewTracker();

        for (var i = 0; i < 9; i++)
            tracker.RecordUnauthorized(Ip, null);
        tracker.IsBlocked(Ip, out _).Should().BeFalse();

        tracker.RecordUnauthorized(Ip, null);
        tracker.IsBlocked(Ip, out var retry).Should().BeTrue();
        retry.Should().Be(TimeSpan.FromMinutes(5));
        tracker.IsBlocked(IPAddress.Parse("203.0.113.10"), out _).Should().BeFalse();

        clock.Advance(TimeSpan.FromMinutes(4));
        tracker.IsBlocked(Ip, out retry).Should().BeTrue();
        retry.Should().Be(TimeSpan.FromMinutes(1));

        clock.Advance(TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(1));
        tracker.IsBlocked(Ip, out _).Should().BeFalse();
    }

    [Fact]
    public void FailuresSpreadOverMoreThanAMinute_ShouldNotBlock()
    {
        var (tracker, clock) = NewTracker();

        for (var i = 0; i < 9; i++)
            tracker.RecordUnauthorized(Ip, null);
        clock.Advance(TimeSpan.FromSeconds(61));
        tracker.RecordUnauthorized(Ip, null);

        tracker.IsBlocked(Ip, out _).Should().BeFalse();
    }

    [Fact]
    public async Task IpBlockMiddleware_ShouldAnswer429WithRetryAfter_ForABlockedIp()
    {
        var (tracker, _) = NewTracker();
        for (var i = 0; i < AuthFailureTracker.MAX_FAILURES; i++)
            tracker.RecordUnauthorized(Ip, null);
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = Ip;
        context.Response.Body = new MemoryStream();
        var nextCalled = false;

        await new IpBlockMiddleware(_ => { nextCalled = true; return Task.CompletedTask; }).InvokeAsync(context, tracker);

        nextCalled.Should().BeFalse();
        context.Response.StatusCode.Should().Be(429);
        context.Response.Headers.RetryAfter.ToString().Should().Be("300");
        context.Response.Body.Position = 0;
        JsonNode.Parse(context.Response.Body)!["code"]!.GetValue<string>().Should().Be(McpLimits.IP_BLOCKED_CODE);
    }

    [Fact]
    public async Task IpBlockMiddleware_ShouldLetOtherIpsThrough()
    {
        var (tracker, _) = NewTracker();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = Ip;
        var nextCalled = false;

        await new IpBlockMiddleware(_ => { nextCalled = true; return Task.CompletedTask; }).InvokeAsync(context, tracker);

        nextCalled.Should().BeTrue();
    }

    // ---------------------------------------------------------------- call log

    [Fact]
    public async Task ToolCallLog_ShouldHaveOnlyTheTokenPrefix_ToolStatusAndDuration_WithoutArguments()
    {
        var token = McpServerFactory.NewToken();
        const string marker = "slug-secreto-9f3c";
        _factory.Api.OnGraphQL(_ => new JsonObject { ["campaignBySlug"] = new JsonArray() });

        await _factory.CallToolAsync(token, "campaign_get", new JsonObject { ["slug"] = marker });

        var entries = _factory.Logs.Entries.Where(e => e.Category == ToolCallLogger.LOGGER_CATEGORY && e.Message.Contains(token[..12])).ToList();
        var entry = entries.Should().ContainSingle().Subject;
        entry.Message.Should().Contain($"token={token[..12]} ").And.Contain("tool=campaign_get").And.Contain("status=NOT_FOUND")
            .And.MatchRegex(@"durationMs=\d+");
        entry.Message.Should().NotContain(token).And.NotContain(token[..13]).And.NotContain(marker);
        _factory.Logs.AllText.Should().NotContain(token);
        _factory.Logs.Entries.Where(e => e.Level >= LogLevel.Information).Should().NotContain(e => e.Message.Contains(marker),
            "tool arguments are never logged (research R10)");
    }

    private sealed class CacheClock : Microsoft.Extensions.Internal.ISystemClock
    {
        private readonly TimeProvider _time;

        public CacheClock(TimeProvider time)
        {
            _time = time;
        }

        public DateTimeOffset UtcNow => _time.GetUtcNow();
    }
}
