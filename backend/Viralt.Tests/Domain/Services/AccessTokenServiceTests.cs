using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.DTO.Billing;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.Domain.Validators;
using Viralt.DTO.AccessToken;
using Viralt.DTO.Settings;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T021 (feature 013, data-model, research R3) — <see cref="AccessTokenService"/> over a mocked
/// <see cref="IPersonalAccessTokenRepository{TModel}"/> (the real one uses <c>ExecuteUpdateAsync</c>,
/// which EF InMemory does not support): value format, hash, 10-active limit, listing scoped to the
/// owner, idempotent revocation, validation and last-use throttling.
/// T015 (feature 017, FR-013): tokens are created only on plans with MCP (Business/Enterprise; 403
/// <c>PLAN_LIMIT_REACHED</c>, <c>limit: mcp</c>) and the validation tells the handler whether the plan still has MCP.
/// </summary>
public class AccessTokenServiceTests
{
    private const long UserA = 7;
    private const long UserB = 8;
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);

    private readonly Mock<IPersonalAccessTokenRepository<PersonalAccessToken>> _tokenRepo = new();
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly FixedTimeProvider _clock = new(Start);
    private readonly AccessTokenService _sut;

    public AccessTokenServiceTests()
    {
        _tokenRepo.Setup(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()))
            .ReturnsAsync((PersonalAccessToken t) => { t.PatId = 100; return t; });
        _sut = CreateSut(" https://viralt.example.com/mcp ");
    }

    private AccessTokenService CreateSut(string mcpUrl, PlanDefinition plan = null) => new(
        _tokenRepo.Object, _userRepo.Object, new AccessTokenInsertValidator(_clock),
        TestPlans.Limits(plan ?? PlanCatalog.Business), Options.Create(new McpSettings { PublicUrl = mcpUrl }), _clock);

    private DateTime Now => _clock.NowUnspecified;

    private static AccessTokenInsertInfo Info(string name = "Claude Desktop", DateTime? expiresAt = null) =>
        new() { Name = name, ExpiresAt = expiresAt ?? Start.UtcDateTime.AddDays(90) };

    private PersonalAccessToken Token(long patId, long userId, Action<PersonalAccessToken> configure = null)
    {
        var (token, _) = PersonalAccessToken.Create(userId, $"t{patId}", Now.AddDays(30), Now.AddDays(-patId));
        token.PatId = patId;
        configure?.Invoke(token);
        return token;
    }

    [Fact]
    public async Task CreateAsync_ShouldReturnValueOnce_WithPrefixAndStoreOnlyItsHash()
    {
        // Arrange
        PersonalAccessToken stored = null;
        _tokenRepo.Setup(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()))
            .Callback<PersonalAccessToken>(t => stored = t)
            .ReturnsAsync((PersonalAccessToken t) => { t.PatId = 100; return t; });

        // Act
        var result = await _sut.CreateAsync(UserA, Info("  Claude Desktop  "));

        // Assert
        Assert.True(result.Sucesso);
        Assert.Matches(new Regex("^vrt_pat_[A-Za-z0-9_-]{43}$"), result.Value);
        Assert.Equal(51, result.Value.Length);
        Assert.NotNull(stored);
        Assert.Equal(UserA, stored.UserId);
        Assert.Equal("Claude Desktop", stored.Name);
        Assert.Equal(12, stored.TokenPrefix.Length);
        Assert.Equal(result.Value[..12], stored.TokenPrefix);
        Assert.StartsWith("vrt_pat_", stored.TokenPrefix);
        Assert.Equal(64, stored.TokenHash.Length);
        Assert.NotEqual(result.Value, stored.TokenHash);
        Assert.Equal(PersonalAccessToken.HashValue(result.Value), stored.TokenHash);
        Assert.DoesNotContain(result.Value, stored.TokenHash);
        Assert.Equal(Now, stored.CreatedAt);
        Assert.Equal(DateTimeKind.Unspecified, stored.ExpiresAt.Kind);
        Assert.Equal(100, result.Token.PatId);
        Assert.Equal(stored.TokenPrefix, result.Token.TokenPrefix);
        Assert.Equal(AccessTokenStatus.ACTIVE, result.Token.Status);
    }

    [Fact]
    public async Task CreateAsync_ShouldGenerateDifferentValues_WhenCalledTwice()
    {
        var first = await _sut.CreateAsync(UserA, Info());
        var second = await _sut.CreateAsync(UserA, Info());

        Assert.NotEqual(first.Value, second.Value);
    }

    [Theory]
    [InlineData(9, true)]
    [InlineData(10, false)]
    [InlineData(11, false)]
    public async Task CreateAsync_ShouldEnforceTenActiveTokens(int activeCount, bool allowed)
    {
        // Arrange
        _tokenRepo.Setup(r => r.CountActiveByUserAsync(UserA, Now)).ReturnsAsync(activeCount);

        // Act
        var act = () => _sut.CreateAsync(UserA, Info());

        // Assert
        if (allowed)
        {
            await act();
            _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Once);
        }
        else
        {
            var ex = await Assert.ThrowsAsync<DomainValidationException>(act);
            Assert.Equal(AccessTokenCodes.TOO_MANY_TOKENS, ex.Code);
            Assert.Equal(AccessTokenService.MSG_TOO_MANY_TOKENS, ex.Message);
            _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Never);
        }
    }

    [Fact]
    public async Task CreateAsync_ShouldCountActiveTokensOfTheCallerOnly()
    {
        await _sut.CreateAsync(UserA, Info());

        _tokenRepo.Verify(r => r.CountActiveByUserAsync(UserA, Now), Times.Once);
        _tokenRepo.Verify(r => r.CountActiveByUserAsync(It.Is<long>(id => id != UserA), It.IsAny<DateTime>()), Times.Never);
    }

    [Theory]
    [InlineData("", AccessTokenCodes.NAME_REQUIRED)]
    [InlineData("   ", AccessTokenCodes.NAME_REQUIRED)]
    [InlineData(null, AccessTokenCodes.NAME_REQUIRED)]
    public async Task CreateAsync_ShouldThrowCodedValidation_WhenNameIsInvalid(string name, string code)
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _sut.CreateAsync(UserA, Info(name)));

        Assert.Equal(code, ex.Code);
        _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ShouldThrowNameTooLong_WhenNameHas61Chars()
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _sut.CreateAsync(UserA, Info(new string('x', 61))));

        Assert.Equal(AccessTokenCodes.NAME_TOO_LONG, ex.Code);
    }

    [Fact]
    public async Task CreateAsync_ShouldThrowExpiresAtInvalid_WhenExpirationIsInThePast()
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(
            () => _sut.CreateAsync(UserA, Info(expiresAt: Start.UtcDateTime.AddDays(-1))));

        Assert.Equal(AccessTokenCodes.EXPIRES_AT_INVALID, ex.Code);
        _tokenRepo.Verify(r => r.CountActiveByUserAsync(It.IsAny<long>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ShouldThrowNameRequired_WhenBodyIsNull()
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _sut.CreateAsync(UserA, null));

        Assert.Equal(AccessTokenCodes.NAME_REQUIRED, ex.Code);
    }

    [Fact]
    public async Task ListAsync_ShouldReadOnlyTheCallerTokens_AndCountOnlyActiveOnes()
    {
        // Arrange
        var tokens = new List<PersonalAccessToken>
        {
            Token(1, UserA),
            Token(2, UserA, t => t.ExpiresAt = Now.AddDays(3)),
            Token(3, UserA, t => t.ExpiresAt = Now.AddMinutes(-1)),
            Token(4, UserA, t => t.RevokedAt = Now.AddDays(-1))
        };
        _tokenRepo.Setup(r => r.ListByUserAsync(UserA)).ReturnsAsync(tokens);

        // Act
        var result = await _sut.ListAsync(UserA);

        // Assert
        _tokenRepo.Verify(r => r.ListByUserAsync(UserA), Times.Once);
        _tokenRepo.Verify(r => r.ListByUserAsync(It.Is<long>(id => id != UserA)), Times.Never);
        Assert.Equal(2, result.ActiveCount);
        Assert.Equal(10, result.MaxActive);
        Assert.Equal(
            new[] { AccessTokenStatus.ACTIVE, AccessTokenStatus.EXPIRING, AccessTokenStatus.EXPIRED, AccessTokenStatus.REVOKED },
            result.Tokens.Select(t => t.Status));
        var json = JsonSerializer.Serialize(result);
        foreach (var token in tokens)
            Assert.DoesNotContain(token.TokenHash, json);
        Assert.DoesNotContain("\"value\"", json);
        Assert.DoesNotContain("tokenHash", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AccessTokenInfo_ShouldNotExposeValueOrHash()
    {
        var properties = typeof(AccessTokenInfo).GetProperties().Select(p => p.Name).ToList();

        Assert.DoesNotContain("Value", properties);
        Assert.DoesNotContain("TokenHash", properties);
        Assert.Contains("Value", typeof(AccessTokenCreatedResult).GetProperties().Select(p => p.Name));
    }

    [Fact]
    public async Task RevokeAsync_ShouldThrowNotFound_WhenTokenBelongsToAnotherUser()
    {
        // Arrange: the repository filters by (patId, userId) and answers false for another owner.
        _tokenRepo.Setup(r => r.RevokeAsync(5, UserB, It.IsAny<DateTime>())).ReturnsAsync(false);

        // Act / Assert
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _sut.RevokeAsync(UserB, 5));
        Assert.Equal(AccessTokenService.MSG_TOKEN_NOT_FOUND, ex.Message);
        _tokenRepo.Verify(r => r.RevokeAsync(5, UserB, Now), Times.Once);
    }

    [Fact]
    public async Task RevokeAsync_ShouldSucceedTwice_WhenRepositoryAnswersTrue()
    {
        _tokenRepo.Setup(r => r.RevokeAsync(5, UserA, It.IsAny<DateTime>())).ReturnsAsync(true);

        await _sut.RevokeAsync(UserA, 5);
        await _sut.RevokeAsync(UserA, 5);

        _tokenRepo.Verify(r => r.RevokeAsync(5, UserA, Now), Times.Exactly(2));
    }

    [Fact]
    public void Revoke_ShouldKeepFirstDate_WhenCalledTwice()
    {
        var token = Token(1, UserA);

        token.Revoke(Now);
        token.Revoke(Now.AddHours(1));

        Assert.Equal(Now, token.RevokedAt);
    }

    [Fact]
    public async Task ValidateAsync_ShouldReturnOwner_WhenTokenIsActiveAndUserActive()
    {
        // Arrange
        var value = PersonalAccessToken.GenerateValue();
        var token = Token(9, UserA, t => t.TokenHash = PersonalAccessToken.HashValue(value));
        _tokenRepo.Setup(r => r.GetByHashAsync(token.TokenHash)).ReturnsAsync(token);
        var user = new User { UserId = UserA, IsActive = true, Email = "a@example.com" };
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync(user);

        // Act
        var result = await _sut.ValidateAsync(value);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(9, result.PatId);
        Assert.Same(user, result.User);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("vrt_pat_short")]
    [InlineData("xyz_pat_aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task ValidateAsync_ShouldReturnNullWithoutDatabase_WhenShapeIsWrong(string value)
    {
        Assert.Null(await _sut.ValidateAsync(value));
        _tokenRepo.Verify(r => r.GetByHashAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task ValidateAsync_ShouldReturnNull_WhenTokenExpiresExactlyNow()
    {
        var value = PersonalAccessToken.GenerateValue();
        var token = Token(9, UserA, t => { t.TokenHash = PersonalAccessToken.HashValue(value); t.ExpiresAt = Now; });
        _tokenRepo.Setup(r => r.GetByHashAsync(token.TokenHash)).ReturnsAsync(token);
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync(new User { UserId = UserA, IsActive = true });

        Assert.Null(await _sut.ValidateAsync(value));
    }

    [Fact]
    public async Task TouchLastUsedAsync_ShouldAskRepositoryForOneMinuteResolution()
    {
        await _sut.TouchLastUsedAsync(9);

        _tokenRepo.Verify(r => r.TouchLastUsedAsync(9, Now, TimeSpan.FromMinutes(1)), Times.Once);
    }

    [Fact]
    public void GetSettings_ShouldReturnMcpUrlPrefixAndLimits()
    {
        var settings = _sut.GetSettings();

        Assert.True(settings.Sucesso);
        Assert.Equal("https://viralt.example.com/mcp", settings.McpUrl);
        Assert.Equal("vrt_pat_", settings.TokenPrefix);
        Assert.Equal(10, settings.MaxActive);
        Assert.Equal(366, settings.MaxDays);
    }

    [Fact]
    public void GetSettings_ShouldReturnEmptyMcpUrl_WhenNotConfigured()
    {
        var sut = new AccessTokenService(_tokenRepo.Object, _userRepo.Object, new AccessTokenInsertValidator(_clock), TestPlans.Unlimited());

        Assert.Equal(string.Empty, sut.GetSettings().McpUrl);
    }

    // ---------------------------------------------------------------- feature 017: MCP of the plan

    [Theory]
    [InlineData(PlanCatalog.FREE)]
    [InlineData(PlanCatalog.BASIC)]
    public async Task CreateAsync_ShouldThrowPlanLimit_WhenThePlanHasNoMcp(string planKey)
    {
        var sut = CreateSut("https://viralt.example.com/mcp", PlanCatalog.Get(planKey));

        var ex = await Assert.ThrowsAsync<PlanLimitException>(() => sut.CreateAsync(UserA, Info()));

        Assert.Equal(BillingCodes.PLAN_LIMIT_REACHED, ex.Code);
        Assert.Equal(PlanLimitKinds.MCP, ex.Limit);
        Assert.Equal(PlanCatalog.BUSINESS, ex.RequiredPlan);
        Assert.Equal(PlanLimitService.MSG_MCP, ex.Message);
        _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_ShouldCheckThePlanBeforeTheInput()
    {
        var sut = CreateSut("https://viralt.example.com/mcp", PlanCatalog.Free);

        await Assert.ThrowsAsync<PlanLimitException>(() => sut.CreateAsync(UserA, null));
    }

    [Theory]
    [InlineData(PlanCatalog.BUSINESS)]
    [InlineData(PlanCatalog.ENTERPRISE)]
    public async Task CreateAsync_ShouldCreate_WhenThePlanHasMcp(string planKey)
    {
        var sut = CreateSut("https://viralt.example.com/mcp", PlanCatalog.Get(planKey));

        var result = await sut.CreateAsync(UserA, Info());

        Assert.True(result.Sucesso);
        _tokenRepo.Verify(r => r.InsertAsync(It.IsAny<PersonalAccessToken>()), Times.Once);
    }

    [Theory]
    [InlineData(PlanCatalog.FREE, false)]
    [InlineData(PlanCatalog.BASIC, false)]
    [InlineData(PlanCatalog.BUSINESS, true)]
    [InlineData(PlanCatalog.ENTERPRISE, true)]
    public async Task ValidateAsync_ShouldReportMcpAllowed_FromThePlanOfTheOwner(string planKey, bool allowed)
    {
        var value = PersonalAccessToken.GenerateValue();
        var token = Token(9, UserA, t => t.TokenHash = PersonalAccessToken.HashValue(value));
        _tokenRepo.Setup(r => r.GetByHashAsync(token.TokenHash)).ReturnsAsync(token);
        _userRepo.Setup(r => r.GetByIdAsync(UserA)).ReturnsAsync(new User { UserId = UserA, IsActive = true, Email = "a@example.com" });

        var result = await CreateSut("https://viralt.example.com/mcp", PlanCatalog.Get(planKey)).ValidateAsync(value);

        // The token stays valid (not null → never 401); only McpAllowed changes, so it works again after an upgrade.
        Assert.NotNull(result);
        Assert.Equal(allowed, result.McpAllowed);
        _tokenRepo.Verify(r => r.RevokeAsync(It.IsAny<long>(), It.IsAny<long>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public void AccessTokenValidation_ShouldAllowMcpByDefault()
    {
        Assert.True(new Viralt.Domain.Interfaces.Services.AccessTokenValidation().McpAllowed);
    }
}
