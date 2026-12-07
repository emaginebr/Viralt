namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Invites by e-mail (<c>email_invites</c>, feature 010, research R9).</summary>
public interface IEmailInviteRepository<TModel> where TModel : class
{
    /// <summary>True when <paramref name="email"/> (normalized) was already invited in the campaign, by anyone.</summary>
    bool ExistsByCampaignAndEmail(long campaignId, string email);
    /// <summary>Invites sent by the participant, most recent first.</summary>
    IEnumerable<TModel> ListByClient(long clientId);
    int CountByClient(long clientId);
    /// <summary>
    /// Inserts the invite plus an approved <c>client_entries</c> row of the invite's entry worth
    /// <paramref name="pointsToAdd"/> (completed at the invite's <c>created_at</c>) and adds the points to
    /// the inviter's <c>clients.total_entries</c>, in a single <c>SaveChanges</c>. Returns the id of the
    /// completion row, or null (nothing persisted) when the e-mail was invited meanwhile (unique
    /// <c>(campaign_id, email)</c>).
    /// </summary>
    long? InsertAndCredit(TModel invite, int pointsToAdd);
    /// <summary>
    /// Undoes <see cref="InsertAndCredit"/> after a send failure: removes the invite and the completion
    /// <paramref name="clientEntryId"/> and subtracts <paramref name="pointsToSubtract"/>, in a single <c>SaveChanges</c>.
    /// </summary>
    void RemoveAndDebit(TModel invite, long clientEntryId, int pointsToSubtract);
    /// <summary>Fills <c>registered_client_id</c> of the invite of <paramref name="email"/> in the campaign, if any.</summary>
    void MarkRegistered(long campaignId, string email, long registeredClientId);
}
