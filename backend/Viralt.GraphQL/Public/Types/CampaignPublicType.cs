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

        // Always projected: logoImageUrl/topImageUrl/bgImageUrl (CampaignImageExtension) resolve
        // from these columns even when the raw fields are not selected.
        descriptor.Field(c => c.LogoImage).IsProjected(true);
        descriptor.Field(c => c.TopImage).IsProjected(true);
        descriptor.Field(c => c.BgImage).IsProjected(true);
    }
}
