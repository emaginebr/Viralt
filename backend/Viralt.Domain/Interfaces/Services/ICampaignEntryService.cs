using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Entry (action) definitions of a campaign, scoped to the campaigns of <c>userId</c>.</summary>
public interface ICampaignEntryService
{
    CampaignEntryDefinitionInfo Insert(CampaignEntryDefinitionInfo dto, long userId);
    CampaignEntryDefinitionInfo Update(CampaignEntryDefinitionInfo dto, long userId);
    void Reorder(IEnumerable<CampaignEntryReorderInfo> items, long userId);
    void Delete(long entryId, long userId);
    /// <summary>Definitions of an owned campaign, including the private <c>entryValue</c> (404 otherwise).</summary>
    List<CampaignEntryDefinitionInfo> ListByCampaign(long campaignId, long userId);
}
