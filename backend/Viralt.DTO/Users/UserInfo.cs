using System;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Users
{
    /// <summary>Public view of an organizer. Never carries the password hash.</summary>
    public class UserInfo
    {
        [JsonPropertyName("userId")]
        public long UserId { get; set; }

        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        /// <summary>
        /// Feature 010: the account e-mail was confirmed through the link. Nothing is blocked while
        /// false; the panel only shows a notice with "resend".
        /// </summary>
        [JsonPropertyName("emailConfirmed")]
        public bool EmailConfirmed { get; set; }
    }

    /// <summary>Response of <c>GET api/auth/me</c>.</summary>
    public class UserProfileInfo : UserInfo
    {
        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
}
