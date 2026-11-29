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
    TModel Insert(TModel model);
    TModel Update(TModel model);
    void Delete(long clientId);
}
