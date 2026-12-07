using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

public interface IReferralService
{
    /// <summary>Records the referral with 0 points (credit comes from the refer-a-friend entry, feature 009).</summary>
    ReferralInfo CreateReferral(long campaignId, long referrerClientId, long referredClientId);
    List<ReferralInfo> ListByCampaign(long campaignId);
    List<ReferralInfo> ListByReferrer(long clientId);
}
