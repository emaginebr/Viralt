using Viralt.DTO.Brand;

namespace Viralt.Domain.Exceptions;

/// <summary>
/// 409 <c>BRAND_PROFILE_IN_USE</c> (feature 014, research R7): a brand change removes a profile, extra
/// link or website still used by entries; <see cref="Campaigns"/> lists the campaigns of those entries.
/// </summary>
public class BrandProfileInUseException : ConflictException
{
    public IReadOnlyList<BrandCampaignRefInfo> Campaigns { get; }

    public BrandProfileInUseException(string message, IEnumerable<BrandCampaignRefInfo> campaigns)
        : base(message, BrandCodes.BRAND_PROFILE_IN_USE)
    {
        Campaigns = (campaigns ?? Enumerable.Empty<BrandCampaignRefInfo>()).ToList();
    }
}
