using HotChocolate;

namespace Viralt.GraphQL.Public.Types;

/// <summary>
/// Public data of the brand of a campaign (feature 014, contracts/graphql-public.md): only name, logo,
/// website, contact e-mail (when the brand shows it) and profiles. The owner, slug, custom domain,
/// color, dates and campaigns of the brand are never part of the schema. <see cref="BrandId"/> is the
/// same value as <c>Campaign.brandId</c> (already public).
/// </summary>
[GraphQLName("BrandPublic")]
public class BrandPublicInfo
{
    public long BrandId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? LogoImageUrl { get; set; }

    public string? WebsiteUrl { get; set; }

    /// <summary>Only when the brand chose to show it (<c>show_contact_email</c>); null otherwise.</summary>
    public string? ContactEmail { get; set; }

    public IReadOnlyList<BrandProfilePublicInfo> Profiles { get; set; } = Array.Empty<BrandProfilePublicInfo>();
}

/// <summary>Profile (network 1–27) or extra link (99, with label) of a brand.</summary>
[GraphQLName("BrandProfilePublic")]
public class BrandProfilePublicInfo
{
    public int Network { get; set; }

    public string Url { get; set; } = string.Empty;

    public string? Label { get; set; }
}
