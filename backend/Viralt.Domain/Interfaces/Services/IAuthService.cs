using Viralt.DTO.Auth;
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
}
