using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Auth;
using Viralt.DTO.Campaign;
using Viralt.DTO.Email;
using Viralt.DTO.Settings;
using Viralt.DTO.Testing;
using Viralt.DTO.Users;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Organizer authentication (skill dotnet-auth): register, login with per-account lockout, profile,
/// password change and single-use password reset by e-mail. Feature 010: e-mail confirmation of the
/// account (welcome e-mail with the link, resend limited to 1/min and 5/h, new confirmation when the
/// e-mail changes, nothing blocked while unconfirmed) and the "password changed" notice. Every e-mail
/// goes through <see cref="IEmailNotificationService"/> and never makes the main action fail.
/// </summary>
public class AuthService : IAuthService
{
    public const string INVALID_CREDENTIALS = "E-mail ou senha inválidos";
    public const string EMAIL_IN_USE = "E-mail já cadastrado";
    public const string INVALID_RESET_LINK = "Link inválido ou expirado";
    public const string WRONG_CURRENT_PASSWORD = "Senha atual incorreta";
    public const string INVALID_DATA = "Dados inválidos";
    public const string FORGOT_PASSWORD_MESSAGE =
        "Se o e-mail estiver cadastrado, você receberá um link para redefinir a senha.";
    public const string RESET_PASSWORD_PATH = EmailNotificationService.RESET_PASSWORD_PATH;
    public const string MSG_EMAIL_CONFIRMED = "E-mail confirmado";
    public const string MSG_EMAIL_ALREADY_CONFIRMED = "Seu e-mail já está confirmado";
    public const string MSG_CONFIRMATION_SENT = "Enviamos um novo link de confirmação para o seu e-mail";
    public const string MSG_CONFIRMATION_RATE_LIMITED = "Aguarde antes de pedir um novo link de confirmação";
    public const string MSG_CONFIRMATION_SEND_FAILED = "Não foi possível enviar o e-mail agora. Tente novamente em alguns minutos";
    public const string MSG_INVALID_CONFIRMATION_LINK = "Link de confirmação inválido";
    public const string MSG_CONFIRMATION_LINK_EXPIRED = "O link de confirmação venceu";
    public const string MSG_CONFIRMATION_LINK_USED = "Este link de confirmação já foi usado";
    public const string MSG_TEST_EMAIL_DOMAIN = "O e-mail não pertence ao domínio de teste";
    public const string MSG_USER_NOT_FOUND = "Conta não encontrada";

    public const int NAME_MIN_LENGTH = 2;
    public const int NAME_MAX_LENGTH = 120;
    public const int EMAIL_MAX_LENGTH = 180;
    public const int PASSWORD_MIN_LENGTH = 8;
    public const int PASSWORD_MAX_LENGTH = 128;
    private const int RESET_TOKEN_BYTES = 32;

    private static string _dummyPasswordHash;

    private readonly IUserRepository<User> _userRepository;
    private readonly IPasswordResetTokenRepository<PasswordResetToken> _resetTokenRepository;
    private readonly IPasswordHashAppService _passwordHash;
    private readonly ITokenService _tokenService;
    private readonly IEmailNotificationService _notificationService;
    private readonly IEmailConfirmationService _confirmationService;
    private readonly ILogger<AuthService> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly IMemoryCache _memoryCache;
    private readonly TestingSettings _testingSettings;

    /// <param name="memoryCache">Resend limits (singleton in DI). When omitted (unit tests), each instance gets its own.</param>
    public AuthService(
        IUserRepository<User> userRepository,
        IPasswordResetTokenRepository<PasswordResetToken> resetTokenRepository,
        IPasswordHashAppService passwordHash,
        ITokenService tokenService,
        IEmailNotificationService notificationService,
        IEmailConfirmationService confirmationService,
        ILogger<AuthService> logger,
        TimeProvider timeProvider = null,
        IMemoryCache memoryCache = null,
        IOptions<TestingSettings> testingSettings = null)
    {
        _userRepository = userRepository;
        _resetTokenRepository = resetTokenRepository;
        _passwordHash = passwordHash;
        _tokenService = tokenService;
        _notificationService = notificationService;
        _confirmationService = confirmationService;
        _logger = logger ?? NullLogger<AuthService>.Instance;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _memoryCache = memoryCache ?? new MemoryCache(new MemoryCacheOptions());
        _testingSettings = testingSettings?.Value ?? new TestingSettings();
    }

