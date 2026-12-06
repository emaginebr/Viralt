namespace Viralt.Infra.Interfaces.Repository;

public interface ICampaignRepository<TModel> where TModel : class
{
    TModel GetById(long campaignId);
    TModel GetBySlug(string slug);
    IEnumerable<TModel> ListCampaigns(int take);
    IEnumerable<TModel> ListByUser(long userId);
    TModel Insert(TModel model);
    TModel Update(TModel model);
    void Delete(long campaignId);

    /// <summary>
    /// True when the stored image value is still used by any campaign (logo, cover or background)
    /// or any prize, of any organizer. Guards the deletion of shared keys (e.g. duplicated campaigns).
    /// </summary>
    bool IsImageReferenced(string imageKey);
}
