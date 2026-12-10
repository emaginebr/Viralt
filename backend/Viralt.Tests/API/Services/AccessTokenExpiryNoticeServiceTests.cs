using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Viralt.API.Services;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Infra.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.API.Services;

/// <summary>
/// T041 — API part (feature 013, research R8): <see cref="AccessTokenExpiryNoticeService.RunOnceAsync"/>
/// sends the <c>access-token-expiring</c> e-mail once per token, skips revoked / expired / total
/// lifetime ≤ 8 days, never sends when the conditional mark returns 0 rows, and a send failure is only logged.
/// The selection runs on the real repository query (EF InMemory); the conditional mark
/// (<c>ExecuteUpdateAsync</c>, unsupported by InMemory) is emulated or mocked.
/// </summary>
public class AccessTokenExpiryNoticeServiceTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 9, 15, 0, 0, TimeSpan.Zero);

    private readonly FixedTimeProvider _clock = new(Start);
    private readonly Mock<IUserRepository<User>> _userRepo = new();
    private readonly Mock<IEmailNotificationService> _notifications = new();
    private readonly ListLogger<AccessTokenExpiryNoticeService> _logger = new();
    private readonly ViraltContext _context;
    private readonly User _owner = new() { UserId = 7, Name = "Ana", Email = "ana@example.com", IsActive = true };
    private long _next = 1;

    public AccessTokenExpiryNoticeServiceTests()
    {
        _context = new ViraltContext(new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"viralt-pat-notice-{Guid.NewGuid():N}").Options);
        _userRepo.Setup(r => r.GetByIdAsync(_owner.UserId)).ReturnsAsync(_owner);
        _notifications.Setup(n => n.SendAccessTokenExpiringAsync(It.IsAny<User>(), It.IsAny<PersonalAccessToken>(), It.IsAny<int>()))
            .ReturnsAsync(true);
    }

    public void Dispose() => _context.Dispose();

    private DateTime Now => _clock.NowUnspecified;

    private AccessTokenExpiryNoticeService CreateSut(IPersonalAccessTokenRepository<PersonalAccessToken> tokenRepository)
    {
        var services = new ServiceCollection();
        services.AddSingleton(tokenRepository);
        services.AddSingleton(_userRepo.Object);
        services.AddSingleton(_notifications.Object);
        var provider = services.BuildServiceProvider();
        return new AccessTokenExpiryNoticeService(provider.GetRequiredService<IServiceScopeFactory>(), _clock, _logger);
    }

    private AccessTokenExpiryNoticeService CreateSut() => CreateSut(new InMemoryMarkRepository(_context));

    private PersonalAccessToken Add(DateTime createdAt, DateTime expiresAt, DateTime? revokedAt = null, long? userId = null)
    {
        var id = _next++;
        var token = new PersonalAccessToken
        {
            PatId = id,
            UserId = userId ?? _owner.UserId,
            Name = $"t{id}",
            TokenPrefix = $"vrt_pat_{id:0000}",
            TokenHash = PersonalAccessToken.HashValue($"value-{id}"),
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
            RevokedAt = revokedAt
        };
        _context.PersonalAccessTokens.Add(token);
        _context.SaveChanges();
        return token;
    }

    private void VerifySent(long patId, Times times) =>
        _notifications.Verify(n => n.SendAccessTokenExpiringAsync(It.IsAny<User>(), It.Is<PersonalAccessToken>(t => t.PatId == patId), It.IsAny<int>()), times);

    [Fact]
    public async Task RunOnceAsync_ShouldSendOncePerToken_AcrossPasses()
    {
        // Arrange
        var token = Add(Now.AddDays(-30), Now.AddDays(5));
        var sut = CreateSut();

        // Act
        var first = await sut.RunOnceAsync();
        _clock.Advance(TimeSpan.FromHours(1));
        var second = await sut.RunOnceAsync();

        // Assert
        Assert.Equal(1, first);
        Assert.Equal(0, second);
        VerifySent(token.PatId, Times.Once());
        _notifications.Verify(n => n.SendAccessTokenExpiringAsync(_owner, It.IsAny<PersonalAccessToken>(), 5), Times.Once);
        Assert.NotNull(_context.PersonalAccessTokens.Single().ExpiryNoticeSentAt);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldSkipRevokedExpiredAndShortLivedTokens()
    {
        // Arrange
        var revoked = Add(Now.AddDays(-30), Now.AddDays(3), revokedAt: Now.AddDays(-1));
        var expired = Add(Now.AddDays(-30), Now.AddHours(-1));
        var shortLived = Add(Now.AddDays(-1), Now.AddDays(6));          // lifetime 7 days (≤ 8)
        var farAway = Add(Now.AddDays(-30), Now.AddDays(20));            // not expiring yet
        var eligible = Add(Now.AddDays(-30), Now.AddDays(2));

        // Act
        var sent = await CreateSut().RunOnceAsync();

        // Assert
        Assert.Equal(1, sent);
        VerifySent(eligible.PatId, Times.Once());
        VerifySent(revoked.PatId, Times.Never());
        VerifySent(expired.PatId, Times.Never());
        VerifySent(shortLived.PatId, Times.Never());
        VerifySent(farAway.PatId, Times.Never());
    }

    [Fact]
    public async Task RunOnceAsync_ShouldNotSend_WhenConditionalMarkUpdatesNoRow()
    {
        // Arrange: another replica marked it between the select and the update.
        var token = Add(Now.AddDays(-30), Now.AddDays(3));
        var repo = new Mock<IPersonalAccessTokenRepository<PersonalAccessToken>>();
        repo.Setup(r => r.ListPendingExpiryNoticeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(new List<PersonalAccessToken> { token });
        repo.Setup(r => r.TryMarkExpiryNoticeAsync(token.PatId, It.IsAny<DateTime>())).ReturnsAsync(false);

        // Act
        var sent = await CreateSut(repo.Object).RunOnceAsync();

        // Assert
        Assert.Equal(0, sent);
        repo.Verify(r => r.TryMarkExpiryNoticeAsync(token.PatId, Now), Times.Once);
        _notifications.Verify(n => n.SendAccessTokenExpiringAsync(It.IsAny<User>(), It.IsAny<PersonalAccessToken>(), It.IsAny<int>()), Times.Never);
        _userRepo.Verify(r => r.GetByIdAsync(It.IsAny<long>()), Times.Never);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldAskTheRepositoryForTheSevenDayWindow_AndMarkBeforeSending()
    {
        // Arrange
        var token = Add(Now.AddDays(-30), Now.AddDays(3));
        var order = new List<string>();
        var repo = new Mock<IPersonalAccessTokenRepository<PersonalAccessToken>>();
        repo.Setup(r => r.ListPendingExpiryNoticeAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), It.IsAny<TimeSpan>()))
            .ReturnsAsync(new List<PersonalAccessToken> { token });
        repo.Setup(r => r.TryMarkExpiryNoticeAsync(token.PatId, It.IsAny<DateTime>()))
            .Callback(() => order.Add("mark")).ReturnsAsync(true);
        _notifications.Setup(n => n.SendAccessTokenExpiringAsync(It.IsAny<User>(), It.IsAny<PersonalAccessToken>(), It.IsAny<int>()))
            .Callback(() => order.Add("send")).ReturnsAsync(true);

        // Act
        await CreateSut(repo.Object).RunOnceAsync();

        // Assert
        repo.Verify(r => r.ListPendingExpiryNoticeAsync(Now, Now.AddDays(7), TimeSpan.FromDays(8)), Times.Once);
        Assert.Equal(new[] { "mark", "send" }, order);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldOnlyLog_WhenSendThrows_AndNeverRetry()
    {
        // Arrange
        var failing = Add(Now.AddDays(-30), Now.AddDays(2));
        var next = Add(Now.AddDays(-30), Now.AddDays(4));
        _notifications.Setup(n => n.SendAccessTokenExpiringAsync(It.IsAny<User>(), It.Is<PersonalAccessToken>(t => t.PatId == failing.PatId), It.IsAny<int>()))
            .ThrowsAsync(new InvalidOperationException("provider down"));
        var sut = CreateSut();

        // Act
        var first = await sut.RunOnceAsync();
        var second = await sut.RunOnceAsync();

        // Assert
        Assert.Equal(1, first);
        Assert.Equal(0, second);
        VerifySent(failing.PatId, Times.Once());
        VerifySent(next.PatId, Times.Once());
        var error = Assert.Single(_logger.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains(failing.PatId.ToString(), error.Message);
        Assert.DoesNotContain(failing.TokenHash, _logger.AllText);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldLogWarning_WhenProviderRefuses()
    {
        // Arrange
        var token = Add(Now.AddDays(-30), Now.AddDays(2));
        _notifications.Setup(n => n.SendAccessTokenExpiringAsync(It.IsAny<User>(), It.IsAny<PersonalAccessToken>(), It.IsAny<int>()))
            .ReturnsAsync(false);

        // Act
        var sent = await CreateSut().RunOnceAsync();

        // Assert
        Assert.Equal(0, sent);
        Assert.Contains(_logger.Entries, e => e.Level == LogLevel.Warning && e.Message.Contains(token.PatId.ToString()));
        Assert.NotNull(_context.PersonalAccessTokens.Single().ExpiryNoticeSentAt);
    }

    [Fact]
    public async Task RunOnceAsync_ShouldNotSend_WhenUserIsMissingOrInactive()
    {
        // Arrange
        var missingUser = Add(Now.AddDays(-30), Now.AddDays(2), userId: 404);
        var inactive = new User { UserId = 8, Email = "x@example.com", IsActive = false };
        _userRepo.Setup(r => r.GetByIdAsync(8)).ReturnsAsync(inactive);
        var inactiveToken = Add(Now.AddDays(-30), Now.AddDays(2), userId: 8);

        // Act
        var sent = await CreateSut().RunOnceAsync();

        // Assert
        Assert.Equal(0, sent);
        VerifySent(missingUser.PatId, Times.Never());
        VerifySent(inactiveToken.PatId, Times.Never());
    }

    /// <summary>
    /// Docker validation bug: the "7 days" shortcut sends the end of the chosen day, so a fresh token can
    /// live 7 d + seconds up to ~8 d; those never get the notice. 9 days does.
    /// </summary>
    [Theory]
    [InlineData(7 * 24 * 3600 + 2, false)]          // 7 d + 2 s
    [InlineData((7 * 24 + 23) * 3600, false)]       // 7 d 23 h
    [InlineData(8 * 24 * 3600, false)]              // exactly 8 d
    [InlineData(9 * 24 * 3600, true)]               // 9 d
    public async Task RunOnceAsync_ShouldNotifyOnlyTokensLivingMoreThanEightDays(int lifetimeSeconds, bool expectNotice)
    {
        // Arrange: expires in 5 days (inside the 7-day window), created lifetime before that.
        var expiresAt = Now.AddDays(5);
        var token = Add(expiresAt.AddSeconds(-lifetimeSeconds), expiresAt);

        // Act
        var sent = await CreateSut().RunOnceAsync();

        // Assert
        Assert.Equal(expectNotice ? 1 : 0, sent);
        VerifySent(token.PatId, expectNotice ? Times.Once() : Times.Never());
    }

    [Theory]
    [InlineData(0.5, 1)]
    [InlineData(1, 1)]
    [InlineData(6.2, 7)]
    [InlineData(7, 7)]
    public async Task RunOnceAsync_ShouldRoundRemainingDaysUp(double daysLeft, int expected)
    {
        Add(Now.AddDays(-60), Now.AddDays(daysLeft));

        await CreateSut().RunOnceAsync();

        _notifications.Verify(n => n.SendAccessTokenExpiringAsync(_owner, It.IsAny<PersonalAccessToken>(), expected), Times.Once);
    }

    /// <summary>
    /// Real selection query over InMemory; the conditional <c>UPDATE … WHERE expiry_notice_sent_at IS NULL</c>
    /// emulated in memory (same semantics: true only for the caller that marked it).
    /// </summary>
    private sealed class InMemoryMarkRepository : IPersonalAccessTokenRepository<PersonalAccessToken>
    {
        private readonly ViraltContext _context;
        private readonly PersonalAccessTokenRepository _inner;

        public InMemoryMarkRepository(ViraltContext context)
        {
            _context = context;
            _inner = new PersonalAccessTokenRepository(context);
        }

        public Task<List<PersonalAccessToken>> ListPendingExpiryNoticeAsync(DateTime now, DateTime until, TimeSpan minLifetime) =>
            _inner.ListPendingExpiryNoticeAsync(now, until, minLifetime);

        public async Task<bool> TryMarkExpiryNoticeAsync(long patId, DateTime now)
        {
            var token = await _context.PersonalAccessTokens.FirstOrDefaultAsync(x => x.PatId == patId && x.ExpiryNoticeSentAt == null);
            if (token == null)
                return false;
            token.ExpiryNoticeSentAt = now;
            await _context.SaveChangesAsync();
            return true;
        }

        public Task<PersonalAccessToken> GetByHashAsync(string tokenHash) => _inner.GetByHashAsync(tokenHash);
        public Task<PersonalAccessToken> GetByIdAsync(long patId) => _inner.GetByIdAsync(patId);
        public Task<List<PersonalAccessToken>> ListByUserAsync(long userId) => _inner.ListByUserAsync(userId);
        public Task<int> CountActiveByUserAsync(long userId, DateTime now) => _inner.CountActiveByUserAsync(userId, now);
        public Task<PersonalAccessToken> InsertAsync(PersonalAccessToken model) => _inner.InsertAsync(model);
        public Task<bool> RevokeAsync(long patId, long userId, DateTime now) => _inner.RevokeAsync(patId, userId, now);
        public Task<bool> TouchLastUsedAsync(long patId, DateTime now, TimeSpan resolution) => throw new NotSupportedException();
    }
}
