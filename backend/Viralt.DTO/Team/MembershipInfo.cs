using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Team;

/// <summary>Team the current user belongs to (as a member).</summary>
public class MembershipInfo
{
    [JsonPropertyName("ownerUserId")]
    public long OwnerUserId { get; set; }

    [JsonPropertyName("ownerName")]
    public string OwnerName { get; set; }

    [JsonPropertyName("joinedAt")]
    public DateTime JoinedAt { get; set; }

    /// <summary>Brands of that owner the current user can write.</summary>
    [JsonPropertyName("writeBrandIds")]
    public IList<long> WriteBrandIds { get; set; } = new List<long>();

    /// <summary>Feature 017: effective plan key of the owner.</summary>
    [JsonPropertyName("ownerPlan")]
    public string OwnerPlan { get; set; }

    /// <summary>
    /// Feature 017: the owner's plan has no team → the membership is kept but gives no access until the
    /// owner pays again.
    /// </summary>
    [JsonPropertyName("suspended")]
    public bool Suspended { get; set; }
}

/// <summary>Answer of <c>GET api/Team/memberships</c>.</summary>
public class MembershipListResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("teams")]
    public IList<MembershipInfo> Teams { get; set; } = new List<MembershipInfo>();
}
