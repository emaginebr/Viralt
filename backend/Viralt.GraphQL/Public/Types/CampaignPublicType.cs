using HotChocolate.Data;
using HotChocolate.Types;
using Viralt.Domain.Models;

namespace Viralt.GraphQL.Public.Types;

public class CampaignPublicType : ObjectType<Campaign>
{
    protected override void Configure(IObjectTypeDescriptor<Campaign> descriptor)
    {
        descriptor.Ignore(c => c.Password);
        descriptor.Ignore(c => c.GeoCountries);
        descriptor.Ignore(c => c.WelcomeEmailBody);
        descriptor.Ignore(c => c.WelcomeEmailSubject);
        descriptor.Ignore(c => c.UserId);
        // Feature 014 (research R8): the raw navigation would expose the owner, slug, custom domain and
        // contact e-mail of the brand; "brand" comes from CampaignBrandExtension (public fields only).
        descriptor.Ignore(c => c.Brand);
        // Always projected: brand and logoImageUrl (brand logo fallback) resolve from it.
        descriptor.Field(c => c.BrandId).IsProjected(true);

        // Always projected: logoImageUrl/topImageUrl/bgImageUrl (CampaignImageExtension) resolve
        // from these columns even when the raw fields are not selected.
        descriptor.Field(c => c.LogoImage).IsProjected(true);
        descriptor.Field(c => c.TopImage).IsProjected(true);
        descriptor.Field(c => c.BgImage).IsProjected(true);
    }
}
