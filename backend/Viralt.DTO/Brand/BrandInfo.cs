using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Viralt.DTO.Access;
using Viralt.DTO.Domain;

namespace Viralt.DTO.Brand;

/// <summary>
/// Brand of the organizer as returned by <c>api/Brand</c> (feature 014, contracts/api-brands.md). The
/// owner is never part of the contract (always <c>User.GetUserId()</c>); <c>primary_color</c> and
/// <c>custom_domain</c> are out of scope and not exposed.
/// </summary>
public class BrandInfo
{
    [JsonPropertyName("brandId")]
    public long BrandId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    /// <summary>Generated from the name, unique per organizer; no public use in this feature.</summary>
    [JsonPropertyName("slug")]
    public string Slug { get; set; }

    /// <summary>Stored key (<c>campaigns/{userId}/{guid}.{ext}</c>) or null.</summary>
    [JsonPropertyName("logoImage")]
    public string LogoImage { get; set; }

    /// <summary>Public URL of <see cref="LogoImage"/>, or null.</summary>
    [JsonPropertyName("logoImageUrl")]
    public string LogoImageUrl { get; set; }

    [JsonPropertyName("websiteUrl")]
    public string WebsiteUrl { get; set; }

    [JsonPropertyName("contactEmail")]
    public string ContactEmail { get; set; }

    /// <summary>Shows <see cref="ContactEmail"/> on the public page.</summary>
    [JsonPropertyName("showContactEmail")]
    public bool ShowContactEmail { get; set; }

    [JsonPropertyName("profiles")]
    public IList<BrandProfileInfo> Profiles { get; set; } = new List<BrandProfileInfo>();

    /// <summary>Campaigns of the brand (any status).</summary>
    [JsonPropertyName("campaignCount")]
    public int CampaignCount { get; set; }

    [JsonPropertyName("createdAt")]
    public DateTime CreatedAt { get; set; }

    [JsonPropertyName("updatedAt")]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>Owner of the brand (feature 016): the user itself or the owner of a team it belongs to.</summary>
    [JsonPropertyName("owner")]
    public OwnerInfo Owner { get; set; }

    /// <summary>Role of the current user on the brand (feature 016).</summary>
    [JsonPropertyName("access")]
    public AccessInfo Access { get; set; }
}

/// <summary>
/// Social profile (one per <see cref="BrandNetwork"/>) or extra link (<see cref="BrandNetwork.Link"/>,
/// up to 10, <see cref="Label"/> required) of a brand.
/// </summary>
public class BrandProfileInfo
{
    /// <summary><see cref="BrandNetwork"/> as integer (1–27, 99 = extra link).</summary>
    [JsonPropertyName("network")]
    public int Network { get; set; }

    [JsonPropertyName("url")]
    public string Url { get; set; }

    /// <summary>Required for extra links (99), 1–80 characters; null for the networks.</summary>
    [JsonPropertyName("label")]
    public string Label { get; set; }
}

/// <summary>
/// Input of <c>POST api/Brand/insert</c> and <c>POST api/Brand/update</c> (<see cref="BrandId"/> only
/// on update). <see cref="Profiles"/> is the complete list: it replaces the stored one.
/// </summary>
public class BrandSaveInfo
{
    [JsonPropertyName("brandId")]
    public long BrandId { get; set; }

    [JsonPropertyName("name")]
    public string Name { get; set; }

    /// <summary>Key returned by <c>POST api/image/campaign</c>; empty clears the logo.</summary>
    [JsonPropertyName("logoImage")]
    public string LogoImage { get; set; }

    [JsonPropertyName("websiteUrl")]
    public string WebsiteUrl { get; set; }

    [JsonPropertyName("contactEmail")]
    public string ContactEmail { get; set; }

    [JsonPropertyName("showContactEmail")]
    public bool ShowContactEmail { get; set; }

    [JsonPropertyName("profiles")]
    public IList<BrandProfileInfo> Profiles { get; set; } = new List<BrandProfileInfo>();
}

/// <summary>Answer of <c>GET api/Brand/list</c>: brands of the organizer plus the limit usage.</summary>
public class BrandListResult : StatusResult
{
    [JsonPropertyName("brands")]
    public IList<BrandInfo> Brands { get; set; } = new List<BrandInfo>();

    /// <summary>Brands the organizer owns (team brands listed in <see cref="Brands"/> do not count).</summary>
    [JsonPropertyName("count")]
    public int Count { get; set; }

    /// <summary>Brand limit of the plan of the account (feature 017; <c>null</c> = unlimited).</summary>
    [JsonPropertyName("max")]
    public int? Max { get; set; }
}

/// <summary>Answer of <c>get</c>, <c>insert</c> and <c>update</c>.</summary>
public class BrandResult : StatusResult
{
    [JsonPropertyName("brand")]
    public BrandInfo Brand { get; set; }
}

/// <summary>One network of the catalog (<c>GET api/Brand/networks</c>, research R2).</summary>
public class BrandNetworkInfo
{
    [JsonPropertyName("network")]
    public int Network { get; init; }

    [JsonPropertyName("name")]
    public string Name { get; init; }

    /// <summary>Accepted hosts (subdomains included); empty for <see cref="BrandNetwork.Link"/> (any host).</summary>
    [JsonPropertyName("domains")]
    public IReadOnlyList<string> Domains { get; init; } = Array.Empty<string>();

    /// <summary>Entry action types (<c>EntryActionType</c>) bound to the network.</summary>
    [JsonPropertyName("entryTypes")]
    public IReadOnlyList<int> EntryTypes { get; init; } = Array.Empty<int>();

    /// <summary>
    /// True when a content link of the network contains the profile (e.g. <c>x.com/{user}/status/…</c>),
    /// so it must start with the registered profile; false when only the host is checked.
    /// </summary>
    [JsonPropertyName("contentUrlHasProfile")]
    public bool ContentUrlHasProfile { get; init; }
}

/// <summary>Answer of <c>GET api/Brand/networks</c>.</summary>
public class BrandNetworksResult : StatusResult
{
    [JsonPropertyName("networks")]
    public IReadOnlyList<BrandNetworkInfo> Networks { get; set; } = Array.Empty<BrandNetworkInfo>();
}

/// <summary>Campaign that blocks a change of the brand (409 <c>BRAND_PROFILE_IN_USE</c>).</summary>
public class BrandCampaignRefInfo
{
    [JsonPropertyName("campaignId")]
    public long CampaignId { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; }
}

/// <summary>409 <c>BRAND_PROFILE_IN_USE</c>: <c>{ sucesso:false, mensagem, erros, code, campaigns }</c>.</summary>
public class BrandProfileInUseResult : CodedStatusResult
{
    [JsonPropertyName("campaigns")]
    public IList<BrandCampaignRefInfo> Campaigns { get; set; } = new List<BrandCampaignRefInfo>();
}

/// <summary>
/// 400 <c>BRAND_PROFILE_MISSING</c>: <c>{ sucesso:false, mensagem, erros, code, network }</c>. The entry
/// uses the brand profile, but the brand has no profile for <see cref="Network"/> (null = the brand has
/// no website, VisitPage).
/// </summary>
public class BrandProfileMissingResult : CodedStatusResult
{
    [JsonPropertyName("network")]
    public int? Network { get; set; }
}
