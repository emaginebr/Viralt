using HotChocolate.Types;
using Viralt.Domain.Models;

namespace Viralt.GraphQL.Types;

/// <summary>
/// Entry method as seen by the public page and the admin builder (contracts/entry-methods-api.md §3).
/// Internal fields and the navigation to participants' completions are not part of the schema;
/// <c>unlockAfterPoints</c>, <c>eventStartAt</c> and <c>eventEndAt</c> (AddToCalendar) are exposed.
/// <c>entryValue</c> holds the private secret code (feature 008, research R5) and must never be
/// exposed: the organizer reads it through <c>GET api/CampaignEntry/list/{campaignId}</c>.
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
        descriptor.Field(e => e.EventStartAt).Type<DateTimeType>();
        descriptor.Field(e => e.EventEndAt).Type<DateTimeType>();
    }
}