    public async Task<AuthResult> RegisterAsync(RegisterInfo info)
    {
        if (info == null)
            throw new DomainValidationException(INVALID_DATA);

        var errors = new List<string>();
        ValidateName(info.Name, errors);
        ValidateEmail(info.Email, errors);
        ValidatePassword(info.Password, errors);
        if (errors.Count > 0)
            throw new DomainValidationException(INVALID_DATA, errors);

        var email = User.NormalizeEmail(info.Email);
        if (await _userRepository.ExistsEmailAsync(email))
            throw new ConflictException(EMAIL_IN_USE);

        var now = Now();
        var user = new User
        {
            Name = info.Name.Trim(),
            Email = email,
            PasswordHash = _passwordHash.Hash(info.Password),
            IsActive = true,
            FailedLoginCount = 0,
            CreatedAt = now,
            UpdatedAt = now,
            LastLoginAt = now,
            EmailConfirmedAt = null
        };
        var saved = await _userRepository.InsertAsync(user);

        // One welcome e-mail with the confirmation link (FR-003); never fails the registration.
        EmailSendLimiter.TryAcquire(_memoryCache, EmailSendLimiter.AccountKey(saved.UserId),
            EmailSendLimiter.ACCOUNT_LIMITS, _timeProvider.GetUtcNow(), out _);
        await SendAccountConfirmationSafeAsync(saved, welcome: true);

        return BuildResult(saved);
    }

    public async Task<AuthResult> LoginAsync(LoginInfo info)
    {
        if (info == null || string.IsNullOrWhiteSpace(info.Email) || string.IsNullOrEmpty(info.Password))
            throw new UnauthorizedException(INVALID_CREDENTIALS);

        var user = await _userRepository.GetByEmailAsync(User.NormalizeEmail(info.Email));
        if (user == null)
        {
            // Same cost as a real check, so response time does not reveal whether the e-mail exists.
            _passwordHash.Verify(GetDummyPasswordHash(), info.Password);
            throw new UnauthorizedException(INVALID_CREDENTIALS);
        }

        var now = Now();
        // Always pay the hash cost before answering, so the response time does not reveal whether
        // the account is inactive or locked (FR-010). Those accounts get the same generic answer.
        var (valid, needsRehash) = _passwordHash.Verify(user.PasswordHash, info.Password);
        if (!user.IsActive || user.IsLockedOut(now))
            throw new UnauthorizedException(INVALID_CREDENTIALS);

        if (!valid)
        {
            user.RegisterFailedLogin(now);
            await _userRepository.UpdateAsync(user);
            throw new UnauthorizedException(INVALID_CREDENTIALS);
        }

        if (needsRehash)
            user.PasswordHash = _passwordHash.Hash(info.Password);
        user.RegisterSuccessfulLogin(now);
        await _userRepository.UpdateAsync(user);

        return BuildResult(user);
    }

