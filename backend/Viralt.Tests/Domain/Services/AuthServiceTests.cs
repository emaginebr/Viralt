using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Services;
using Viralt.DTO.Auth;
using Viralt.DTO.Email;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.Infra.AppServices;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;
using Viralt.Tests.Helpers;

namespace Viralt.Tests.Domain.Services;

public class AuthServiceTests
{
    private const long UserId = 42;
    private const string Email = "ana@example.com";
    private const string Password = "Senha123";
    private const string NewPassword = "NovaSenha456";
    private const string FrontendBaseUrl = "https://app.viralt.test";
    private const string IssuedJwt = "jwt-token";

    private static readonly DateTimeOffset Start = new(2026, 11, 28, 12, 0, 0, TimeSpan.Zero);

    private readonly Mock<IUserRepository<User>> _userRepositoryMock = new();
    private readonly Mock<IPasswordResetTokenRepository<PasswordResetToken>> _resetTokenRepositoryMock = new();
    private readonly Mock<IPasswordHashAppService> _passwordHashMock = new();
    private readonly Mock<ITokenService> _tokenServiceMock = new();
    private readonly Mock<IMailerSendAppService> _mailerSendMock = new();
    private readonly Mock<IEmailConfirmationService> _confirmationServiceMock = new();
    private readonly FixedTimeProvider _clock = new(Start);
    private readonly Dictionary<string, PasswordResetToken> _tokensByHash = new();
    private readonly List<MailerInfo> _sentMails = new();
    private readonly AuthService _sut;

