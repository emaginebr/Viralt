using System;
using System.Text.Json.Serialization;
using Viralt.DTO.Users;

namespace Viralt.DTO.Auth
{
    public class RegisterInfo
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        [JsonPropertyName("password")]
        public string Password { get; set; } = string.Empty;
    }

    public class LoginInfo
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        [JsonPropertyName("password")]
        public string Password { get; set; } = string.Empty;
    }

    public class AuthResult
    {
        [JsonPropertyName("token")]
        public string Token { get; set; } = string.Empty;

        /// <summary>UTC, equal to the token <c>exp</c> claim.</summary>
        [JsonPropertyName("expiresAt")]
        public DateTime ExpiresAt { get; set; }

        [JsonPropertyName("user")]
        public UserInfo User { get; set; } = new UserInfo();
    }

    public class UpdateProfileInfo
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
    }

    public class ChangePasswordInfo
    {
        [JsonPropertyName("currentPassword")]
        public string CurrentPassword { get; set; } = string.Empty;

        [JsonPropertyName("newPassword")]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ForgotPasswordInfo
    {
        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordInfo
    {
        [JsonPropertyName("token")]
        public string Token { get; set; } = string.Empty;

        [JsonPropertyName("newPassword")]
        public string NewPassword { get; set; } = string.Empty;
    }
}