    public async Task<UserProfileInfo> GetMeAsync(long userId)
    {
        var user = await GetActiveUserAsync(userId);
        return new UserProfileInfo
        {
            UserId = user.UserId,
            Name = user.Name,
            Email = user.Email,
            EmailConfirmed = user.EmailConfirmed,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<UserInfo> UpdateProfileAsync(long userId, UpdateProfileInfo info)
    {
        if (info == null)
            throw new DomainValidationException(INVALID_DATA);

        var errors = new List<string>();
        ValidateName(info.Name, errors);
        ValidateEmail(info.Email, errors);
        if (errors.Count > 0)
            throw new DomainValidationException(INVALID_DATA, errors);

        var user = await GetActiveUserAsync(userId);
        var email = User.NormalizeEmail(info.Email);
        if (email != user.Email && await _userRepository.ExistsEmailAsync(email, user.UserId))
            throw new ConflictException(EMAIL_IN_USE);

        // A new e-mail must be confirmed again (FR-005); the old tokens no longer match it.
        var emailChanged = email != user.Email;
        user.Name = info.Name.Trim();
        user.Email = email;
        if (emailChanged)
            user.EmailConfirmedAt = null;
        user.UpdatedAt = Now();
        var saved = await _userRepository.UpdateAsync(user);
        if (emailChanged)
            EmailConfirmedCache.Invalidate(_memoryCache, user.UserId);

        if (emailChanged)
        {
            EmailSendLimiter.TryAcquire(_memoryCache, EmailSendLimiter.AccountKey(saved.UserId),
                EmailSendLimiter.ACCOUNT_LIMITS, _timeProvider.GetUtcNow(), out _);
            await SendAccountConfirmationSafeAsync(saved, welcome: false);
        }
        return ToInfo(saved);
    }

    public async Task ChangePasswordAsync(long userId, ChangePasswordInfo info)
    {
        if (info == null)
            throw new DomainValidationException(INVALID_DATA);

        var user = await GetActiveUserAsync(userId);

        var (valid, _) = _passwordHash.Verify(user.PasswordHash, info.CurrentPassword ?? string.Empty);
        if (!valid)
            throw new DomainValidationException(WRONG_CURRENT_PASSWORD);

        var errors = new List<string>();
        ValidatePassword(info.NewPassword, errors);
        if (errors.Count > 0)
            throw new DomainValidationException(INVALID_DATA, errors);

        var now = Now();
        user.PasswordHash = _passwordHash.Hash(info.NewPassword);
        user.UpdatedAt = now;
        await _userRepository.UpdateAsync(user);

        // Security notice (FR-007), without the password nor any direct access link.
        await _notificationService.SendPasswordChangedAsync(user, now);
    }

    public async Task ForgotPasswordAsync(ForgotPasswordInfo info)
    {
        if (info == null || string.IsNullOrWhiteSpace(info.Email))
            return;

        var user = await _userRepository.GetByEmailAsync(User.NormalizeEmail(info.Email));
        if (user == null || !user.IsActive)
            return;

        var now = Now();
        foreach (var active in await _resetTokenRepository.ListActiveByUserAsync(user.UserId, now))
        {
            active.MarkUsed(now);
            await _resetTokenRepository.UpdateAsync(active);
        }

        var token = GenerateResetToken();
        await _resetTokenRepository.InsertAsync(new PasswordResetToken
        {
            UserId = user.UserId,
            TokenHash = HashResetToken(token),
            CreatedAt = now,
            ExpiresAt = now.Add(PasswordResetToken.VALIDITY)
        });

        // The answer to the caller must not change (do not reveal whether the e-mail exists): a
        // failure is logged by the notification service (never the token) and ignored here.
        await _notificationService.SendPasswordResetAsync(user, token);
    }

    public async Task ResetPasswordAsync(ResetPasswordInfo info)
    {
        if (info == null || string.IsNullOrWhiteSpace(info.Token))
            throw new DomainValidationException(INVALID_RESET_LINK);

        var now = Now();
        var resetToken = await _resetTokenRepository.GetByTokenHashAsync(HashResetToken(info.Token.Trim()));
        if (resetToken == null || !resetToken.IsActive(now))
            throw new DomainValidationException(INVALID_RESET_LINK);

        var user = await _userRepository.GetByIdAsync(resetToken.UserId);
        if (user == null || !user.IsActive)
            throw new DomainValidationException(INVALID_RESET_LINK);

        var errors = new List<string>();
        ValidatePassword(info.NewPassword, errors);
        if (errors.Count > 0)
            throw new DomainValidationException(INVALID_DATA, errors);

        resetToken.MarkUsed(now);
        await _resetTokenRepository.UpdateAsync(resetToken);

        user.PasswordHash = _passwordHash.Hash(info.NewPassword);
        user.ClearLockout(now);
        await _userRepository.UpdateAsync(user);

        await _notificationService.SendPasswordChangedAsync(user, now);
    }

    public async Task<ConfirmEmailResult> ConfirmEmailAsync(string code)
    {
        var lookup = await _confirmationService.ConsumeAsync(EmailConfirmationPurpose.Account, code);
        switch (lookup.Status)
        {
            case EmailConfirmationStatus.Used:
                return ConfirmEmailResult.Fail(EntryCompletionCodes.CONFIRMATION_LINK_USED, MSG_CONFIRMATION_LINK_USED);
            case EmailConfirmationStatus.Expired:
                return ConfirmEmailResult.Fail(EntryCompletionCodes.CONFIRMATION_LINK_EXPIRED, MSG_CONFIRMATION_LINK_EXPIRED);
            case EmailConfirmationStatus.Invalid:
                return ConfirmEmailResult.Fail(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, MSG_INVALID_CONFIRMATION_LINK);
        }

        var user = lookup.Token.UserId is long userId ? await _userRepository.GetByIdAsync(userId) : null;
        // A link sent to a previous e-mail of the account does not confirm the current one.
        if (user == null || !user.IsActive || user.Email != lookup.Token.Email)
            return ConfirmEmailResult.Fail(EntryCompletionCodes.INVALID_CONFIRMATION_LINK, MSG_INVALID_CONFIRMATION_LINK);

        if (!user.EmailConfirmed)
        {
            var now = Now();
            user.EmailConfirmedAt = now;
            user.UpdatedAt = now;
            await _userRepository.UpdateAsync(user);
        }
        // Feature 016: the API filter / admin GraphQL release the account at once.
        EmailConfirmedCache.Invalidate(_memoryCache, user.UserId);
        return new ConfirmEmailResult { Sucesso = true, Mensagem = MSG_EMAIL_CONFIRMED };
    }

    public async Task ConfirmEmailForTestingAsync(string email)
    {
        var normalized = User.NormalizeEmail(email);
        if (!_testingSettings.IsTestEmail(normalized))
            throw new DomainValidationException(MSG_TEST_EMAIL_DOMAIN, new[] { MSG_TEST_EMAIL_DOMAIN }, TestingCodes.TEST_EMAIL_DOMAIN);

        var user = await _userRepository.GetByEmailAsync(normalized);
        if (user == null)
            throw new NotFoundException(MSG_USER_NOT_FOUND, TestingCodes.USER_NOT_FOUND);

        if (!user.EmailConfirmed)
        {
            var now = Now();
            user.EmailConfirmedAt = now;
            user.UpdatedAt = now;
            await _userRepository.UpdateAsync(user);
        }
        // Same as the link confirmation: the API filter / admin GraphQL release the account at once.
        EmailConfirmedCache.Invalidate(_memoryCache, user.UserId);
        _logger.LogInformation("E-mail of test account {UserId} confirmed by the testing shortcut", user.UserId);
    }

    public async Task<EmailSendResult> ResendConfirmationAsync(long userId)
    {
        var user = await GetActiveUserAsync(userId);
        if (user.EmailConfirmed)
            return EmailSendResult.Fail(EntryCompletionCodes.EMAIL_ALREADY_CONFIRMED, MSG_EMAIL_ALREADY_CONFIRMED);

        if (!EmailSendLimiter.TryAcquire(_memoryCache, EmailSendLimiter.AccountKey(user.UserId),
                EmailSendLimiter.ACCOUNT_LIMITS, _timeProvider.GetUtcNow(), out var retryAfter))
            return EmailSendResult.Fail(EntryCompletionCodes.CONFIRMATION_RATE_LIMITED, MSG_CONFIRMATION_RATE_LIMITED, retryAfter);

        return await SendAccountConfirmationSafeAsync(user, welcome: false)
            ? EmailSendResult.Sent(MSG_CONFIRMATION_SENT)
            : EmailSendResult.Fail(EntryCompletionCodes.SEND_FAILED, MSG_CONFIRMATION_SEND_FAILED);
    }

    /// <summary>
    /// New confirmation token (the previous ones are invalidated) and <c>account-welcome</c> or
    /// <c>account-confirm-email</c>. Never throws: false when the token or the e-mail failed.
    /// </summary>
    private async Task<bool> SendAccountConfirmationSafeAsync(User user, bool welcome)
    {
        string code;
        try
        {
            code = await _confirmationService.CreateTokenAsync(EmailConfirmationPurpose.Account, user.UserId, user.Email);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Falha ao criar o link de confirmação de e-mail do usuário {UserId}", user.UserId);
            return false;
        }

        return welcome
            ? await _notificationService.SendAccountWelcomeAsync(user, code)
            : await _notificationService.SendAccountConfirmationAsync(user, code);
    }

    /// <summary>SHA-256 (lower-case hex, 64 chars) of the token sent by e-mail; only this is stored.</summary>
    public static string HashResetToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private static string GenerateResetToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(RESET_TOKEN_BYTES);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private async Task<User> GetActiveUserAsync(long userId)
    {
        var user = await _userRepository.GetByIdAsync(userId);
        if (user == null || !user.IsActive)
            throw new UnauthorizedException();
        return user;
    }

    private AuthResult BuildResult(User user)
    {
        var (token, expiresAt) = _tokenService.Generate(user.UserId, user.Email, user.Name);
        return new AuthResult { Token = token, ExpiresAt = expiresAt, User = ToInfo(user) };
    }

    private static UserInfo ToInfo(User user) => new()
    {
        UserId = user.UserId,
        Name = user.Name,
        Email = user.Email,
        EmailConfirmed = user.EmailConfirmed
    };

    private string GetDummyPasswordHash() =>
        _dummyPasswordHash ??= _passwordHash.Hash(Guid.NewGuid().ToString("N"));

    /// <summary>
    /// Current UTC time with <see cref="DateTimeKind.Unspecified"/>: the columns are
    /// <c>timestamp without time zone</c> and Npgsql rejects <see cref="DateTimeKind.Utc"/> there.
    /// </summary>
    private DateTime Now() => DbClock.UtcNow(_timeProvider);

    private static void ValidateName(string name, List<string> errors)
    {
        var length = (name ?? string.Empty).Trim().Length;
        if (length < NAME_MIN_LENGTH || length > NAME_MAX_LENGTH)
            errors.Add($"O nome deve ter entre {NAME_MIN_LENGTH} e {NAME_MAX_LENGTH} caracteres.");
    }

    private static void ValidateEmail(string email, List<string> errors)
    {
        var normalized = User.NormalizeEmail(email);
        if (!EmailValidator.IsValidEmail(normalized) || normalized.Length > EMAIL_MAX_LENGTH)
            errors.Add($"Informe um e-mail válido com até {EMAIL_MAX_LENGTH} caracteres.");
    }

    private static void ValidatePassword(string password, List<string> errors)
    {
        password ??= string.Empty;
        if (password.Length < PASSWORD_MIN_LENGTH || password.Length > PASSWORD_MAX_LENGTH ||
            !password.Any(char.IsLetter) || !password.Any(char.IsDigit))
            errors.Add($"A senha deve ter entre {PASSWORD_MIN_LENGTH} e {PASSWORD_MAX_LENGTH} caracteres, com pelo menos uma letra e um número.");
    }
}
