using HotChocolate;
using HotChocolate.Types;
using Viralt.Domain.Models;
using Viralt.GraphQL.Public.Types;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.GraphQL.Types;

/// <summary>
/// <c>Campaign.brand</c> (feature 014, research R8): public data of the brand, always current (loaded
/// by <see cref="BrandByIdDataLoader"/>, never the raw navigation, which would expose the owner and
/// the private columns). Shared by the Admin and Public queries; null for legacy campaigns without brand.
/// </summary>
[ExtendObjectType(typeof(Campaign))]
public class CampaignBrandExtension
{
    [GraphQLName("brand")]
    public async Task<BrandPublicInfo?> GetBrandAsync(
        [Parent] Campaign campaign,
        BrandByIdDataLoader brands,
        [Service] IImageAppService images,
        CancellationToken cancellationToken)
    {
        if (campaign.BrandId is not long brandId)
            return null;
        var brand = await brands.LoadAsync(brandId, cancellationToken);
        return brand == null ? null : Map(brand, images);
    }

    internal static BrandPublicInfo Map(Brand brand, IImageAppService images) => new()
    {
        BrandId = brand.BrandId,
        Name = brand.Name,
        LogoImageUrl = ImageUrl.Resolve(images, brand.LogoImage),
        WebsiteUrl = brand.WebsiteUrl,
        ContactEmail = brand.ShowContactEmail ? brand.ContactEmail : null,
        Profiles = (brand.Profiles ?? Enumerable.Empty<BrandProfile>())
            .OrderBy(p => p.Network)
            .ThenBy(p => p.BrandProfileId)
            .Select(p => new BrandProfilePublicInfo { Network = p.Network, Url = p.Url, Label = p.Label })
            .ToList()
    };
}
