namespace Viralt.Domain.Models;

/// <summary>
/// Social profile of a brand (one per network) or extra link with label (<c>network = 99</c>, up to
/// 10), table <c>brand_profiles</c> (feature 014, research R2/R4).
/// </summary>
public class BrandProfile
{
    public const int LABEL_MAX_LENGTH = 80;

    public long BrandProfileId { get; set; }
    public long BrandId { get; set; }
    /// <summary><c>BrandNetwork</c> as integer.</summary>
    public int Network { get; set; }
    public string Url { get; set; }
    /// <summary>Required for extra links (99); null for the networks.</summary>
    public string Label { get; set; }
    public DateTime CreatedAt { get; set; }
}
