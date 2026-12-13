using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Team;

/// <summary>Answer of <c>GET api/Team</c>: the team of the current user (owner view).</summary>
public class TeamInfo
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("members")]
    public IList<TeamMemberInfo> Members { get; set; } = new List<TeamMemberInfo>();

    /// <summary>Invites still pending (or expired but not revoked).</summary>
    [JsonPropertyName("invites")]
    public IList<TeamInviteInfo> Invites { get; set; } = new List<TeamInviteInfo>();

    /// <summary>Brands of the owner (columns of the permission grid).</summary>
    [JsonPropertyName("brands")]
    public IList<TeamBrandInfo> Brands { get; set; } = new List<TeamBrandInfo>();

    /// <summary>Feature 017: <c>null</c> = unlimited (paid plans); the free plan has no team (<see cref="TeamIncluded"/>).</summary>
    [JsonPropertyName("maxMembers")]
    public int? MaxMembers { get; set; }

    /// <summary>Feature 017: the effective plan of the owner includes a team (invites allowed, members active).</summary>
    [JsonPropertyName("teamIncluded")]
    public bool TeamIncluded { get; set; }

    /// <summary>Current number of members.</summary>
    [JsonPropertyName("count")]
    public int Count { get; set; }
}

/// <summary>Member of the team as seen by the owner.</summary>
public class TeamMemberInfo
{
    [JsonPropertyName("userId")]
    public long UserId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("email")]
    public string Email { get; set; }

    [JsonPropertyName("joinedAt")]
    public DateTime JoinedAt { get; set; }

    /// <summary>Brands of the owner the member can write.</summary>
    [JsonPropertyName("writeBrandIds")]
    public IList<long> WriteBrandIds { get; set; } = new List<long>();
}

/// <summary>Invite of the team (never the token value nor its hash).</summary>
public class TeamInviteInfo
{
    [JsonPropertyName("inviteId")]
    public long InviteId { get; set; }

    /// <summary><c>email</c> or <c>link</c>.</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    /// <summary>Invited address (e-mail invites only).</summary>
    [JsonPropertyName("email")]
    public string Email { get; set; }

    /// <summary>First 12 characters of the token, for display.</summary>
    [JsonPropertyName("tokenPrefix")]
    public string TokenPrefix { get; set; }

    /// <summary><c>pending</c>, <c>expired</c>, <c>revoked</c> or <c>accepted</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("expiresAt")]
    public DateTime ExpiresAt { get; set; }

    /// <summary>Link only; null = unlimited.</summary>
    [JsonPropertyName("maxUses")]
    public int? MaxUses { get; set; }

    [JsonPropertyName("useCount")]
    public int UseCount { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }
}

/// <summary>Brand of the owner listed by <c>GET api/Team</c>.</summary>
public class TeamBrandInfo
{
    [JsonPropertyName("brandId")]
    public long BrandId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("logoImageUrl")]
    public string LogoImageUrl { get; set; }
}

/// <summary>Answer of <c>PUT api/Team/member/{memberUserId}/permissions</c> (feature 016).</summary>
public class TeamMemberResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("member")]
    public TeamMemberInfo Member { get; set; }
}
