namespace Viralt.Infra.Interfaces.Repository;

/// <summary>Profiles and extra links of a brand (<c>brand_profiles</c>, feature 014).</summary>
public interface IBrandProfileRepository<TModel> where TModel : class
{
    /// <summary>Profiles of the brand ordered by network, then by id.</summary>
    IList<TModel> ListByBrand(long brandId);

    /// <summary>
    /// Replaces the profiles of the brand with <paramref name="profiles"/> in a single save: rows of
    /// the same network (and URL, for the extra links) are updated in place, the others are deleted
    /// or inserted.
    /// </summary>
    IList<TModel> ReplaceForBrand(long brandId, IEnumerable<TModel> profiles);
}
