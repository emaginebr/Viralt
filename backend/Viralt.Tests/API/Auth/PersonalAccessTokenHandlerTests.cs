using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Auth;
using Viralt.API.Controllers;
using Viralt.Application;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.AccessToken;
using Viralt.DTO.Auth;
using Viralt.DTO.Billing;
using Viralt.DTO.Settings;
using Viralt.DTO.Users;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Auth;

/// <summary>
/// T012 (feature 013, research R4, contracts/api-access-tokens.md) — the personal access token scheme
/// over a real ASP.NET Core pipeline (TestServer) wired exactly like the API: <c>AddViraltAuthentication</c>
/// + <c>AddPersonalAccessTokenAuthentication</c>, <c>UseAuthentication</c> →
/// <c>UseRejectInvalidPersonalAccessToken</c> → <c>UseAuthorization</c>, the real
/// <see cref="AccessTokenController"/> / <see cref="AuthController"/> and the real
/// <see cref="AccessTokenService"/> over mocked repositories.
/// T015 (feature 017, FR-013): a valid token of an account whose plan has no MCP gets 403
/// <c>PLAN_LIMIT_REACHED</c> (<c>limit: mcp</c>) on every request (challenge and reject middleware), never 401,
/// and works again as soon as the plan has MCP.
/// </summary>
public class PersonalAccessTokenHandlerTests : IAsyncLifetime
{
    private const string Secret = "0123456789abcdef0123456789abcdef-pat-handler-test";
    private const long OwnerId = 7;
    private const long PatId = 31;

    private readonly Mock<IPersonalAccessTokenRepository<PersonalAccessToken>> _tokenRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly Mock<IAuthService> _authService = new();
    private readonly ListLoggerProvider _logs = new();
    private readonly FixedTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private PlanDefinition _plan = PlanCatalog.Enterprise;
    private IHost _host;
    private HttpClient _client;

    private User Owner { get; } = new() { UserId = OwnerId, Name = "Ana Dona", Email = "ana@example.com", IsActive = true };

