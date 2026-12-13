using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Memory;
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
using Viralt.DTO.Access;
using Viralt.DTO.Auth;
using Viralt.DTO.Email;
using Viralt.DTO.Settings;
using Viralt.DTO.Team;
using Viralt.DTO.Users;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Auth;

/// <summary>
/// T009 (feature 016, US4, FR-015, research R6) — <see cref="RequireConfirmedEmailFilter"/> over a real
/// ASP.NET Core pipeline (TestServer) wired like the API (JWT + personal access token schemes, the global
/// filter, the real <see cref="AccessService"/> over a shared <see cref="IMemoryCache"/>): an unconfirmed
/// account gets 403 <c>EMAIL_NOT_CONFIRMED</c> on a common authenticated route (JWT and personal access
/// token alike), the routes marked <see cref="AllowUnconfirmedEmailAttribute"/> and the anonymous ones pass,
/// a confirmed account passes, and invalidating the cache releases the account at once.
/// </summary>
public class RequireConfirmedEmailFilterTests : IAsyncLifetime
{
    private const string Secret = "0123456789abcdef0123456789abcdef-email-filter-test";
    private const long UserId = 7;

    private readonly Mock<IPersonalAccessTokenRepository<PersonalAccessToken>> _tokenRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly Mock<IAuthService> _authService = new();
    private readonly Mock<ITeamService> _teamService = new();
    private readonly Mock<ITeamInviteService> _inviteService = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly FixedTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private IHost _host;
    private HttpClient _client;

    private User Account { get; } = new() { UserId = UserId, Name = "Ana", Email = "ana@example.com", IsActive = true };

