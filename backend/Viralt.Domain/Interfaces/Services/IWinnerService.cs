using Viralt.DTO.Campaign;

namespace Viralt.Domain.Interfaces.Services;

/// <summary>All operations are scoped to the campaigns of <c>userId</c> (claim <c>sub</c>).</summary>
public interface IWinnerService
{
    IEnumerable<WinnerInfo> DrawWinners(long campaignId, int winnerCount, int selectionMethod, long userId);
    IEnumerable<WinnerInfo> ListByCampaign(long campaignId, long userId);
    /// <summary>Sends <c>winner-notification</c>; a provider failure propagates and the winner stays not notified.</summary>
    Task NotifyWinnerAsync(long winnerId, long userId);
    /// <summary>Notifies every pending winner; failures are summarized per winner.</summary>
    Task<NotifyAllResult> NotifyAllAsync(long campaignId, long userId);
}