    public AuthServiceTests()
    {
        // Deterministic fake hasher: the stored hash is never the plain password.
        _passwordHashMock.Setup(h => h.Hash(It.IsAny<string>())).Returns<string>(p => "HASH:" + p);
        _passwordHashMock
            .Setup(h => h.Verify(It.IsAny<string>(), It.IsAny<string>()))
            .Returns<string, string>((hash, p) => (hash == "HASH:" + p, false));

        _userRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<User>())).ReturnsAsync((User u) => u);
        _userRepositoryMock.Setup(r => r.InsertAsync(It.IsAny<User>()))
            .ReturnsAsync((User u) => { u.UserId = UserId; return u; });

        _tokenServiceMock
            .Setup(t => t.Generate(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>()))
            .Returns((IssuedJwt, Start.UtcDateTime.AddDays(90)));

        _resetTokenRepositoryMock
            .Setup(r => r.GetByTokenHashAsync(It.IsAny<string>()))
            .ReturnsAsync((string hash) => _tokensByHash.TryGetValue(hash, out var t) ? t : null);
        _resetTokenRepositoryMock
            .Setup(r => r.ListActiveByUserAsync(It.IsAny<long>(), It.IsAny<DateTime>()))
            .ReturnsAsync(new List<PasswordResetToken>());
        _resetTokenRepositoryMock.Setup(r => r.InsertAsync(It.IsAny<PasswordResetToken>()))
            .ReturnsAsync((PasswordResetToken t) => t);
        _resetTokenRepositoryMock.Setup(r => r.UpdateAsync(It.IsAny<PasswordResetToken>()))
            .ReturnsAsync((PasswordResetToken t) => t);

        _mailerSendMock
            .Setup(m => m.SendMail(It.IsAny<MailerInfo>()))
            .Callback<MailerInfo>(m => _sentMails.Add(m))
            .ReturnsAsync(new MailerSendResult());

        _confirmationServiceMock
            .Setup(c => c.CreateTokenAsync(It.IsAny<EmailConfirmationPurpose>(), It.IsAny<long>(), It.IsAny<string>()))
            .ReturnsAsync("confirm-code");

        _sut = new AuthService(
            _userRepositoryMock.Object,
            _resetTokenRepositoryMock.Object,
            _passwordHashMock.Object,
            _tokenServiceMock.Object,
            // Feature 010: e-mails come from the templates through the notification service.
            new EmailNotificationService(new EmailTemplateService(), _mailerSendMock.Object,
                Options.Create(new FrontendSetting { BaseUrl = FrontendBaseUrl })),
            _confirmationServiceMock.Object,
            NullLogger<AuthService>.Instance,
            _clock);
    }

    private User ArrangeUser(bool isActive = true, int failedLoginCount = 0, DateTime? lockoutUntil = null)
    {
        var user = new User
        {
            UserId = UserId,
            Name = "Ana",
            Email = Email,
            PasswordHash = "HASH:" + Password,
            IsActive = isActive,
            FailedLoginCount = failedLoginCount,
            LockoutUntil = lockoutUntil
        };
        _userRepositoryMock.Setup(r => r.GetByEmailAsync(Email)).ReturnsAsync(user);
        _userRepositoryMock.Setup(r => r.GetByIdAsync(UserId)).ReturnsAsync(user);
        return user;
    }

    private PasswordResetToken ArrangeResetToken(string rawToken, DateTime expiresAt, DateTime? usedAt = null)
    {
        var token = new PasswordResetToken
        {
            PasswordResetTokenId = 1,
            UserId = UserId,
            TokenHash = AuthService.HashResetToken(rawToken),
            CreatedAt = expiresAt.AddHours(-1),
            ExpiresAt = expiresAt,
            UsedAt = usedAt
        };
        _tokensByHash[token.TokenHash] = token;
        return token;
    }

    private Task<AuthResult> Login(string password) =>
        _sut.LoginAsync(new LoginInfo { Email = Email, Password = password });

    // ---------- register ----------

    [Fact]
    public async Task RegisterAsync_ShouldThrowConflict_WhenEmailAlreadyExists()
    {
        // Arrange
        _userRepositoryMock.Setup(r => r.ExistsEmailAsync(Email, null)).ReturnsAsync(true);

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() => _sut.RegisterAsync(
            new RegisterInfo { Name = "Ana", Email = "  ANA@Example.com ", Password = Password }));

        // Assert
        Assert.Equal(AuthService.EMAIL_IN_USE, ex.Message);
        _userRepositoryMock.Verify(r => r.ExistsEmailAsync(Email, null), Times.Once);
        _userRepositoryMock.Verify(r => r.InsertAsync(It.IsAny<User>()), Times.Never);
        _tokenServiceMock.Verify(
            t => t.Generate(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>()),
            Times.Never);
    }

    [Fact]
    public async Task RegisterAsync_ShouldStoreHashAndReturnToken_WhenEmailIsNew()
    {
        // Arrange
        User inserted = null;
        _userRepositoryMock.Setup(r => r.ExistsEmailAsync(Email, null)).ReturnsAsync(false);
        _userRepositoryMock.Setup(r => r.InsertAsync(It.IsAny<User>()))
            .Callback<User>(u => inserted = u)
            .ReturnsAsync((User u) => { u.UserId = UserId; return u; });

        // Act
        var result = await _sut.RegisterAsync(new RegisterInfo { Name = " Ana ", Email = "Ana@Example.com", Password = Password });

        // Assert
        Assert.Equal(IssuedJwt, result.Token);
        Assert.Equal(UserId, result.User.UserId);
        Assert.Equal(Email, result.User.Email);
        Assert.NotNull(inserted);
        Assert.Equal(Email, inserted.Email);
        Assert.Equal("Ana", inserted.Name);
        Assert.NotEqual(Password, inserted.PasswordHash);
        Assert.Equal(DateTimeKind.Unspecified, inserted.CreatedAt.Kind);
    }

    // ---------- login ----------

    [Fact]
    public async Task LoginAsync_ShouldReturnTokenAndResetCounter_WhenPasswordIsCorrect()
    {
        // Arrange
        var user = ArrangeUser(failedLoginCount: 3);

        // Act
        var result = await Login(Password);

        // Assert
        Assert.Equal(IssuedJwt, result.Token);
        Assert.Equal(UserId, result.User.UserId);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutUntil);
        Assert.Equal(_clock.NowUnspecified, user.LastLoginAt);
        _tokenServiceMock.Verify(t => t.Generate(UserId, Email, "Ana", It.IsAny<IEnumerable<string>>()), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_ShouldThrowGenericUnauthorizedAndCountFailure_WhenPasswordIsWrong()
    {
        // Arrange
        var user = ArrangeUser();

        // Act
        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Login("Errada999"));

        // Assert
        Assert.Equal(AuthService.INVALID_CREDENTIALS, ex.Message);
        Assert.Equal(1, user.FailedLoginCount);
        Assert.Null(user.LockoutUntil);
        _userRepositoryMock.Verify(r => r.UpdateAsync(user), Times.Once);
    }

    [Fact]
    public async Task LoginAsync_ShouldLockAccountFor15Minutes_WhenFiveConsecutiveFailures()
    {
        // Arrange
        var user = ArrangeUser();

        // Act: 5 wrong passwords
        for (var i = 0; i < User.MAX_FAILED_LOGINS; i++)
            await Assert.ThrowsAsync<UnauthorizedException>(() => Login("Errada999"));

        // Assert: locked until now + 15 min
        Assert.Equal(_clock.NowUnspecified.AddMinutes(15), user.LockoutUntil);

        // Even the right password is refused during the lockout, with the same generic message
        var locked = await Assert.ThrowsAsync<UnauthorizedException>(() => Login(Password));
        Assert.Equal(AuthService.INVALID_CREDENTIALS, locked.Message);

        _clock.Advance(TimeSpan.FromMinutes(14).Add(TimeSpan.FromSeconds(59)));
        await Assert.ThrowsAsync<UnauthorizedException>(() => Login(Password));

        _tokenServiceMock.Verify(
            t => t.Generate(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>()),
            Times.Never);

        // After 15 minutes the account is usable again
        _clock.Advance(TimeSpan.FromSeconds(2));
        var result = await Login(Password);
        Assert.Equal(IssuedJwt, result.Token);
        Assert.Null(user.LockoutUntil);
        Assert.Equal(0, user.FailedLoginCount);
    }

    [Fact]
    public async Task LoginAsync_ShouldNotLock_WhenOnlyFourFailures()
    {
        // Arrange
        var user = ArrangeUser();
        for (var i = 0; i < User.MAX_FAILED_LOGINS - 1; i++)
            await Assert.ThrowsAsync<UnauthorizedException>(() => Login("Errada999"));

        // Act
        var result = await Login(Password);

        // Assert
        Assert.Null(user.LockoutUntil);
        Assert.Equal(IssuedJwt, result.Token);
    }

    public static IEnumerable<object[]> LoginFailureScenarios() => new[]
    {
        new object[] { "unknown-email" },
        new object[] { "wrong-password" },
        new object[] { "inactive" },
        new object[] { "locked" }
    };

    [Theory]
    [MemberData(nameof(LoginFailureScenarios))]
    public async Task LoginAsync_ShouldReturnSameGenericMessage_WhenAnyLoginFailure(string scenario)
    {
        // Arrange
        var password = Password;
        switch (scenario)
        {
            case "unknown-email":
                _userRepositoryMock.Setup(r => r.GetByEmailAsync(It.IsAny<string>())).ReturnsAsync((User)null);
                break;
            case "wrong-password":
                ArrangeUser();
                password = "Errada999";
                break;
            case "inactive":
                ArrangeUser(isActive: false);
                break;
            case "locked":
                ArrangeUser(lockoutUntil: _clock.NowUnspecified.AddMinutes(10));
                break;
        }

        // Act
        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => Login(password));

        // Assert: same exception type and same message for every cause
        Assert.Equal(typeof(UnauthorizedException), ex.GetType());
        Assert.Equal(AuthService.INVALID_CREDENTIALS, ex.Message);
        _tokenServiceMock.Verify(
            t => t.Generate(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEnumerable<string>>()),
            Times.Never);
    }

    [Fact]
    public async Task LoginAsync_ShouldRefuseAndNotTouchCounter_WhenAccountIsInactive()
    {
        // Arrange
        var user = ArrangeUser(isActive: false);

        // Act
        await Assert.ThrowsAsync<UnauthorizedException>(() => Login(Password));

        // Assert
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LastLoginAt);
        _userRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    // ---------- PUT me ----------

    [Fact]
    public async Task UpdateProfileAsync_ShouldThrowConflict_WhenNewEmailBelongsToAnotherAccount()
    {
        // Arrange
        var user = ArrangeUser();
        const string taken = "bruno@example.com";
        _userRepositoryMock.Setup(r => r.ExistsEmailAsync(taken, UserId)).ReturnsAsync(true);

        // Act
        var ex = await Assert.ThrowsAsync<ConflictException>(() =>
            _sut.UpdateProfileAsync(UserId, new UpdateProfileInfo { Name = "Ana", Email = "Bruno@Example.com" }));

        // Assert
        Assert.Equal(AuthService.EMAIL_IN_USE, ex.Message);
        Assert.Equal(Email, user.Email);
        _userRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task UpdateProfileAsync_ShouldUpdate_WhenEmailIsUnchangedIgnoringCase()
    {
        // Arrange
        var user = ArrangeUser();

        // Act
        var result = await _sut.UpdateProfileAsync(UserId, new UpdateProfileInfo { Name = "Ana Maria", Email = "ANA@example.com" });

        // Assert
        Assert.Equal("Ana Maria", result.Name);
        Assert.Equal(Email, result.Email);
        _userRepositoryMock.Verify(r => r.ExistsEmailAsync(It.IsAny<string>(), It.IsAny<long?>()), Times.Never);
        _userRepositoryMock.Verify(r => r.UpdateAsync(user), Times.Once);
    }

    // ---------- change-password ----------

    [Fact]
    public async Task ChangePasswordAsync_ShouldThrowValidation_WhenCurrentPasswordIsWrong()
    {
        // Arrange
        var user = ArrangeUser();

        // Act
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() => _sut.ChangePasswordAsync(UserId,
            new ChangePasswordInfo { CurrentPassword = "Errada999", NewPassword = NewPassword }));

        // Assert
        Assert.Equal(AuthService.WRONG_CURRENT_PASSWORD, ex.Message);
        Assert.Equal("HASH:" + Password, user.PasswordHash);
        _userRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task ChangePasswordAsync_ShouldStoreNewHash_WhenCurrentPasswordIsRight()
    {
        // Arrange
        var user = ArrangeUser();

        // Act
        await _sut.ChangePasswordAsync(UserId, new ChangePasswordInfo { CurrentPassword = Password, NewPassword = NewPassword });

        // Assert
        Assert.Equal("HASH:" + NewPassword, user.PasswordHash);
        _userRepositoryMock.Verify(r => r.UpdateAsync(user), Times.Once);
    }

    // ---------- forgot-password ----------

    [Fact]
    public async Task ForgotPasswordAsync_ShouldCompleteSilentlyWithoutSideEffects_WhenEmailDoesNotExist()
    {
        // Arrange
        _userRepositoryMock.Setup(r => r.GetByEmailAsync(It.IsAny<string>())).ReturnsAsync((User)null);

        // Act
        var ex = await Record.ExceptionAsync(() => _sut.ForgotPasswordAsync(new ForgotPasswordInfo { Email = "ninguem@example.com" }));

        // Assert: same outcome as an existing e-mail (no exception), nothing stored, nothing sent
        Assert.Null(ex);
        _resetTokenRepositoryMock.Verify(r => r.InsertAsync(It.IsAny<PasswordResetToken>()), Times.Never);
        _mailerSendMock.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Never);
    }

    [Fact]
    public async Task ForgotPasswordAsync_ShouldCompleteTheSameWay_WhenEmailExists()
    {
        // Arrange
        ArrangeUser();

        // Act
        var ex = await Record.ExceptionAsync(() => _sut.ForgotPasswordAsync(new ForgotPasswordInfo { Email = Email }));

        // Assert
        Assert.Null(ex);
        _mailerSendMock.Verify(m => m.SendMail(It.IsAny<MailerInfo>()), Times.Once);
    }

    [Fact]
    public async Task ForgotPasswordAsync_ShouldStoreOnlyTheHashOfTheTokenSentByEmail_WhenEmailExists()
    {
        // Arrange
        ArrangeUser();
        PasswordResetToken inserted = null;
        _resetTokenRepositoryMock.Setup(r => r.InsertAsync(It.IsAny<PasswordResetToken>()))
            .Callback<PasswordResetToken>(t => inserted = t)
            .ReturnsAsync((PasswordResetToken t) => t);

        // Act
        await _sut.ForgotPasswordAsync(new ForgotPasswordInfo { Email = Email });

        // Assert
        var mail = Assert.Single(_sentMails);
        Assert.Equal(Email, mail.To.Single().Email);
        var match = Regex.Match(mail.Text, @"/account/reset-password\?token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success, "The e-mail must carry the reset link with the token");
        var rawToken = match.Groups[1].Value;

        Assert.NotNull(inserted);
        Assert.Equal(UserId, inserted.UserId);
        Assert.Matches("^[0-9a-f]{64}$", inserted.TokenHash);
        Assert.Equal(AuthService.HashResetToken(rawToken), inserted.TokenHash);
        Assert.NotEqual(rawToken, inserted.TokenHash);
        Assert.DoesNotContain(inserted.TokenHash, mail.Text);
        Assert.DoesNotContain(inserted.TokenHash, mail.Html);
        Assert.Equal(_clock.NowUnspecified.AddHours(1), inserted.ExpiresAt);
        Assert.Null(inserted.UsedAt);
        Assert.Contains($"{FrontendBaseUrl}{AuthService.RESET_PASSWORD_PATH}?token={rawToken}", mail.Text);
    }

    [Fact]
    public async Task ForgotPasswordAsync_ShouldInvalidatePreviousActiveTokens_WhenNewRequestIsMade()
    {
        // Arrange
        ArrangeUser();
        var previous1 = new PasswordResetToken { PasswordResetTokenId = 1, UserId = UserId, ExpiresAt = _clock.NowUnspecified.AddMinutes(30) };
        var previous2 = new PasswordResetToken { PasswordResetTokenId = 2, UserId = UserId, ExpiresAt = _clock.NowUnspecified.AddMinutes(50) };
        _resetTokenRepositoryMock
            .Setup(r => r.ListActiveByUserAsync(UserId, _clock.NowUnspecified))
            .ReturnsAsync(new List<PasswordResetToken> { previous1, previous2 });

        // Act
        await _sut.ForgotPasswordAsync(new ForgotPasswordInfo { Email = Email });

        // Assert
        Assert.Equal(_clock.NowUnspecified, previous1.UsedAt);
        Assert.Equal(_clock.NowUnspecified, previous2.UsedAt);
        _resetTokenRepositoryMock.Verify(r => r.UpdateAsync(previous1), Times.Once);
        _resetTokenRepositoryMock.Verify(r => r.UpdateAsync(previous2), Times.Once);
        _resetTokenRepositoryMock.Verify(r => r.InsertAsync(It.IsAny<PasswordResetToken>()), Times.Once);
    }

    [Fact]
    public async Task ForgotPasswordAsync_ShouldNotThrow_WhenMailProviderFails()
    {
        // Arrange
        ArrangeUser();
        _mailerSendMock.Setup(m => m.SendMail(It.IsAny<MailerInfo>()))
            .ThrowsAsync(new InvalidOperationException("MailerSend: HTTP 500"));

        // Act
        var ex = await Record.ExceptionAsync(() => _sut.ForgotPasswordAsync(new ForgotPasswordInfo { Email = Email }));

        // Assert: the caller cannot tell the difference
        Assert.Null(ex);
    }

    // ---------- reset-password ----------

    [Fact]
    public async Task ResetPasswordAsync_ShouldThrowInvalidLink_WhenTokenIsExpired()
    {
        // Arrange
        var user = ArrangeUser();
        ArrangeResetToken("expired-token", expiresAt: _clock.NowUnspecified.AddSeconds(-1));

        // Act
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() =>
            _sut.ResetPasswordAsync(new ResetPasswordInfo { Token = "expired-token", NewPassword = NewPassword }));

        // Assert
        Assert.Equal(AuthService.INVALID_RESET_LINK, ex.Message);
        Assert.Equal("HASH:" + Password, user.PasswordHash);
        _userRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task ResetPasswordAsync_ShouldThrowInvalidLink_WhenTokenWasAlreadyUsed()
    {
        // Arrange
        var user = ArrangeUser();
        ArrangeResetToken("used-token", expiresAt: _clock.NowUnspecified.AddMinutes(30), usedAt: _clock.NowUnspecified.AddMinutes(-5));

        // Act
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() =>
            _sut.ResetPasswordAsync(new ResetPasswordInfo { Token = "used-token", NewPassword = NewPassword }));

        // Assert
        Assert.Equal(AuthService.INVALID_RESET_LINK, ex.Message);
        Assert.Equal("HASH:" + Password, user.PasswordHash);
        _userRepositoryMock.Verify(r => r.UpdateAsync(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task ResetPasswordAsync_ShouldThrowInvalidLink_WhenTokenIsUnknown()
    {
        // Arrange
        ArrangeUser();

        // Act
        var ex = await Assert.ThrowsAsync<DomainValidationException>(() =>
            _sut.ResetPasswordAsync(new ResetPasswordInfo { Token = "nao-existe", NewPassword = NewPassword }));

        // Assert
        Assert.Equal(AuthService.INVALID_RESET_LINK, ex.Message);
    }

    [Fact]
    public async Task ResetPasswordAsync_ShouldSetPasswordMarkTokenUsedAndClearLockout_WhenTokenIsValid()
    {
        // Arrange
        var user = ArrangeUser(failedLoginCount: 4, lockoutUntil: _clock.NowUnspecified.AddMinutes(10));
        var token = ArrangeResetToken("valid-token", expiresAt: _clock.NowUnspecified.AddMinutes(30));

        // Act
        await _sut.ResetPasswordAsync(new ResetPasswordInfo { Token = "valid-token", NewPassword = NewPassword });

        // Assert
        Assert.Equal("HASH:" + NewPassword, user.PasswordHash);
        Assert.Equal(0, user.FailedLoginCount);
        Assert.Null(user.LockoutUntil);
        Assert.Equal(_clock.NowUnspecified, token.UsedAt);
        _resetTokenRepositoryMock.Verify(r => r.UpdateAsync(token), Times.Once);
        _userRepositoryMock.Verify(r => r.UpdateAsync(user), Times.Once);

        // The same link cannot be used twice
        var reuse = await Assert.ThrowsAsync<DomainValidationException>(() =>
            _sut.ResetPasswordAsync(new ResetPasswordInfo { Token = "valid-token", NewPassword = "OutraSenha789" }));
        Assert.Equal(AuthService.INVALID_RESET_LINK, reuse.Message);

        // And the organizer can log in right away with the new password
        var login = await Login(NewPassword);
        Assert.Equal(IssuedJwt, login.Token);
    }
}
