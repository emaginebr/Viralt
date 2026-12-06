namespace Viralt.Domain.Interfaces.Services;

/// <summary>
/// Best-effort removal of campaign/prize images that are no longer used (feature 007, research R7).
/// </summary>
public interface ICampaignImageCleanupService
{
    /// <summary>
    /// Deletes from storage each value that is a platform key (<see cref="Services.CampaignImageRules.IsPlatformKey"/>)
    /// and is no longer referenced by any campaign or prize. Legacy links and empty values are
    /// ignored. Must be called after the change was saved; failures are only logged.
    /// </summary>
    void DeleteUnreferenced(IEnumerable<string> previousValues);
}
