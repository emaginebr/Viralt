namespace Viralt.DTO.Brand;

/// <summary>Machine-readable codes of the brand rules (feature 014, contracts/api-brands.md).</summary>
public static class BrandCodes
{
    /// <summary>400: a new campaign without <c>brandId</c>.</summary>
    public const string BRAND_REQUIRED = "BRAND_REQUIRED";

    /// <summary>404: brand missing or of another organizer.</summary>
    public const string BRAND_NOT_FOUND = "BRAND_NOT_FOUND";

    /// <summary>400: the organizer already has <c>Brands:MaxPerUser</c> brands.</summary>
    public const string BRAND_LIMIT_REACHED = "BRAND_LIMIT_REACHED";

    /// <summary>409: deleting a brand that still has campaigns.</summary>
    public const string BRAND_HAS_CAMPAIGNS = "BRAND_HAS_CAMPAIGNS";

    /// <summary>409: changing the brand of a campaign already published or with participants.</summary>
    public const string BRAND_CHANGE_NOT_ALLOWED = "BRAND_CHANGE_NOT_ALLOWED";

    /// <summary>400: entry that uses the brand profile, but the brand has no profile for the network.</summary>
    public const string BRAND_PROFILE_MISSING = "BRAND_PROFILE_MISSING";

    /// <summary>409: removing or changing a profile/link/website still used by entries (lists the campaigns).</summary>
    public const string BRAND_PROFILE_IN_USE = "BRAND_PROFILE_IN_USE";

    /// <summary>400: content link of an entry that does not belong to the brand (research R3).</summary>
    public const string URL_NOT_FROM_BRAND = "URL_NOT_FROM_BRAND";

    /// <summary>400: invalid profile (unknown network, URL out of the network domain, duplicate, link without label…).</summary>
    public const string INVALID_BRAND_PROFILE = "INVALID_BRAND_PROFILE";
}
