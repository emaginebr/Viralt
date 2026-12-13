namespace Viralt.Infra.Interfaces.Repository;

/// <summary>
/// Brands of the organizers (<c>brands</c>, feature 014). Reads that return a brand load its profiles
/// (<c>brand_profiles</c>).
/// </summary>
public interface IBrandRepository<TModel> where TModel : class
{
    /// <summary>Brand by id whatever the owner (with profiles), or null.</summary>
    TModel GetById(long brandId);

    /// <summary>Brand of <paramref name="userId"/> (with profiles); null when missing or of another owner.</summary>
    TModel GetByIdAndUser(long brandId, long userId);

    /// <summary>Brands of the organizer ordered by name (with profiles).</summary>
    IEnumerable<TModel> ListByUser(long userId);

    /// <summary>Brands of the organizer (they count towards the brand limit of the plan of the owner).</summary>
    int CountByUser(long userId);

    /// <summary>Campaigns of the brand, any status.</summary>
    int CountCampaigns(long brandId);

    /// <summary>Campaigns per brand of the organizer in one grouped query (brands without campaigns are absent).</summary>
    IReadOnlyDictionary<long, int> CountCampaignsByUser(long userId);

    /// <summary>True when the organizer has another brand (≠ <paramref name="exceptBrandId"/>) with <paramref name="slug"/>.</summary>
    bool SlugExists(long userId, string slug, long? exceptBrandId = null);

    /// <summary>
    /// Entries of the campaigns of the brand that point somewhere (<c>use_brand_profile</c> or a
    /// <c>target_url</c>), used to protect the profiles in use (409 <c>BRAND_PROFILE_IN_USE</c>).
    /// </summary>
    IReadOnlyList<(long CampaignId, string CampaignTitle, int EntryType, bool UseBrandProfile, string TargetUrl)> ListEntryTargets(long brandId);

    /// <summary>Inserts the brand and its profiles in a single save.</summary>
    TModel Insert(TModel model);

    /// <summary>Updates the brand columns (profiles are replaced by <see cref="IBrandProfileRepository{TModel}"/>).</summary>
    TModel Update(TModel model);

    /// <summary>Deletes the brand and its profiles.</summary>
    void Delete(long brandId);
}
