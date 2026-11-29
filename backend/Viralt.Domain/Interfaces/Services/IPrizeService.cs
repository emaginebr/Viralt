using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>All operations are scoped to the campaigns of <c>userId</c> (claim <c>sub</c>).</summary>
public interface IPrizeService
{
    PrizeInfo GetById(long prizeId, long userId);
    IEnumerable<PrizeInfo> ListByCampaign(long campaignId, long userId);
    PrizeInfo Insert(PrizeInsertInfo dto, long userId);
    PrizeInfo Update(PrizeUpdateInfo dto, long userId);
    void Delete(long prizeId, long userId);
}
