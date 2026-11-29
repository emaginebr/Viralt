using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Viralt.Domain.Exceptions;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Auth;
using Viralt.DTO.MailerSend;
using Viralt.DTO.Settings;
using Viralt.DTO.Users;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Organizer authentication (skill dotnet-auth): register, login with per-account lockout, profile,
/// password change and single-use password reset by e-mail.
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
    public const string RESET_PASSWORD_PATH = "/account/reset-password";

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
    private readonly IMailerSendAppService _mailerSendAppService;
    private readonly FrontendSetting _frontendSetting;
    private readonly ILogger<AuthService> _logger;
    private readonly TimeProvider _timeProvider;

    public AuthService(
        IUserRepository<User> userRepository,
        IPasswordResetTokenRepository<PasswordResetToken> resetTokenRepository,
        IPasswordHashAppService passwordHash,
        ITokenService tokenService,
        IMailerSendAppService mailerSendAppService,
        IOptions<FrontendSetting> frontendSetting,
        ILogger<AuthService> logger,
        TimeProvider timeProvider = null)
    {
        _userRepository = userRepository;
        _resetTokenRepository = resetTokenRepository;
        _passwordHash = passwordHash;
        _tokenService = tokenService;
        _mailerSendAppService = mailerSendAppService;
        _frontendSetting = frontendSetting?.Value ?? new FrontendSetting();
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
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
            LastLoginAt = now
        };
        var saved = await _userRepository.InsertAsync(user);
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

        user.Name = info.Name.Trim();
        user.Email = email;
        user.UpdatedAt = Now();
        var saved = await _userRepository.UpdateAsync(user);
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

        user.PasswordHash = _passwordHash.Hash(info.NewPassword);
        user.UpdatedAt = Now();
        await _userRepository.UpdateAsync(user);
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

        try
        {
            await _mailerSendAppService.SendMail(BuildResetMail(user, BuildResetLink(token)));
        }
        catch (Exception ex)
        {
            // The answer to the caller must not change (FR-010: do not reveal whether the e-mail
            // exists), so the failure is logged instead. The token is never logged.
            _logger?.LogError(ex, "Falha ao enviar o e-mail de redefinição de senha para o usuário {UserId}", user.UserId);
        }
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
    }

    /// <summary>SHA-256 (lower-case hex, 64 chars) of the token sent by e-mail; only this is stored.</summary>
    public static string HashResetToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    private static string GenerateResetToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(RESET_TOKEN_BYTES);
        return Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private string BuildResetLink(string token)
    {
        var baseUrl = (_frontendSetting.BaseUrl ?? string.Empty).Trim().TrimEnd('/');
        if (string.IsNullOrEmpty(baseUrl))
            throw new InvalidOperationException("Frontend__BaseUrl não configurado: não é possível montar o link de redefinição de senha.");
        return $"{baseUrl}{RESET_PASSWORD_PATH}?token={Uri.EscapeDataString(token)}";
    }

    private static MailerInfo BuildResetMail(User user, string link)
    {
        var encodedName = WebUtility.HtmlEncode(user.Name ?? string.Empty);
        var encodedLink = WebUtility.HtmlEncode(link);
        return new MailerInfo
        {
            From = null, // sender comes from MailerSend__FromEmail / MailerSend__FromName (Infra)
            To = new List<MailerRecipientInfo>
            {
                new MailerRecipientInfo { Email = user.Email, Name = user.Name ?? user.Email }
            },
            Subject = "Redefinição de senha do Viralt",
            Text = $"Olá, {user.Name}.\n\nPara criar uma nova senha, acesse o link abaixo. Ele vale por 1 hora e só pode ser usado uma vez.\n\n{link}\n\nSe você não pediu a redefinição, ignore este e-mail.",
            Html = $"<p>Olá, {encodedName}.</p>" +
                   "<p>Para criar uma nova senha, clique no link abaixo. Ele vale por 1 hora e só pode ser usado uma vez.</p>" +
                   $"<p><a href=\"{encodedLink}\">Redefinir minha senha</a></p>" +
                   "<p>Se você não pediu a redefinição, ignore este e-mail.</p>"
        };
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
        Email = user.Email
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
