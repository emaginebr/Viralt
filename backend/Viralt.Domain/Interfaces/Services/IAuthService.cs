using Viralt.DTO.Auth;
using Viralt.DTO.Email;
using Viralt.DTO.Users;

namespace Viralt.Domain.Interfaces.Services;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(RegisterInfo info);
    Task<AuthResult> LoginAsync(LoginInfo info);
    Task<UserProfileInfo> GetMeAsync(long userId);
    Task<UserInfo> UpdateProfileAsync(long userId, UpdateProfileInfo info);
    Task ChangePasswordAsync(long userId, ChangePasswordInfo info);
    /// <summary>Always completes the same way, whether or not the e-mail exists.</summary>
    Task ForgotPasswordAsync(ForgotPasswordInfo info);
    Task ResetPasswordAsync(ResetPasswordInfo info);
    /// <summary>
    /// Feature 010: confirms the account e-mail with the code of the link (anonymous). Errors:
    /// <c>INVALID_CONFIRMATION_LINK</c>, <c>CONFIRMATION_LINK_EXPIRED</c>, <c>CONFIRMATION_LINK_USED</c>.
    /// </summary>
    Task<ConfirmEmailResult> ConfirmEmailAsync(string code);
    /// <summary>
    /// Feature 010: new confirmation link for the current organizer. Errors: <c>EMAIL_ALREADY_CONFIRMED</c>,
    /// <c>CONFIRMATION_RATE_LIMITED</c> (1/min, 5/h, with <c>retryAfterSeconds</c>), <c>SEND_FAILED</c>.
    /// </summary>
    Task<EmailSendResult> ResendConfirmationAsync(long userId);
    /// <summary>
    /// Feature 020 (E2E shortcut, <c>POST api/testing/confirm-email</c>): confirms the e-mail of the test
    /// organizer without the link. Idempotent. E-mail outside <c>Testing:EmailDomain</c> →
    /// <c>DomainValidationException(TEST_EMAIL_DOMAIN)</c>; no account → <c>NotFoundException(USER_NOT_FOUND)</c>.
    /// The stage/key checks are the caller's (controller).
    /// </summary>
    Task ConfirmEmailForTestingAsync(string email);
}
