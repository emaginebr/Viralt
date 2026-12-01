using HotChocolate.Types;
using Viralt.Domain.Models;

namespace Viralt.GraphQL.Types;

/// <summary>
/// Entry method as seen by the public page and the admin builder (contracts/entry-methods-api.md §3).
/// Internal fields and the navigation to participants' completions are not part of the schema;
/// <c>unlockAfterPoints</c> is exposed.
/// </summary>
public class CampaignEntryType : ObjectType<CampaignEntry>
{
    protected override void Configure(IObjectTypeDescriptor<CampaignEntry> descriptor)
    {
        descriptor.BindFieldsImplicitly();

        descriptor.Ignore(e => e.ExternalEntryId);
        descriptor.Ignore(e => e.ExternalProvider);
        descriptor.Ignore(e => e.EntryValue);
        descriptor.Ignore(e => e.ClientEntries);
        descriptor.Ignore(e => e.CampaignEntryOptions);

        descriptor.Field(e => e.UnlockAfterPoints).Type<NonNullType<IntType>>();
    }
}
