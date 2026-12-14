namespace Viralt.Infra.Interfaces.Repository;

public interface IClientRepository<TModel> where TModel : class
{
    TModel GetById(long clientId);
    TModel GetByToken(string token);
    TModel GetByEmail(long campaignId, string email);
    /// <summary>Finds a participant by its public referral code, restricted to the given campaign.</summary>
    TModel GetByReferralToken(long campaignId, string referralToken);
    bool ExistsReferralToken(long campaignId, string referralToken);
    IEnumerable<TModel> ListClients(long campaignId);
    /// <summary>
    /// Loyalty bonus (feature 009, research R10): number of distinct campaigns of the organizer
    /// <paramref name="ownerUserId"/>, other than <paramref name="excludeCampaignId"/>, with a
    /// participant whose e-mail matches <paramref name="email"/> (trimmed, case-insensitive).
    /// A blank e-mail counts 0.
    /// </summary>
    int CountOtherCampaignsByEmail(long ownerUserId, string email, long excludeCampaignId);
    /// <summary>
    /// Feature 015 (performance): registration dates (<c>created_at</c>, UTC) of the participants of
    /// <paramref name="campaignId"/> that are not disqualified. Single-column projection, no tracking.
    /// </summary>
    IList<DateTime> ListCreatedAtByCampaign(long campaignId);
    /// <summary>
    /// Feature 018 (dashboard): per campaign, number of participants and sum of their points
    /// (<c>total_entries</c>), disqualified excluded, grouped in the database. Campaigns without
    /// participants are not returned.
    /// </summary>
    IList<(long CampaignId, int Participants, long Points)> SummarizeByCampaigns(IReadOnlyCollection<long> campaignIds);
    /// <summary>
    /// Feature 018 (dashboard): registration date (<c>created_at</c>, UTC) of the participants of the
    /// campaigns that are not disqualified and registered at or after <paramref name="sinceUtc"/>.
    /// Two-column projection, no tracking.
    /// </summary>
    IList<(long CampaignId, DateTime CreatedAt)> ListCreatedAtByCampaigns(IReadOnlyCollection<long> campaignIds, DateTime sinceUtc);
    TModel Insert(TModel model);
    TModel Update(TModel model);
    void Delete(long clientId);
}
