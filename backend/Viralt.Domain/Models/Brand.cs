namespace Viralt.Domain.Models;

/// <summary>
/// Identity of a company/product of an organizer and unit of the account limit (feature 014). Every
/// campaign belongs to one brand and takes logo, website, contact e-mail and profiles from it.
/// </summary>
public class Brand
{
    public const int NAME_MAX_LENGTH = 120;
    public const int URL_MAX_LENGTH = 500;
    public const int EMAIL_MAX_LENGTH = 260;

    public long BrandId { get; set; }
    public long UserId { get; set; }
    public string Name { get; set; }
    /// <summary>Generated from the name, unique per organizer (<c>ux_brands_user_slug</c>).</summary>
    public string Slug { get; set; }
    /// <summary>S3 key <c>campaigns/{userId}/{guid}.{ext}</c> (same rule as the campaign images).</summary>
    public string LogoImage { get; set; }
    /// <summary>Out of scope of feature 014 (not exposed).</summary>
    public string PrimaryColor { get; set; }
    /// <summary>Out of scope of feature 014 (not exposed).</summary>
    public string CustomDomain { get; set; }
    /// <summary>Absolute http(s) URL of the brand site.</summary>
    public string WebsiteUrl { get; set; }
    public string ContactEmail { get; set; }
    /// <summary>Shows <see cref="ContactEmail"/> on the public page.</summary>
    public bool ShowContactEmail { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public virtual ICollection<Campaign> Campaigns { get; set; } = new List<Campaign>();

    /// <summary>One profile per network plus up to 10 extra links (<c>network = 99</c>).</summary>
    public virtual ICollection<BrandProfile> Profiles { get; set; } = new List<BrandProfile>();
}
