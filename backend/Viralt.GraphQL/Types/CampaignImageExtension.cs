using HotChocolate;
using HotChocolate.Types;
using Viralt.Domain.Models;
using Viralt.Infra.Interfaces.AppServices;

namespace Viralt.GraphQL.Types;

/// <summary>
/// Computed image URLs of a campaign (feature 007, research R3), resolved from the stored key or
/// legacy link by <see cref="IImageAppService.GetImageUrl"/>; empty → null. The schema is shared by
/// the Admin and Public queries, so this single extension serves both. The raw columns (and
/// <c>brandId</c> for the logo) are always projected (<see cref="Public.Types.CampaignPublicType"/>), so
/// these fields work under <c>[UseProjection]</c> even when the raw field is not selected.
/// </summary>
[ExtendObjectType(typeof(Campaign))]
public class CampaignImageExtension
{
    /// <summary>
    /// Feature 015 (research R7): always the logo of the campaign brand (current); null when the
    /// campaign has no brand or the brand has no logo. The legacy campaign logo is never used.
    /// </summary>
    public async Task<string?> GetLogoImageUrlAsync([Parent] Campaign campaign, [Service] IImageAppService images,
        BrandByIdDataLoader brands, CancellationToken cancellationToken)
    {
        if (campaign.BrandId is not long brandId)
            return null;
        var brand = await brands.LoadAsync(brandId, cancellationToken);
        return string.IsNullOrWhiteSpace(brand?.LogoImage) ? null : ImageUrl.Resolve(images, brand.LogoImage);
    }

    public string? GetTopImageUrl([Parent] Campaign campaign, [Service] IImageAppService images)
        => ImageUrl.Resolve(images, campaign.TopImage);

    public string? GetBgImageUrl([Parent] Campaign campaign, [Service] IImageAppService images)
        => ImageUrl.Resolve(images, campaign.BgImage);
}

/// <summary>Computed image URL of a prize (feature 007, research R3); empty → null.</summary>
[ExtendObjectType(typeof(Prize))]
public class PrizeImageExtension
{
    public string? GetImageUrl([Parent] Prize prize, [Service] IImageAppService images)
        => ImageUrl.Resolve(images, prize.Image);
}

internal static class ImageUrl
{
    public static string? Resolve(IImageAppService images, string? value)
    {
        var url = images.GetImageUrl(value ?? string.Empty);
        return string.IsNullOrEmpty(url) ? null : url;
    }
}
