namespace Viralt.Infra.Interfaces.Repository;

public interface IReferralRepository<TModel> where TModel : class
{
    TModel GetById(long referralId);
    IEnumerable<TModel> ListByCampaign(long campaignId);
    IEnumerable<TModel> ListByReferrer(long referrerClientId);
    /// <summary>
    /// Feature 010 (research R8): referral of <paramref name="referredClientId"/> not credited yet
    /// (<c>entry_id</c> null), or null. Used when the referred friend confirms the e-mail.
    /// </summary>
    TModel GetUncreditedByReferred(long referredClientId);
    /// <summary>Feature 018 (dashboard): number of referrals of the campaigns, in one count query.</summary>
    int CountByCampaigns(IReadOnlyCollection<long> campaignIds);
    TModel Insert(TModel model);
}
