using Microsoft.Extensions.Logging;
using Viralt.Domain.Interfaces.Services;
using Viralt.Domain.Models;
using Viralt.Infra.Interfaces.AppServices;
using Viralt.Infra.Interfaces.Repository;

namespace Viralt.Domain.Services;

/// <summary>
/// Deletes replaced or removed campaign/prize images after the save (research R7). A key still
/// referenced by another campaign or prize (e.g. a duplicated campaign) is kept; legacy
/// <c>http(s)</c> links are never deleted. Storage failures never reach the user.
/// </summary>
public class CampaignImageCleanupService : ICampaignImageCleanupService
{
    private readonly IImageAppService _imageAppService;
    private readonly ICampaignRepository<Campaign> _campaignRepository;
    private readonly ILogger<CampaignImageCleanupService> _logger;

    public CampaignImageCleanupService(
        IImageAppService imageAppService,
        ICampaignRepository<Campaign> campaignRepository,
        ILogger<CampaignImageCleanupService> logger)
    {
        _imageAppService = imageAppService;
        _campaignRepository = campaignRepository;
        _logger = logger;
    }

    public void DeleteUnreferenced(IEnumerable<string> previousValues)
    {
        if (previousValues == null)
            return;

        foreach (var key in previousValues.Where(CampaignImageRules.IsPlatformKey).Distinct(StringComparer.Ordinal))
        {
            try
            {
                if (_campaignRepository.IsImageReferenced(key))
                    continue;

                _imageAppService.DeleteAsync(key).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Image cleanup: could not delete {Key}; the file stays orphaned in the bucket", key);
            }
        }
    }
}
