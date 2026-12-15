using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Organizer operations receive the authenticated <c>userId</c> (claim <c>sub</c>) and answer
/// "not found" for campaigns of another organizer. <see cref="GetBySlug"/> and
/// <see cref="IncrementViewCount"/> serve the anonymous public pages.
/// </summary>
public interface ICampaignService
{
    CampaignInfo Insert(CampaignInfo campaign, long userId);
    CampaignInfo Update(CampaignInfo campaign, long userId);
    CampaignInfo GetById(long campaignId, long userId);
    CampaignInfo Duplicate(long campaignId, long userId);
    void Delete(long campaignId, long userId);
    /// <summary>
    /// Feature 020 (contracts/api-campaign-end.md): ends the campaign (status 3 Ended) with Write access;
    /// idempotent; archived (5) → <c>ConflictException(CAMPAIGN_ARCHIVED)</c>. End time, publication and
    /// winners are untouched.
    /// </summary>
    CampaignInfo End(long campaignId, long userId);
    List<CampaignInfo> ListByUser(long userId);
    CampaignInfo GetBySlug(string slug);
    void IncrementViewCount(long campaignId);
}
