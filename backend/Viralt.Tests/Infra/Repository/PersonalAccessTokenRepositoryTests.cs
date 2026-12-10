using Microsoft.EntityFrameworkCore;
using Viralt.Domain.Models;
using Viralt.Infra.Context;
using Viralt.Infra.Repository;

namespace Viralt.Tests.Infra.Repository;

/// <summary>
/// T021/T041 (feature 013) — query rules of <see cref="PersonalAccessTokenRepository"/> that EF InMemory
/// can run: active count (expired and revoked do not count), listing scoped to the owner, revocation
/// by owner (idempotent), and the expiry-notice selection (revoked, expired, already notified and
/// total lifetime ≤ 8 days are excluded). <c>TouchLastUsedAsync</c> / <c>TryMarkExpiryNoticeAsync</c> use
/// <c>ExecuteUpdateAsync</c> (not supported by InMemory) and are covered through mocks.
/// </summary>
public class PersonalAccessTokenRepositoryTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 9, 15, 0, 0);
    private readonly ViraltContext _context;
    private readonly PersonalAccessTokenRepository _sut;
    private long _next = 1;

    public PersonalAccessTokenRepositoryTests()
    {
        _context = new ViraltContext(new DbContextOptionsBuilder<ViraltContext>()
            .UseInMemoryDatabase($"viralt-pat-{Guid.NewGuid():N}").Options);
        _sut = new PersonalAccessTokenRepository(_context);
    }

    public void Dispose() => _context.Dispose();

    private PersonalAccessToken Add(long userId, DateTime createdAt, DateTime expiresAt, DateTime? revokedAt = null, DateTime? noticeAt = null)
    {
        var id = _next++;
        var token = new PersonalAccessToken
        {
            PatId = id,
            UserId = userId,
            Name = $"t{id}",
            TokenPrefix = $"vrt_pat_{id:0000}",
            TokenHash = $"{id:x64}",
            CreatedAt = createdAt,
            ExpiresAt = expiresAt,
            RevokedAt = revokedAt,
            ExpiryNoticeSentAt = noticeAt
        };
        _context.PersonalAccessTokens.Add(token);
        _context.SaveChanges();
        return token;
    }

    [Fact]
    public async Task CountActiveByUserAsync_ShouldIgnoreExpiredRevokedAndOtherUsers()
    {
        Add(1, Now.AddDays(-1), Now.AddDays(10));
        Add(1, Now.AddDays(-1), Now.AddDays(10));
        Add(1, Now.AddDays(-9), Now);                         // expires exactly now: expired
        Add(1, Now.AddDays(-9), Now.AddDays(-1));
        Add(1, Now.AddDays(-1), Now.AddDays(10), revokedAt: Now.AddHours(-1));
        Add(2, Now.AddDays(-1), Now.AddDays(10));

        Assert.Equal(2, await _sut.CountActiveByUserAsync(1, Now));
        Assert.Equal(1, await _sut.CountActiveByUserAsync(2, Now));
    }

    [Fact]
    public async Task ListByUserAsync_ShouldReturnOnlyOwnerTokens_NewestFirst()
    {
        var older = Add(1, Now.AddDays(-5), Now.AddDays(10));
        var newer = Add(1, Now.AddDays(-1), Now.AddDays(10), revokedAt: Now);
        Add(2, Now, Now.AddDays(10));

        var list = await _sut.ListByUserAsync(1);

        Assert.Equal(new[] { newer.PatId, older.PatId }, list.Select(t => t.PatId));
    }

    [Fact]
    public async Task RevokeAsync_ShouldReturnFalse_ForAnotherOwner_AndBeIdempotentForTheOwner()
    {
        var token = Add(1, Now.AddDays(-1), Now.AddDays(10));

        var other = await _sut.RevokeAsync(token.PatId, 2, Now);
        var first = await _sut.RevokeAsync(token.PatId, 1, Now);
        var second = await _sut.RevokeAsync(token.PatId, 1, Now.AddHours(1));

        Assert.False(other);
        Assert.True(first);
        Assert.True(second);
        Assert.Equal(Now, (await _sut.GetByIdAsync(token.PatId)).RevokedAt);
    }

    [Fact]
    public async Task GetByHashAsync_ShouldFindByHashWhateverTheStatus()
    {
        var revoked = Add(1, Now.AddDays(-1), Now.AddDays(10), revokedAt: Now);

        Assert.Equal(revoked.PatId, (await _sut.GetByHashAsync(revoked.TokenHash)).PatId);
        Assert.Null(await _sut.GetByHashAsync(new string('f', 64)));
    }

    [Fact]
    public async Task ListPendingExpiryNoticeAsync_ShouldSelectOnlyEligibleTokens()
    {
        // Arrange
        var window = PersonalAccessToken.EXPIRING_WINDOW;
        var minLifetime = PersonalAccessToken.MIN_LIFETIME_FOR_NOTICE;
        var eligible = Add(1, Now.AddDays(-30), Now.AddDays(3));
        var eligibleEdge = Add(1, Now.AddDays(-30), Now.AddDays(7));
        Add(1, Now.AddDays(-30), Now.AddDays(8));                                 // outside the window
        Add(1, Now.AddDays(-30), Now.AddDays(3), revokedAt: Now.AddDays(-1));      // revoked
        Add(1, Now.AddDays(-30), Now.AddMinutes(-1));                              // expired
        Add(1, Now.AddDays(-30), Now.AddDays(2), noticeAt: Now.AddDays(-1));       // already notified
        Add(1, Now.AddDays(-1), Now.AddDays(5));                                   // lifetime 6 days
        Add(1, Now.AddDays(-2), Now.AddDays(5));                                   // lifetime exactly 7 days
        Add(1, Now.AddDays(-2).AddSeconds(-2), Now.AddDays(5));                   // lifetime 7 days + 2 s ("7 days" shortcut)
        Add(1, Now.AddDays(-2).AddHours(-23), Now.AddDays(5));                    // lifetime 7 days 23 h (end of the day)
        Add(1, Now.AddDays(-3), Now.AddDays(5));                                   // lifetime exactly 8 days
        var nineDays = Add(1, Now.AddDays(-4), Now.AddDays(5));                    // lifetime 9 days

        // Act
        var pending = await _sut.ListPendingExpiryNoticeAsync(Now, Now.Add(window), minLifetime);

        // Assert
        Assert.Equal(8, PersonalAccessToken.MIN_LIFETIME_FOR_NOTICE_DAYS);
        Assert.Equal(new[] { eligible.PatId, nineDays.PatId, eligibleEdge.PatId }, pending.Select(t => t.PatId));
    }
}
