using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.API.Auth;
using Viralt.API.Controllers;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.AccessToken;
using Viralt.DTO.Domain;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Controllers;

/// <summary>
/// T021 (feature 013, contracts/api-access-tokens.md) — HTTP answers of <see cref="AccessTokenController"/>
/// over the real <see cref="AccessTokenService"/> with a mocked repository: 200 with the value only on
/// creation, 400 with <c>code</c>, 404 for another organizer's token, idempotent revocation and
/// <c>settings</c>. The 403 for token sessions is covered end-to-end in
/// <c>PersonalAccessTokenHandlerTests</c>; here only the policy attribute is checked.
/// </summary>
public class AccessTokenControllerTests
{
    private const long UserA = 7;
    private const long UserB = 8;
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);

    private readonly Mock<IPersonalAccessTokenRepository<PersonalAccessToken>> _tokenRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly FixedTimeProvider _clock = new(Start);
    private readonly List<PersonalAccessToken> _stored = new();

    public AccessTokenControllerTests()
    {
        _tokenRepo.Setup(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()))
            .ReturnsAsync((PersonalAccessToken t) => { t.PatId = _stored.Count + 1; _stored.Add(t); return t; });
        _tokenRepo.Setup(r => r.ListByUserAsync(It.IsAny<long>()))
            .ReturnsAsync((long userId) => _stored.Where(t => t.UserId == userId).Reverse().ToList());
        _tokenRepo.Setup(r => r.CountActiveByUserAsync(It.IsAny<long>(), It.IsAny<DateTime>()))
            .ReturnsAsync((long userId, DateTime now) => _stored.Count(t => t.UserId == userId && t.IsActive(now)));
        _tokenRepo.Setup(r => r.RevokeAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<DateTime>()))
            .ReturnsAsync((long patId, long userId, DateTime now) =>
            {
                var token = _stored.FirstOrDefault(t => t.PatId == patId && t.UserId == userId);
                token?.Revoke(now);
                return token != null;
            });
    }

    private AccessTokenController Controller(long userId)
    {
        var service = new AccessTokenService(_tokenRepo.Object, _userRepo.Object, new AccessTokenInsertValidator(_clock), TestPlans.Unlimited(),
            Options.Create(new McpSettings { PublicUrl = "https://viralt.example.com/mcp" }), _clock);
        return new AccessTokenController(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[] { new Claim("sub", userId.ToString()) }, "Bearer"))
                }
            }
        };
    }

    private static AccessTokenInsertInfo Info(string name = "Claude", DateTime? expiresAt = null) =>
        new() { Name = name, ExpiresAt = expiresAt ?? Start.UtcDateTime.AddDays(90) };

    private static string Json(IActionResult result) =>
        JsonSerializer.Serialize(Assert.IsAssignableFrom<ObjectResult>(result).Value);

    [Fact]
    public void Controller_ShouldRequireInteractiveSessionPolicy()
    {
        var attribute = Assert.Single(typeof(AccessTokenController).GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>());

        Assert.Equal(PersonalAccessTokenDefaults.INTERACTIVE_SESSION_POLICY, attribute.Policy);
    }

    [Fact]
    public async Task Insert_ShouldAnswer200WithValue_AndListShouldNeverReturnIt()
    {
        // Arrange
        var controller = Controller(UserA);

        // Act
        var created = await controller.Insert(Info());
        var list = await controller.List();

        // Assert
        var body = Assert.IsType<AccessTokenCreatedResult>(Assert.IsType<OkObjectResult>(created).Value);
        Assert.Equal(51, body.Value.Length);
        Assert.Equal(AccessTokenService.MSG_TOKEN_CREATED, body.Mensagem);
        Assert.Contains($"\"value\":\"{body.Value}\"", Json(created));
        var listJson = Json(list);
        Assert.DoesNotContain(body.Value, listJson);
        Assert.DoesNotContain(_stored[0].TokenHash, listJson);
        Assert.Contains(body.Token.TokenPrefix, listJson);
    }

    public static IEnumerable<object[]> InvalidInputs() => new[]
    {
        new object[] { "", Start.UtcDateTime.AddDays(10), AccessTokenCodes.NAME_REQUIRED },
        new object[] { new string('n', 61), Start.UtcDateTime.AddDays(10), AccessTokenCodes.NAME_TOO_LONG },
        new object[] { "ok", Start.UtcDateTime.AddDays(-1), AccessTokenCodes.EXPIRES_AT_INVALID },
        new object[] { "ok", Start.UtcDateTime.AddMinutes(30), AccessTokenCodes.EXPIRES_AT_INVALID },
        new object[] { "ok", Start.UtcDateTime.AddDays(367), AccessTokenCodes.EXPIRES_AT_INVALID }
    };

    [Theory]
    [MemberData(nameof(InvalidInputs))]
    public async Task Insert_ShouldAnswer400WithCode_WhenInputIsInvalid(string name, DateTime expiresAt, string code)
    {
        var result = await Controller(UserA).Insert(Info(name, expiresAt));

        var body = Assert.IsType<CodedStatusResult>(Assert.IsType<BadRequestObjectResult>(result).Value);
        Assert.False(body.Sucesso);
        Assert.Equal(code, body.Code);
        Assert.Empty(_stored);
    }

    [Fact]
    public async Task Insert_ShouldAnswer400TooManyTokens_OnEleventhActiveToken_IgnoringExpiredAndRevoked()
    {
        // Arrange: 10 active, then one revoked and one expired → creation allowed again.
        var controller = Controller(UserA);
        for (var i = 0; i < 10; i++)
            Assert.IsType<OkObjectResult>(await controller.Insert(Info($"t{i}")));

        // Act
        var eleventh = await controller.Insert(Info("t10"));
        await controller.Revoke(_stored[0].PatId);
        _stored[1].ExpiresAt = _clock.NowUnspecified.AddMinutes(-1);
        var afterRevoke = await controller.Insert(Info("t11"));
        var afterExpire = await controller.Insert(Info("t12"));
        var overAgain = await controller.Insert(Info("t13"));

        // Assert
        var tooMany = Assert.IsType<CodedStatusResult>(Assert.IsType<BadRequestObjectResult>(eleventh).Value);
        Assert.Equal(AccessTokenCodes.TOO_MANY_TOKENS, tooMany.Code);
        Assert.IsType<OkObjectResult>(afterRevoke);
        Assert.IsType<OkObjectResult>(afterExpire);
        Assert.IsType<BadRequestObjectResult>(overAgain);
    }

    [Fact]
    public async Task TooManyTokens_ShouldNotBlockAnotherUser()
    {
        var a = Controller(UserA);
        for (var i = 0; i < 10; i++)
            await a.Insert(Info($"t{i}"));

        Assert.IsType<OkObjectResult>(await Controller(UserB).Insert(Info()));
    }

    [Fact]
    public async Task List_ShouldReturnOnlyTheCallerTokens()
    {
        // Arrange
        await Controller(UserA).Insert(Info("de A"));
        await Controller(UserB).Insert(Info("de B"));

        // Act
        var result = await Controller(UserB).List();

        // Assert
        var body = Assert.IsType<AccessTokenListResult>(Assert.IsType<OkObjectResult>(result).Value);
        var only = Assert.Single(body.Tokens);
        Assert.Equal("de B", only.Name);
        Assert.Equal(1, body.ActiveCount);
        Assert.Equal(10, body.MaxActive);
        _tokenRepo.Verify(r => r.ListByUserAsync(UserA), Times.Never);
    }

    [Fact]
    public async Task Revoke_ShouldAnswer404_WhenTokenBelongsToAnotherUser()
    {
        // Arrange
        await Controller(UserA).Insert(Info());
        var patId = _stored[0].PatId;

        // Act
        var result = await Controller(UserB).Revoke(patId);

        // Assert
        var body = Assert.IsType<StatusResult>(Assert.IsType<NotFoundObjectResult>(result).Value);
        Assert.False(body.Sucesso);
        Assert.Null(_stored[0].RevokedAt);
    }

    [Fact]
    public async Task Revoke_ShouldAnswer404_WhenTokenDoesNotExist()
    {
        Assert.IsType<NotFoundObjectResult>(await Controller(UserA).Revoke(999));
    }

    [Fact]
    public async Task Revoke_ShouldAnswer200Twice_AndKeepFirstDate()
    {
        // Arrange
        var controller = Controller(UserA);
        await controller.Insert(Info());
        var patId = _stored[0].PatId;

        // Act
        var first = await controller.Revoke(patId);
        var firstDate = _stored[0].RevokedAt;
        _clock.Advance(TimeSpan.FromMinutes(5));
        var second = await controller.Revoke(patId);

        // Assert
        Assert.Equal(AccessTokenController.MSG_TOKEN_REVOKED,
            Assert.IsType<StatusResult>(Assert.IsType<OkObjectResult>(first).Value).Mensagem);
        Assert.True(Assert.IsType<StatusResult>(Assert.IsType<OkObjectResult>(second).Value).Sucesso);
        Assert.Equal(firstDate, _stored[0].RevokedAt);
    }

    [Fact]
    public void Settings_ShouldReturnMcpUrlPrefixAndLimits()
    {
        var result = Controller(UserA).Settings();

        var body = Assert.IsType<McpSettingsInfo>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("https://viralt.example.com/mcp", body.McpUrl);
        Assert.Equal("vrt_pat_", body.TokenPrefix);
        Assert.Equal(10, body.MaxActive);
        Assert.Equal(366, body.MaxDays);
        var json = Json(result);
        Assert.Contains("\"mcpUrl\"", json);
        Assert.Contains("\"tokenPrefix\"", json);
        Assert.Contains("\"maxActive\"", json);
        Assert.Contains("\"maxDays\"", json);
    }
}
