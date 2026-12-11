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
        // Feature 016: createdByUserId comes from CampaignAccessExtension (null unless the user reads the
        // campaign); the raw column would expose it to anyone.
        descriptor.Ignore(c => c.CreatedByUserId);
        // Always projected: owner/access/createdByUserId (CampaignAccessExtension) load by id.
        descriptor.Field(c => c.CampaignId).IsProjected(true);
        // Feature 014 (research R8): the raw navigation would expose the owner, slug, custom domain and
        // contact e-mail of the brand; "brand" comes from CampaignBrandExtension (public fields only).
        descriptor.Ignore(c => c.Brand);
        // Always projected: brand and logoImageUrl (the brand logo) resolve from it.
        descriptor.Field(c => c.BrandId).IsProjected(true);

        // Feature 015 (research R7): the legacy campaign logo is discarded; the field stays in the
        // schema for compatibility and is always null (logoImageUrl is the brand logo).
        descriptor.Field(c => c.LogoImage)
            .Deprecated("Always null: the logo comes from the brand (use logoImageUrl).")
            .Resolve(_ => (string?)null);

        // Always projected: topImageUrl/bgImageUrl (CampaignImageExtension) resolve from these
        // columns even when the raw fields are not selected.
        descriptor.Field(c => c.TopImage).IsProjected(true);
        descriptor.Field(c => c.BgImage).IsProjected(true);
    }
}
