using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Team;

/// <summary>Body of <c>POST api/Team/invite-email</c>.</summary>
public class InviteEmailInput
{
    [JsonPropertyName("email")]
    public string Email { get; set; }
}

/// <summary>Body of <c>POST api/Team/invite-link</c>.</summary>
public class InviteLinkInput
{
    /// <summary>1–30 days (<c>Teams:LinkInviteMaxDays</c>); null = <c>Teams:EmailInviteDays</c> (7).</summary>
    [JsonPropertyName("expiresInDays")]
    public int? ExpiresInDays { get; set; }

    /// <summary>1–100 uses; null = unlimited.</summary>
    [JsonPropertyName("maxUses")]
    public int? MaxUses { get; set; }
}

/// <summary>Body of <c>PUT api/Team/member/{memberUserId}/permissions</c>: replaces the list.</summary>
public class SetPermissionsInput
{
    [JsonPropertyName("writeBrandIds")]
    public IList<long> WriteBrandIds { get; set; } = new List<long>();
}

/// <summary>Body of <c>POST api/TeamInvite/accept</c>.</summary>
public class AcceptInviteInput
{
    [JsonPropertyName("token")]
    public string Token { get; set; }
}
