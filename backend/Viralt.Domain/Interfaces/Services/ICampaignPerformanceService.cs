using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Performance of a campaign for its owner (feature 015, <c>GET api/Campaign/performance/{campaignId}</c>).
/// </summary>
public interface ICampaignPerformanceService
{
    /// <summary>
    /// New participants per day (campaign time zone) and return of every entry method; null when the
    /// campaign does not exist or belongs to another organizer.
    /// </summary>
    CampaignPerformanceInfo Get(long campaignId, long userId);
}