    public async Task InitializeAsync()
    {
        _userRepo.Setup(r => r.GetByIdAsync(UserId)).ReturnsAsync(() => Account);
        _authService.Setup(s => s.GetMeAsync(It.IsAny<long>())).ReturnsAsync(new UserProfileInfo());
        _authService.Setup(s => s.UpdateProfileAsync(It.IsAny<long>(), It.IsAny<UpdateProfileInfo>())).ReturnsAsync(new UserInfo());
        _authService.Setup(s => s.ResendConfirmationAsync(It.IsAny<long>())).ReturnsAsync(new EmailSendResult { Sucesso = true });
        _authService.Setup(s => s.ConfirmEmailAsync(It.IsAny<string>())).ReturnsAsync(new ConfirmEmailResult { Sucesso = true });
        _teamService.Setup(s => s.GetTeam(It.IsAny<long>())).Returns(new TeamInfo());
        _inviteService.Setup(s => s.PreviewAsync(It.IsAny<string>())).ReturnsAsync(new InvitePreviewInfo { Status = "pending" });
        _inviteService.Setup(s => s.AcceptAsync(It.IsAny<long>(), It.IsAny<AcceptInviteInput>())).ReturnsAsync(new AcceptInviteResult());

        _host = await new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureLogging(logging => logging.ClearProviders())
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
                    services.AddControllers(o => o.Filters.Add<RequireConfirmedEmailFilter>())
                        .AddApplicationPart(typeof(TeamController).Assembly);
                    services.AddScoped(_ => _authService.Object);
                    services.AddScoped(_ => _teamService.Object);
                    services.AddScoped(_ => _inviteService.Object);
                    services.AddScoped<IAccessService>(_ => new AccessService(
                        Mock.Of<IBrandRepository<Brand>>(), Mock.Of<ICampaignRepository<Campaign>>(),
                        Mock.Of<ITeamMemberRepository<TeamMember>>(), Mock.Of<IBrandWritePermissionRepository<BrandWritePermission>>(),
                        _userRepo.Object, _cache));
                    services.AddScoped<IAccessTokenService>(_ => new AccessTokenService(
                        _tokenRepo.Object, _userRepo.Object, new AccessTokenInsertValidator(_clock), TestPlans.Unlimited(),
                        Options.Create(new McpSettings()), _clock));
                })
                .Configure(app =>
                {
                    app.UseRouting();
                    app.UseAuthentication();
                    app.UseRejectInvalidPersonalAccessToken();
                    app.UseAuthorization();
                    app.UseEndpoints(endpoints => endpoints.MapControllers());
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
        _cache.Dispose();
    }

    private string Jwt() =>
        new TokenService(Options.Create(new JwtSettings { Secret = Secret, Issuer = "viralt", Audience = "viralt" }), TimeProvider.System)
            .Generate(UserId, Account.Email, Account.Name).Token;

    private string Pat()
    {
        var value = PersonalAccessToken.GenerateValue();
        var now = _clock.NowUnspecified;
        var token = new PersonalAccessToken
        {
            PatId = 31, UserId = UserId, Name = "Claude",
            TokenPrefix = value[..PersonalAccessToken.DISPLAY_PREFIX_LENGTH],
            TokenHash = PersonalAccessToken.HashValue(value),
            CreatedAt = now.AddDays(-1), ExpiresAt = now.AddDays(30)
        };
        _tokenRepo.Setup(r => r.GetByHashAsync(token.TokenHash)).ReturnsAsync(token);
        return value;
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

    private static async Task AssertEmailNotConfirmedAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(json.GetProperty("sucesso").GetBoolean());
        Assert.Equal(AccessCodes.EMAIL_NOT_CONFIRMED, json.GetProperty("code").GetString());
        Assert.Equal(AccessService.MSG_EMAIL_NOT_CONFIRMED, json.GetProperty("mensagem").GetString());
    }

    private void Unconfirmed() => Account.EmailConfirmedAt = null;

    private void Confirmed() => Account.EmailConfirmedAt = new DateTime(2026, 12, 1);

    // ---------- blocked ----------

    [Fact]
    public async Task CommonRoute_ShouldAnswer403EmailNotConfirmed_WithJwt()
    {
        Unconfirmed();

        await AssertEmailNotConfirmedAsync(await SendAsync(HttpMethod.Get, "/api/Team", Jwt()));
        _teamService.Verify(s => s.GetTeam(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task CommonRoute_ShouldAnswer403EmailNotConfirmed_WithAPersonalAccessToken()
    {
        Unconfirmed();

        await AssertEmailNotConfirmedAsync(await SendAsync(HttpMethod.Get, "/api/Team", Pat()));
        _teamService.Verify(s => s.GetTeam(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task AcceptInvite_ShouldAnswer403EmailNotConfirmed()
    {
        Unconfirmed();

        await AssertEmailNotConfirmedAsync(await SendAsync(HttpMethod.Post, "/api/TeamInvite/accept", Jwt(), new { token = "x" }));
        _inviteService.Verify(s => s.AcceptAsync(It.IsAny<long>(), It.IsAny<AcceptInviteInput>()), Times.Never);
    }

    // ---------- allowed while unconfirmed ----------

    public static IEnumerable<object[]> AllowedRoutes() => new[]
    {
        new object[] { "GET", "/api/auth/me", HttpStatusCode.OK },
        new object[] { "PUT", "/api/auth/me", HttpStatusCode.OK },
        new object[] { "POST", "/api/auth/change-password", HttpStatusCode.NoContent },
        new object[] { "POST", "/api/auth/resend-confirmation", HttpStatusCode.OK },
        new object[] { "POST", "/api/auth/confirm-email", HttpStatusCode.OK },
        new object[] { "GET", "/api/TeamInvite/vrt_inv_qualquer", HttpStatusCode.OK }
    };

    [Theory]
    [MemberData(nameof(AllowedRoutes))]
    public async Task AnnotatedRoutes_ShouldPass_WhileUnconfirmed(string method, string path, HttpStatusCode expected)
    {
        Unconfirmed();

        var response = await SendAsync(new HttpMethod(method), path, Jwt(), new { });

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task MeWithAPersonalAccessToken_ShouldPass_WhileUnconfirmed()
    {
        Unconfirmed();

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/auth/me", Pat())).StatusCode);
    }

    [Fact]
    public async Task AnonymousRoutes_ShouldPass_WithoutSession()
    {
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/TeamInvite/vrt_inv_qualquer", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Post, "/api/auth/confirm-email", null, new { code = "x" })).StatusCode);
    }

    [Fact]
    public async Task AuthenticatedRoute_WithoutSession_ShouldStillAnswer401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await SendAsync(HttpMethod.Get, "/api/Team", null)).StatusCode);
    }

    // ---------- confirmed / cache ----------

    [Fact]
    public async Task CommonRoute_ShouldPass_WhenConfirmed()
    {
        Confirmed();

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/Team", Jwt())).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/Team", Pat())).StatusCode);
    }

    [Fact]
    public async Task Confirmation_ShouldReleaseTheAccountAtOnce_WhenTheCacheIsInvalidated()
    {
        Unconfirmed();
        await AssertEmailNotConfirmedAsync(await SendAsync(HttpMethod.Get, "/api/Team", Jwt()));

        Confirmed();
        // Cached for 30 s: still blocked until the confirmation invalidates the entry.
        await AssertEmailNotConfirmedAsync(await SendAsync(HttpMethod.Get, "/api/Team", Jwt()));

        EmailConfirmedCache.Invalidate(_cache, UserId);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(HttpMethod.Get, "/api/Team", Jwt())).StatusCode);
    }

    [Fact]
    public async Task FilterCheck_ShouldBeCached_PerUser()
    {
        Confirmed();

        await SendAsync(HttpMethod.Get, "/api/Team", Jwt());
        await SendAsync(HttpMethod.Get, "/api/Team", Jwt());

        _userRepo.Verify(r => r.GetByIdAsync(UserId), Times.Once);
    }
}
