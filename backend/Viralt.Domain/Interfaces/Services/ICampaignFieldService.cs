using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>Custom registration fields of a campaign, scoped to the campaigns of <c>userId</c>.</summary>
public interface ICampaignFieldService
{
    CampaignFieldInfo Insert(CampaignFieldInfo dto, long userId);
    CampaignFieldInfo Update(CampaignFieldInfo dto, long userId);
    void Delete(long fieldId, long userId);
}
