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
    /// or any prize or brand logo (feature 014), of any organizer. Guards the deletion of shared keys (e.g. duplicated campaigns).
    /// </summary>
    bool IsImageReferenced(string imageKey);

    /// <summary>True when the campaign has at least one participant (feature 014: the brand is then fixed).</summary>
    bool HasParticipants(long campaignId);

    /// <summary>Ids of the campaigns of the organizer that have at least one participant (one query).</summary>
    IReadOnlySet<long> ListIdsWithParticipants(long userId);

    /// <summary>Campaigns owned by <paramref name="userId"/> (<c>campaigns.user_id</c>, any status; feature 017 plan limit).</summary>
    int CountByUser(long userId);

    /// <summary>
    /// Feature 018 (dashboard): id, title, slug, status and view count of every campaign whose
    /// <c>user_id</c> is in <paramref name="ownerIds"/>, in a single projected query.
    /// </summary>
    IList<(long CampaignId, string Title, string Slug, int Status, long ViewCount)> ListSummariesByOwners(IReadOnlyCollection<long> ownerIds);
}
