using Viralt.Domain.Models;
using Viralt.Domain.Utils;
using Viralt.DTO.Brand;
using Viralt.DTO.Campaign;

namespace Viralt.Domain.Services;

/// <summary>
/// "Belongs to the brand" rules of feature 014 (research R2/R3/R4). URLs are compared normalized:
/// lower-case, host without <c>www.</c>/<c>m.</c>, no querystring/fragment and no trailing slash.
/// <list type="bullet">
/// <item>network whose content link contains the profile (X, TikTok, Reddit…): the link must start with
/// the registered profile (at a path boundary);</item>
/// <item>network whose content link does not (Instagram posts, Facebook, YouTube…): host of the network
/// and the brand must have a profile of that network;</item>
/// <item>Instagram follow / visit profile (2, 52): the URL must be the brand profile itself;</item>
/// <item>types without network (VisitPage, DownloadApp, LeaveReview…): host equal to (or subdomain of)
/// the brand website, or prefix of one of the brand extra links (99).</item>
/// </list>
/// </summary>
public static class BrandUrlRules
{
    private static readonly string[] HOST_PREFIXES = { "www.", "m.", "mobile." };

    /// <summary>
    /// Hosts that are the same network under another name (decision of feature 014): compared in the
    /// canonical form, so a profile on <c>twitter.com</c> accepts a post on <c>x.com</c> and vice versa.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, string> HOST_ALIASES = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["twitter.com"] = "x.com",
        ["threads.net"] = "threads.com"
    };

    /// <summary>
    /// <c>host/path</c> lower-case, host without <c>www.</c>/<c>m.</c>/<c>mobile.</c> and in its canonical
    /// name (<c>twitter.com</c> → <c>x.com</c>, <c>threads.net</c> → <c>threads.com</c>), no query/fragment,
    /// no trailing slash (e.g. <c>https://WWW.Twitter.com/Marca/</c> → <c>x.com/marca</c>). Null when not
    /// an absolute http(s) URL.
    /// </summary>
    public static string Normalize(string url)
    {
        if (!TryParse(url, out var uri))
            return null;
        var path = uri.AbsolutePath.TrimEnd('/').ToLowerInvariant();
        return NormalizeHost(uri.Host) + path;
    }

    /// <summary>Host lower-case without the <c>www.</c>/<c>m.</c>/<c>mobile.</c> prefix, canonical name; null when not an absolute http(s) URL.</summary>
    public static string HostOf(string url) => TryParse(url, out var uri) ? NormalizeHost(uri.Host) : null;

    /// <summary>
    /// True when <paramref name="url"/> is an absolute http(s) URL of <paramref name="network"/> (host equal
    /// to one of its domains or a subdomain). <see cref="BrandNetwork.Link"/> accepts any http(s) URL.
    /// </summary>
    public static bool IsUrlOfNetwork(string url, BrandNetwork network)
    {
        var host = HostOf(url);
        if (host == null)
            return false;
        if (network == BrandNetwork.Link)
            return true;

        var info = BrandNetworks.Get(network);
        return info != null && info.Domains.Any(domain => IsSameOrSubdomain(host, CanonicalHost(domain)));
    }

    /// <summary>
    /// True when <paramref name="url"/> belongs to <paramref name="brand"/> for an entry of
    /// <paramref name="entryType"/> (research R3). Types that take no URL (and blank URLs) → false.
    /// </summary>
    public static bool BelongsToBrand(int entryType, string url, Brand brand)
    {
        if (brand == null || Normalize(url) == null)
            return false;

        var type = (EntryActionType)entryType;
        var network = BrandNetworks.NetworkForEntryType(type);
        if (network.HasValue)
        {
            var profile = ProfileOf(brand, network.Value);
            if (profile == null || !IsUrlOfNetwork(url, network.Value))
                return false;

            if (BrandNetworks.ProfileOnlyTypes.Contains(type))
                return SameProfile(url, profile.Url, network.Value);

            return !BrandNetworks.Get(network.Value).ContentUrlHasProfile || StartsWithPath(url, profile.Url);
        }

        if (!BrandNetworks.NoNetworkTypes.Contains(type))
            return false;

        var websiteHost = HostOf(brand.WebsiteUrl);
        var host = HostOf(url);
        if (websiteHost != null && IsSameOrSubdomain(host, websiteHost))
            return true;

        return (brand.Profiles ?? Enumerable.Empty<BrandProfile>())
            .Where(p => p.Network == (int)BrandNetwork.Link)
            .Any(link => StartsWithPath(url, link.Url));
    }

    /// <summary>
    /// Target of an entry that uses the brand profile: the profile of the entry network, or the brand
    /// website for VisitPage (1). Null when the brand has none (→ <c>BRAND_PROFILE_MISSING</c>) or the
    /// type has neither.
    /// </summary>
    public static string ResolveProfileUrl(int entryType, Brand brand)
    {
        if (brand == null)
            return null;

        var network = BrandNetworks.NetworkForEntryType(entryType);
        if (network.HasValue)
            return ProfileOf(brand, network.Value)?.Url;

        return entryType == (int)EntryActionType.VisitPage && !string.IsNullOrWhiteSpace(brand.WebsiteUrl)
            ? brand.WebsiteUrl
            : null;
    }

    /// <summary>
    /// True when the entry type can point to the brand profile (<c>use_brand_profile</c>): types bound to a
    /// network whose target is a profile/page (not the Instagram post types 53–56, which need a post) and
    /// VisitPage (brand website).
    /// </summary>
    public static bool CanUseBrandProfile(int entryType)
    {
        if (entryType == (int)EntryActionType.VisitPage)
            return true;
        return BrandNetworks.NetworkForEntryType(entryType).HasValue && !EntryActionTypes.IsInstagramPost(entryType);
    }

    /// <summary>
    /// Target shown for an entry: the brand profile (<see cref="ResolveProfileUrl"/>) when it uses it,
    /// otherwise its own <paramref name="targetUrl"/>.
    /// </summary>
    public static string ResolveTargetUrl(int entryType, bool useBrandProfile, string targetUrl, Brand brand) =>
        useBrandProfile ? ResolveProfileUrl(entryType, brand) : targetUrl;

    /// <summary>Profile of <paramref name="network"/> (first one for the extra links), or null.</summary>
    public static BrandProfile ProfileOf(Brand brand, BrandNetwork network) =>
        brand?.Profiles?.FirstOrDefault(p => p.Network == (int)network);

    /// <summary>
    /// Stored form of a profile URL: Instagram as <c>https://www.instagram.com/{user}/</c>
    /// (<see cref="InstagramUrl.TryNormalizeProfile"/>), the others trimmed. Null when invalid.
    /// </summary>
    public static string NormalizeProfileUrl(BrandNetwork network, string url)
    {
        var value = url?.Trim();
        if (string.IsNullOrEmpty(value))
            return null;
        if (network == BrandNetwork.Instagram)
            return InstagramUrl.TryNormalizeProfile(value, out var profileUrl) ? profileUrl : null;
        return IsUrlOfNetwork(value, network) ? value : null;
    }

    private static bool SameProfile(string url, string profileUrl, BrandNetwork network)
    {
        if (network == BrandNetwork.Instagram
            && InstagramUrl.TryNormalizeProfile(url, out var a)
            && InstagramUrl.TryNormalizeProfile(profileUrl, out var b))
            return string.Equals(a, b, StringComparison.Ordinal);
        return string.Equals(Normalize(url), Normalize(profileUrl), StringComparison.Ordinal);
    }

    /// <summary><paramref name="url"/> equal to <paramref name="prefixUrl"/> or below it (next char is <c>/</c>).</summary>
    private static bool StartsWithPath(string url, string prefixUrl)
    {
        var value = Normalize(url);
        var prefix = Normalize(prefixUrl);
        if (value == null || prefix == null)
            return false;
        return value == prefix || value.StartsWith(prefix + "/", StringComparison.Ordinal);
    }

    private static bool IsSameOrSubdomain(string host, string domain) =>
        host != null && domain != null
        && (host == domain || host.EndsWith("." + domain, StringComparison.Ordinal));

    private static string NormalizeHost(string host)
    {
        var value = host.ToLowerInvariant().TrimEnd('.');
        foreach (var prefix in HOST_PREFIXES)
        {
            if (value.StartsWith(prefix, StringComparison.Ordinal) && value.Length > prefix.Length)
            {
                value = value[prefix.Length..];
                break;
            }
        }
        return CanonicalHost(value);
    }

    /// <summary>Canonical name of an aliased host (<see cref="HOST_ALIASES"/>), subdomains kept.</summary>
    private static string CanonicalHost(string host)
    {
        foreach (var (alias, canonical) in HOST_ALIASES)
        {
            if (host == alias)
                return canonical;
            if (host.EndsWith("." + alias, StringComparison.Ordinal))
                return host[..^alias.Length] + canonical;
        }
        return host;
    }

    private static bool TryParse(string url, out Uri uri)
    {
        uri = null;
        var value = url?.Trim();
        if (string.IsNullOrEmpty(value) || !Uri.TryCreate(value, UriKind.Absolute, out var parsed))
            return false;
        if ((parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) || string.IsNullOrEmpty(parsed.Host))
            return false;
        uri = parsed;
        return true;
    }
}
