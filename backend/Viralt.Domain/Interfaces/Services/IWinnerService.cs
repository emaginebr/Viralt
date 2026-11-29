using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>All operations are scoped to the campaigns of <c>userId</c> (claim <c>sub</c>).</summary>
public interface IWinnerService
{
    IEnumerable<WinnerInfo> DrawWinners(long campaignId, int winnerCount, int selectionMethod, long userId);
    IEnumerable<WinnerInfo> ListByCampaign(long campaignId, long userId);
    void NotifyWinner(long winnerId, long userId);
    NotifyAllResult NotifyAll(long campaignId, long userId);
}
