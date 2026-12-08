using HotChocolate.Types;
using Viralt.Domain.Models;

namespace Viralt.GraphQL.Types;

/// <summary>
/// Entry method as seen by the public page and the admin builder (contracts/entry-methods-api.md §3).
/// Internal fields and the navigation to participants' completions are not part of the schema;
/// <c>unlockAfterPoints</c>, <c>eventStartAt</c> and <c>eventEndAt</c> (AddToCalendar) are exposed.
/// <c>entryValue</c> holds the private secret code (feature 008, research R5) and must never be
/// exposed: the organizer reads it through <c>GET api/CampaignEntry/list/{campaignId}</c>.
/// Feature 009 adds <c>referralLimit</c>, <c>minPreviousCampaigns</c> and <c>surveyData</c> (the
/// survey definition as a JSON string, same shape as <c>survey</c> in the REST DTO).
/// Feature 011 (Instagram actions) exposes <c>minMentions</c> (tag friends, 55) and
/// <c>requireVerification</c> (always false for the Instagram actions, which are honor system); the
/// keyword/hashtags are the public <c>entryLabel</c>. <c>entryValue</c> stays hidden.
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
        descriptor.Field(e => e.ReferralLimit).Type<IntType>();
        descriptor.Field(e => e.MinPreviousCampaigns).Type<IntType>();
        descriptor.Field(e => e.SurveyData).Type<StringType>();
        descriptor.Field(e => e.MinMentions).Type<IntType>();
        descriptor.Field(e => e.RequireVerification).Type<NonNullType<BooleanType>>();
    }
}
