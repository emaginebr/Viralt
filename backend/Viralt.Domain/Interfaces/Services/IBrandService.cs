using Viralt.DTO.Brand;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Brands of the organizer (feature 014, contracts/api-brands.md). The owner always comes from the
/// authenticated user; a brand of another organizer answers as missing (404 <c>BRAND_NOT_FOUND</c>).
/// </summary>
public interface IBrandService
{
    /// <summary>Brands of <paramref name="userId"/> with campaign counts, plus <c>count</c>/<c>max</c> of the limit.</summary>
    BrandListResult List(long userId);

    /// <summary>Brand of the owner. Missing or of another owner → <c>NotFoundException</c>.</summary>
    BrandInfo Get(long brandId, long userId);

    /// <summary>
    /// Creates a brand. 403 <c>EMAIL_NOT_CONFIRMED</c> / <c>PLAN_LIMIT_REACHED</c> (feature 017);
    /// 400 validation / <c>INVALID_BRAND_PROFILE</c> / invalid logo.
    /// </summary>
    BrandInfo Insert(BrandSaveInfo dto, long userId);

    /// <summary>
    /// Saves every field and replaces the profiles. 404 for another owner; 409 <c>BRAND_PROFILE_IN_USE</c>
    /// when a profile, extra link or the website still used by entries would disappear.
    /// </summary>
    BrandInfo Update(BrandSaveInfo dto, long userId);

    /// <summary>Deletes a brand without campaigns (409 <c>BRAND_HAS_CAMPAIGNS</c> otherwise) and its logo.</summary>
    void Delete(long brandId, long userId);

    /// <summary>Catalog of networks (research R2).</summary>
    IReadOnlyList<BrandNetworkInfo> Networks();
}