    public async Task InitializeAsync()
    {
        _userRepo.Setup(r => r.GetByIdAsync(OwnerId)).ReturnsAsync(Owner);
        _authService.Setup(s => s.GetMeAsync(It.IsAny<long>())).ReturnsAsync(new UserProfileInfo());
        _tokenRepo.Setup(r => r.ListByUserAsync(It.IsAny<long>())).ReturnsAsync(new List<PersonalAccessToken>());

        _host = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureLogging(logging => logging.ClearProviders().SetMinimumLevel(LogLevel.Trace).AddProvider(_logs))
                .ConfigureServices(services =>
                {
                    var configuration = new ConfigurationBuilder()
                        .AddInMemoryCollection(new Dictionary<string, string>
                        {
                            ["Jwt:Secret"] = Secret,
                            ["Jwt:Issuer"] = "viralt",
                            ["Jwt:Audience"] = "viralt"
                        })
                        .Build();
                    services.AddRouting();
                    services.AddViraltAuthentication(configuration);
                    services.AddPersonalAccessTokenAuthentication();
                    services.AddControllers().AddApplicationPart(typeof(AccessTokenController).Assembly);
                    services.AddScoped(_ => _authService.Object);
                    services.AddScoped<IAccessTokenService>(_ => new AccessTokenService(
                        _tokenRepo.Object, _userRepo.Object, new AccessTokenInsertValidator(_clock), TestPlans.Limits(_plan),
                        Options.Create(new McpSettings()), _clock));
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseRejectInvalidPersonalAccessToken();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints =>
                    {
                        endpoints.MapControllers();
                        endpoints.MapGet("/test/claims", (HttpContext context) =>
                                Results.Json(context.User.Claims.Select(c => new { type = c.Type, value = c.Value })))
                            .RequireAuthorization();
                        endpoints.MapGet("/test/anonymous", () => Results.Ok("anon"));
                    });
                }))
            .StartAsync();
        _client = _host.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_host != null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
    }

    private PersonalAccessToken SetupToken(string value, Action<PersonalAccessToken> configure = null, long userId = OwnerId)
    {
        var now = _clock.NowUnspecified;
        var token = new PersonalAccessToken
        {
            PatId = PatId,
            UserId = userId,
            Name = "Claude",
            TokenPrefix = value[..PersonalAccessToken.DISPLAY_PREFIX_LENGTH],
            TokenHash = PersonalAccessToken.HashValue(value),
            CreatedAt = now.AddDays(-1),
            ExpiresAt = now.AddDays(30)
        };
        configure?.Invoke(token);
        _tokenRepo.Setup(r => r.GetByHashAsync(token.TokenHash)).ReturnsAsync(token);
        return token;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string bearer, object body = null)
    {
        var request = new HttpRequestMessage(method, path);
        if (bearer != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        if (body != null)
            request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");
        return await _client.SendAsync(request);
    }

    private string Jwt(long userId = OwnerId) =>
        new TokenService(Options.Create(new JwtSettings { Secret = Secret, Issuer = "viralt", Audience = "viralt" }), TimeProvider.System)
            .Generate(userId, "ana@example.com", "Ana Dona").Token;

    private static async Task<Dictionary<string, string>> ClaimsOf(HttpResponseMessage response)
    {
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.EnumerateArray()
            .GroupBy(e => e.GetProperty("type").GetString())
            .ToDictionary(g => g.Key, g => g.First().GetProperty("value").GetString());
    }

    private static async Task AssertTokenInvalidAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("Bearer error=\"invalid_token\"", string.Join(",", response.Headers.WwwAuthenticate.Select(h => h.ToString())));
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("sucesso").GetBoolean());
        Assert.Equal(AccessTokenCodes.TOKEN_INVALID, json.GetProperty("code").GetString());
        Assert.Equal(PersonalAccessTokenDefaults.MSG_TOKEN_INVALID, json.GetProperty("mensagem").GetString());
    }

    [Fact]
    public async Task Authenticate_ShouldBuildJwtLikeClaimsPlusPatMarkers_WhenTokenIsValid()
    {
        // Arrange
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);

        // Act
        var response = await SendAsync(HttpMethod.Get, "/test/claims", value);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var claims = await ClaimsOf(response);
        Assert.Equal(OwnerId.ToString(), claims[PersonalAccessTokenDefaults.USER_ID_CLAIM]);
        Assert.Equal("ana@example.com", claims[PersonalAccessTokenDefaults.EMAIL_CLAIM]);
        Assert.Equal("Ana Dona", claims[PersonalAccessTokenDefaults.NAME_CLAIM]);
        Assert.Equal(PersonalAccessTokenDefaults.AUTH_METHOD_PAT, claims[PersonalAccessTokenDefaults.AUTH_METHOD_CLAIM]);
        Assert.Equal(PatId.ToString(), claims[PersonalAccessTokenDefaults.PAT_ID_CLAIM]);
        _tokenRepo.Verify(r => r.TouchLastUsedAsync(PatId, _clock.NowUnspecified, PersonalAccessToken.LAST_USED_RESOLUTION), Times.Once);
    }

    [Fact]
    public async Task Authenticate_ShouldStillAuthenticate_WhenLastUseWriteFails()
    {
        // Arrange
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);
        _tokenRepo.Setup(r => r.TouchLastUsedAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>()))
            .ThrowsAsync(new InvalidOperationException("db down"));

        // Act
        var response = await SendAsync(HttpMethod.Get, "/test/claims", value);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(value, _logs.AllText);
    }

    public static IEnumerable<object[]> RefusedCases() => new[]
    {
        new object[] { "expired" },
        new object[] { "revoked" },
        new object[] { "unknown-hash" },
        new object[] { "missing-user" },
        new object[] { "inactive-user" },
        new object[] { "malformed" }
    };

    [Theory]
    [MemberData(nameof(RefusedCases))]
    public async Task Authenticate_ShouldAnswerTheSame401TokenInvalid_WhenTokenIsRefused(string scenario)
    {
        // Arrange
        var value = PersonalAccessToken.GenerateValue();
        switch (scenario)
        {
            case "expired":
                SetupToken(value, t => t.ExpiresAt = _clock.NowUnspecified.AddSeconds(-1));
                break;
            case "revoked":
                SetupToken(value, t => t.RevokedAt = _clock.NowUnspecified.AddMinutes(-5));
                break;
            case "unknown-hash":
                break;
            case "missing-user":
                SetupToken(value, userId: 999);
                break;
            case "inactive-user":
                SetupToken(value);
                Owner.IsActive = false;
                break;
            case "malformed":
                value = PersonalAccessToken.VALUE_PREFIX + "short";
                break;
        }

        // Act
        var protectedRoute = await SendAsync(HttpMethod.Get, "/test/claims", value);
        var anonymousRoute = await SendAsync(HttpMethod.Get, "/test/anonymous", value);

        // Assert
        await AssertTokenInvalidAsync(protectedRoute);
        await AssertTokenInvalidAsync(anonymousRoute);
        Assert.Equal(await protectedRoute.Content.ReadAsStringAsync(), await anonymousRoute.Content.ReadAsStringAsync());
        _tokenRepo.Verify(r => r.TouchLastUsedAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>()), Times.Never);
        Assert.DoesNotContain(value, _logs.AllText);
    }

    [Fact]
    public async Task Authenticate_ShouldReturnIdenticalBodies_ForEveryRefusalReason()
    {
        // Arrange
        var expired = PersonalAccessToken.GenerateValue();
        SetupToken(expired, t => t.ExpiresAt = _clock.NowUnspecified.AddDays(-1));
        var unknown = PersonalAccessToken.GenerateValue();

        // Act
        var a = await SendAsync(HttpMethod.Get, "/test/claims", expired);
        var b = await SendAsync(HttpMethod.Get, "/test/claims", unknown);

        // Assert
        Assert.Equal(await a.Content.ReadAsStringAsync(), await b.Content.ReadAsStringAsync());
        Assert.Equal(a.Headers.WwwAuthenticate.ToString(), b.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Authenticate_ShouldUseJwtBearer_WhenHeaderIsNotAPersonalAccessToken()
    {
        // Act
        var response = await SendAsync(HttpMethod.Get, "/test/claims", Jwt());

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var claims = await ClaimsOf(response);
        Assert.Equal(OwnerId.ToString(), claims["sub"]);
        Assert.False(claims.ContainsKey(PersonalAccessTokenDefaults.AUTH_METHOD_CLAIM));
        Assert.False(claims.ContainsKey(PersonalAccessTokenDefaults.PAT_ID_CLAIM));
        _tokenRepo.Verify(r => r.GetByHashAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Authenticate_ShouldKeepJwtBearerChallenge_WhenNonPatBearerIsInvalid()
    {
        // Act
        var garbage = await SendAsync(HttpMethod.Get, "/test/claims", "not-a-jwt");
        var none = await SendAsync(HttpMethod.Get, "/test/claims", null);
        var anonymous = await SendAsync(HttpMethod.Get, "/test/anonymous", "not-a-jwt");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, garbage.StatusCode);
        Assert.DoesNotContain(AccessTokenCodes.TOKEN_INVALID, await garbage.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, none.StatusCode);
        Assert.DoesNotContain(AccessTokenCodes.TOKEN_INVALID, await none.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, anonymous.StatusCode);
        _tokenRepo.Verify(r => r.GetByHashAsync(It.IsAny<string>()), Times.Never);
    }

    public static IEnumerable<object[]> InteractiveRoutes() => new[]
    {
        new object[] { "GET", "/api/AccessToken/list" },
        new object[] { "GET", "/api/AccessToken/settings" },
        new object[] { "POST", "/api/AccessToken/insert" },
        new object[] { "POST", "/api/AccessToken/revoke/1" },
        new object[] { "PUT", "/api/auth/me" },
        new object[] { "POST", "/api/auth/change-password" },
        new object[] { "POST", "/api/auth/resend-confirmation" }
    };

    [Theory]
    [MemberData(nameof(InteractiveRoutes))]
    public async Task InteractiveSession_ShouldAnswer403_WhenCalledWithPersonalAccessToken(string method, string path)
    {
        // Arrange
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);

        // Act
        var response = await SendAsync(new HttpMethod(method), path, value, method == "GET" ? null : new { });

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("sucesso").GetBoolean());
        Assert.Equal(AccessTokenCodes.INTERACTIVE_SESSION_REQUIRED, json.GetProperty("code").GetString());
        Assert.Equal(PersonalAccessTokenDefaults.MSG_INTERACTIVE_SESSION_REQUIRED, json.GetProperty("mensagem").GetString());
        _tokenRepo.Verify(r => r.ListByUserAsync(It.IsAny<long>()), Times.Never);
        _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Never);
        _tokenRepo.Verify(r => r.RevokeAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<DateTime>()), Times.Never);
        _authService.Verify(s => s.UpdateProfileAsync(It.IsAny<long>(), It.IsAny<UpdateProfileInfo>()), Times.Never);
    }

    [Fact]
    public async Task InteractiveSession_ShouldAccept_WhenCalledWithJwt()
    {
        // Act
        var response = await SendAsync(HttpMethod.Get, "/api/AccessToken/list", Jwt());

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        _tokenRepo.Verify(r => r.ListByUserAsync(OwnerId), Times.Once);
    }

    [Fact]
    public async Task InteractiveSession_ShouldAnswer401_WhenThereIsNoSession()
    {
        // Act
        var response = await SendAsync(HttpMethod.Get, "/api/AccessToken/list", null);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task GetMe_ShouldAcceptPersonalAccessToken()
    {
        // Arrange
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);

        // Act
        var response = await SendAsync(HttpMethod.Get, "/api/auth/me", value);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        _authService.Verify(s => s.GetMeAsync(OwnerId), Times.Once);
    }

    [Fact]
    public async Task Logs_ShouldNeverContainTheTokenValue_WhenAcceptedOrRefused()
    {
        // Arrange
        var accepted = PersonalAccessToken.GenerateValue();
        SetupToken(accepted);
        var refused = PersonalAccessToken.GenerateValue();

        // Act
        await SendAsync(HttpMethod.Get, "/test/claims", accepted);
        await SendAsync(HttpMethod.Get, "/api/AccessToken/list", accepted);
        await SendAsync(HttpMethod.Get, "/test/claims", refused);

        // Assert
        var text = _logs.AllText;
        Assert.NotEmpty(_logs.Entries);
        Assert.Contains(_logs.Entries, e => e.Category.Contains(nameof(PersonalAccessTokenHandler)));
        Assert.DoesNotContain(accepted, text);
        Assert.DoesNotContain(accepted[PersonalAccessToken.VALUE_PREFIX.Length..], text);
        Assert.DoesNotContain(refused, text);
        Assert.DoesNotContain(refused[PersonalAccessToken.VALUE_PREFIX.Length..], text);
        Assert.DoesNotContain(PersonalAccessToken.HashValue(accepted), text);
    }

    [Fact]
    public void IsInteractiveSession_ShouldClassifyPrincipals()
    {
        var jwt = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "7") }, "Bearer"));
        var pat = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", "7") }, PersonalAccessTokenDefaults.SCHEME));
        var patClaimOnly = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim("sub", "7"),
            new Claim(PersonalAccessTokenDefaults.AUTH_METHOD_CLAIM, PersonalAccessTokenDefaults.AUTH_METHOD_PAT)
        }, "Bearer"));
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        Assert.True(InteractiveSessionHandler.IsInteractiveSession(jwt));
        Assert.False(InteractiveSessionHandler.IsInteractiveSession(pat));
        Assert.False(InteractiveSessionHandler.IsInteractiveSession(patClaimOnly));
        Assert.False(InteractiveSessionHandler.IsInteractiveSession(anonymous));
        Assert.False(InteractiveSessionHandler.IsInteractiveSession(null));
    }

    [Theory]
    [InlineData("Bearer vrt_pat_abc", "vrt_pat_abc")]
    [InlineData("bearer   vrt_pat_abc  ", "vrt_pat_abc")]
    [InlineData("Bearer eyJhbGciOi.x.y", null)]
    [InlineData("Basic vrt_pat_abc", null)]
    [InlineData("Bearer VRT_PAT_abc", null)]
    [InlineData("", null)]
    public void GetPersonalAccessToken_ShouldOnlyPickBearerWithPrefix(string header, string expected)
    {
        var context = new DefaultHttpContext();
        if (!string.IsNullOrEmpty(header))
            context.Request.Headers.Authorization = header;

        Assert.Equal(expected, PersonalAccessTokenDefaults.GetPersonalAccessToken(context.Request));
        Assert.Equal(expected != null, PersonalAccessTokenDefaults.HasPersonalAccessToken(context.Request));
    }

    // ---------------------------------------------------------------- feature 017: plan without MCP

    private static async Task AssertPlanLimitMcpAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(response.Headers.WwwAuthenticate);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("sucesso").GetBoolean());
        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, json.GetProperty("code").GetString());
        Assert.Equal(PlanLimitKinds.MCP, json.GetProperty("limit").GetString());
        Assert.Equal(PlanCatalog.BUSINESS, json.GetProperty("requiredPlan").GetString());
        Assert.Equal(PlanLimitService.MSG_MCP, json.GetProperty("mensagem").GetString());
    }

    [Theory]
    [InlineData(PlanCatalog.FREE)]
    [InlineData(PlanCatalog.BASIC)]
    public async Task Authenticate_ShouldAnswer403PlanLimitMcp_OnAProtectedRoute_WhenThePlanHasNoMcp(string planKey)
    {
        _plan = PlanCatalog.Get(planKey);
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);

        var response = await SendAsync(HttpMethod.Get, "/test/claims", value);

        await AssertPlanLimitMcpAsync(response);
        _tokenRepo.Verify(r => r.TouchLastUsedAsync(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>()), Times.Never);
    }

    [Fact]
    public async Task RejectMiddleware_ShouldAnswer403PlanLimitMcp_EvenOnAnAnonymousRoute()
    {
        _plan = PlanCatalog.Free;
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);

        var response = await SendAsync(HttpMethod.Get, "/test/anonymous", value);

        await AssertPlanLimitMcpAsync(response);
    }

    [Fact]
    public async Task Authenticate_ShouldWorkAgain_AfterTheUpgrade()
    {
        var value = PersonalAccessToken.GenerateValue();
        SetupToken(value);
        _plan = PlanCatalog.Basic;
        await AssertPlanLimitMcpAsync(await SendAsync(HttpMethod.Get, "/test/claims", value));

        _plan = PlanCatalog.Business;
        var response = await SendAsync(HttpMethod.Get, "/test/claims", value);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(OwnerId.ToString(), (await ClaimsOf(response))[PersonalAccessTokenDefaults.USER_ID_CLAIM]);
    }

    [Fact]
    public async Task Authenticate_ShouldStillAnswer401_ForAnInvalidToken_WhenThePlanHasNoMcp()
    {
        _plan = PlanCatalog.Free;

        var response = await SendAsync(HttpMethod.Get, "/test/claims", PersonalAccessToken.GenerateValue());

        await AssertTokenInvalidAsync(response);
    }

    [Fact]
    public async Task Jwt_ShouldNotBeAffectedByTheMcpOfThePlan()
    {
        _plan = PlanCatalog.Free;

        var response = await SendAsync(HttpMethod.Get, "/test/claims", Jwt());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Insert_ShouldAnswer403PlanLimitMcp_WhenTheJwtAccountHasNoMcp()
    {
        _plan = PlanCatalog.Basic;

        var response = await SendAsync(HttpMethod.Post, "/api/AccessToken/insert", Jwt(),
            new { name = "Claude", expiresAt = DateTime.UtcNow.AddDays(30) });

        await AssertPlanLimitMcpAsync(response);
        _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Never);
    }
}
