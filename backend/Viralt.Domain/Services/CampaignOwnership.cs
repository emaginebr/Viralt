using Viralt.Domain.Exceptions;
using Viralt.Domain.Models;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Owner isolation (research R4): a campaign that does not exist and a campaign of another
/// organizer produce the very same <see cref="NotFoundException"/>, so its existence is not revealed.
/// </summary>
public static class CampaignOwnership
{
    public const string CAMPAIGN_NOT_FOUND = "Campanha não encontrada";

    public static Campaign GetOwnedCampaign(this ICampaignRepository<Campaign> repository, long campaignId, long userId)
    {
        var campaign = repository.GetById(campaignId);
        if (campaign == null || campaign.UserId != userId)
            throw new NotFoundException(CAMPAIGN_NOT_FOUND);
        return campaign;
    }

    public static bool IsOwnedBy(this ICampaignRepository<Campaign> repository, long campaignId, long userId)
    {
        var campaign = repository.GetById(campaignId);
        return campaign != null && campaign.UserId == userId;
    }
}
