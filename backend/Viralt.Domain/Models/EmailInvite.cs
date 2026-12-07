namespace Viralt.Domain.Models;

/// <summary>
/// Friend invited by e-mail (table <c>email_invites</c>, feature 010, research R9). One invite per
/// e-mail per campaign (unique <c>(campaign_id, email)</c>).
/// </summary>
public class EmailInvite
{
    public long InviteId { get; set; }
    public long CampaignId { get; set; }
    /// <summary>Participant who sent the invite.</summary>
    public long ClientId { get; set; }
    /// <summary>Invite-by-e-mail entry (51) that credited the points.</summary>
    public long? EntryId { get; set; }
    /// <summary>Trimmed, lower-case e-mail of the friend. Never exposed in full outside the owner's data.</summary>
    public string Email { get; set; }
    public DateTime CreatedAt { get; set; }
    /// <summary>Participant created when this e-mail registered in the campaign.</summary>
    public long? RegisteredClientId { get; set; }

    public virtual Campaign Campaign { get; set; }
    public virtual Client Client { get; set; }
}
