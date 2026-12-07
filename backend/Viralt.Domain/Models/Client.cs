namespace Viralt.Domain.Models;

public class Client
{
    public long ClientId { get; set; }
    public long CampaignId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Token { get; set; }
    public string Name { get; set; }
    public string Email { get; set; }
    public string Phone { get; set; }
    public DateTime? Birthday { get; set; }
    public int? Status { get; set; }
    public string ReferralToken { get; set; }
    public long? ReferredByClientId { get; set; }
    public string IpAddress { get; set; }
    public string CountryCode { get; set; }
    public string UserAgent { get; set; }
    public int TotalEntries { get; set; }
    public bool EmailVerified { get; set; }
    /// <summary>Feature 010: UTC date of the e-mail confirmation (valid for the whole campaign).</summary>
    public DateTime? EmailVerifiedAt { get; set; }
    /// <summary>Feature 010: language of the participant's e-mails (<c>pt</c>, <c>en</c>, <c>es</c>); null = campaign language.</summary>
    public string Language { get; set; }
    public bool IsWinner { get; set; }
    public bool IsDisqualified { get; set; }

    public virtual Campaign Campaign { get; set; }

    /// <summary>Trimmed, lower-case e-mail (null/blank becomes empty), used to store and compare.</summary>
    public static string NormalizeEmail(string email) => (email ?? string.Empty).Trim().ToLowerInvariant();
    public virtual ICollection<ClientEntry> ClientEntries { get; set; } = new List<ClientEntry>();
    public virtual ICollection<ClientReward> ClientRewards { get; set; } = new List<ClientReward>();
}
