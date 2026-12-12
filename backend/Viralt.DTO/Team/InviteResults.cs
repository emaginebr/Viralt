using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Viralt.DTO.Team;

/// <summary>Answer of <c>POST api/Team/invite-email</c>.</summary>
public class InviteResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("mensagem")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string Mensagem { get; set; }

    [JsonPropertyName("invite")]
    public TeamInviteInfo Invite { get; set; }

    /// <summary>False when the invite was created but the e-mail could not be sent now.</summary>
    [JsonPropertyName("emailSent")]
    public bool EmailSent { get; set; }
}

/// <summary>
/// Answer of <c>POST api/Team/invite-link</c>. <see cref="Url"/> carries the token and exists only in
/// this answer (only its SHA-256 is stored); to recover it, revoke and create another link.
/// </summary>
public class InviteLinkResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("invite")]
    public TeamInviteInfo Invite { get; set; }

    [JsonPropertyName("url")]
    public string Url { get; set; }
}

/// <summary>Answer of the anonymous <c>GET api/TeamInvite/{token}</c>.</summary>
public class InvitePreviewInfo
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("ownerName")]
    public string OwnerName { get; set; }

    /// <summary><c>email</c> or <c>link</c>.</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; }

    /// <summary>Masked address (<c>a***@exemplo.com</c>), e-mail invites only.</summary>
    [JsonPropertyName("emailHint")]
    public string EmailHint { get; set; }

    /// <summary><c>pending</c>, <c>expired</c>, <c>revoked</c> or <c>accepted</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; set; }
}

/// <summary>Answer of <c>POST api/TeamInvite/accept</c>.</summary>
public class AcceptInviteResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("ownerUserId")]
    public long OwnerUserId { get; set; }

    [JsonPropertyName("ownerName")]
    public string OwnerName { get; set; }
}

/// <summary>E-mail invite addressed to the logged user, still pending (<c>GET api/TeamInvite/pending</c>).</summary>
public class PendingInviteInfo
{
    [JsonPropertyName("inviteId")]
    public long InviteId { get; set; }

    [JsonPropertyName("ownerUserId")]
    public long OwnerUserId { get; set; }

    [JsonPropertyName("ownerName")]
    public string OwnerName { get; set; }

    [JsonPropertyName("expiresAt")]
    public DateTime ExpiresAt { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }
}

/// <summary>Answer of <c>GET api/TeamInvite/pending</c>.</summary>
public class PendingInviteListResult
{
    [JsonPropertyName("sucesso")]
    public bool Sucesso { get; set; } = true;

    [JsonPropertyName("invites")]
    public IList<PendingInviteInfo> Invites { get; set; } = new List<PendingInviteInfo>();
}
