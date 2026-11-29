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
    }

    /// <summary>Response of <c>GET api/auth/me</c>.</summary>
    public class UserProfileInfo : UserInfo
    {
        [JsonPropertyName("createdAt")]
        public DateTime CreatedAt { get; set; }
    }
}
