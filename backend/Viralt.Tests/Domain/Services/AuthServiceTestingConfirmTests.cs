using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Settings;
using Viralt.DTO.Testing;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

/// <summary>
/// T004/T006 (feature 020, research R4) — <see cref="AuthService.ConfirmEmailForTestingAsync"/>: only the
/// test domain (400 <c>TEST_EMAIL_DOMAIN</c>), existing account (404 <c>USER_NOT_FOUND</c>), sets
/// <c>email_confirmed_at</c> only when null (idempotent) and invalidates the confirmed-e-mail cache like
/// the link confirmation. Logs the userId, never the e-mail.
/// </summary>
public class AuthServiceTestingConfirmTests
{
    private const long UserId = 77;
    private const string Email = "owner-1@e2e.viralt.test";
    private static readonly DateTimeOffset Start = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository<User>> _users = new();
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly FixedTimeProvider _clock = new(Start);
    private readonly ListLogger<AuthService> _log = new();
    private readonly AuthService _sut;

    public AuthServiceTestingConfirmTests()
    {
        _users.Setup(r => r.UpdateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        _sut = new AuthService(_users.Object,
            new Mock<IPasswordResetTokenRepository<PasswordResetToken>>().Object,
            new Mock<IPasswordHashAppService>().Object,
            new Mock<ITokenService>().Object,
            new Mock<IEmailNotificationService>().Object,
            new Mock<IEmailConfirmationService>().Object,
            _log, _clock, _cache,
            Options.Create(new TestingSettings()));
    }

    private User ArrangeUser(DateTime? confirmedAt = null)
    {
        var user = new User { UserId = UserId, Name = "Owner", Email = Email, EmailConfirmedAt = confirmedAt };
        _users.Setup(r => r.GetByEmailAsync(Email)).ReturnsAsync(user);
        return user;
    }

    [Theory]
    [InlineData("ana@gmail.com")]
    [InlineData("owner@viralt.test")]
    [InlineData("owner@e2e.viralt.test.evil.com")]
    [InlineData("")]
    [InlineData(null)]
    public async Task ShouldRefuseTestEmailDomain_OutsideTheTestDomain(string email)
    {
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _sut.ConfirmEmailForTestingAsync(email));

        Assert.Equal(TestingCodes.TEST_EMAIL_DOMAIN, ex.Code);
        _users.Verify(r => r.GetByEmailAsync(It.IsAny<string>()), Times.Never);
        _users.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task ShouldThrowUserNotFound_WithoutAccount()
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(() => _sut.ConfirmEmailForTestingAsync("nobody@e2e.viralt.test"));

        Assert.Equal(TestingCodes.USER_NOT_FOUND, ex.Code);
    }

    [Fact]
    public async Task ShouldSetEmailConfirmedAt_AndInvalidateTheCache()
    {
        var user = ArrangeUser();
        _cache.Set(EmailConfirmedCache.Key(UserId), false);

        await _sut.ConfirmEmailForTestingAsync(" Owner-1@E2E.Viralt.Test ");

        Assert.Equal(_clock.NowUnspecified, user.EmailConfirmedAt);
        Assert.True(user.EmailConfirmed);
        _users.Verify(r => r.UpdateAsync(user), Times.Once);
        Assert.False(_cache.TryGetValue(EmailConfirmedCache.Key(UserId), out _));
    }

    [Fact]
    public async Task ShouldBeIdempotent_WhenAlreadyConfirmed()
    {
        var confirmedAt = new DateTime(2026, 12, 1, 8, 0, 0);
        var user = ArrangeUser(confirmedAt);
        _cache.Set(EmailConfirmedCache.Key(UserId), true);

        await _sut.ConfirmEmailForTestingAsync(Email);
        await _sut.ConfirmEmailForTestingAsync(Email);

        Assert.Equal(confirmedAt, user.EmailConfirmedAt);
        _users.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
        Assert.False(_cache.TryGetValue(EmailConfirmedCache.Key(UserId), out _));
    }

    [Fact]
    public async Task ShouldLogTheUserIdButNeverTheEmail()
    {
        ArrangeUser();

        await _sut.ConfirmEmailForTestingAsync(Email);

        Assert.Contains(UserId.ToString(), _log.AllText);
        Assert.DoesNotContain(Email, _log.AllText, StringComparison.OrdinalIgnoreCase);
    }
}
