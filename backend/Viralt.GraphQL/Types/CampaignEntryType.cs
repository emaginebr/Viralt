using HotChocolate;
using HotChocolate.Types;
using Viralt.Domain.Models;
using Viralt.Domain.Services;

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

        // Feature 014 (research R3): an entry that uses the brand profile has no target_url of its own;
        // targetUrl is resolved from the current profile (or website) of the campaign brand.
        descriptor.Field(e => e.UseBrandProfile).Type<NonNullType<BooleanType>>().IsProjected(true);
        descriptor.Field(e => e.EntryType).IsProjected(true);
        descriptor.Field(e => e.CampaignId).IsProjected(true);
        descriptor.Field(e => e.TargetUrl)
            .Type<StringType>()
            .IsProjected(true)
            .ResolveWith<CampaignEntryTargetResolver>(r => r.GetTargetUrlAsync(default!, default!, default));
    }
}

/// <summary>Resolver of <c>CampaignEntry.targetUrl</c> (feature 014).</summary>
public class CampaignEntryTargetResolver
{
    public async Task<string?> GetTargetUrlAsync([Parent] CampaignEntry entry, BrandByCampaignDataLoader brands,
        CancellationToken cancellationToken)
    {
        if (!entry.UseBrandProfile)
            return entry.TargetUrl;
        var brand = await brands.LoadAsync(entry.CampaignId, cancellationToken);
        return BrandUrlRules.ResolveProfileUrl(entry.EntryType, brand);
    }
}
