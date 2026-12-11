using System.Text.Json.Serialization;

namespace Viralt.DTO.Access;

/// <summary>
/// Access of the current user to a brand/campaign (feature 016, research R9):
/// <c>canWrite = canViewPersonalData = role ∈ {owner, writer}</c>.
/// </summary>
public class AccessInfo
{
    /// <summary><see cref="AccessRoles"/>: <c>owner</c>, <c>writer</c> or <c>reader</c>.</summary>
    [JsonPropertyName("role")]
    public string Role { get; set; }

    [JsonPropertyName("canWrite")]
    public bool CanWrite { get; set; }

    [JsonPropertyName("canViewPersonalData")]
    public bool CanViewPersonalData { get; set; }
}

/// <summary>Owner of a brand/campaign shown to team members (feature 016).</summary>
public class OwnerInfo
{
    [JsonPropertyName("userId")]
    public long UserId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }
}
