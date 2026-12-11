using System;
using System.Collections.Generic;
using System.Linq;
using Viralt.DTO.Campaign;

namespace Viralt.DTO.Brand;

/// <summary>
/// Single source of the network ↔ entry type ↔ domain mapping (feature 014, research R2/R3). Used by
/// the validation (<c>BrandValidator</c>, <c>BrandUrlRules</c>) and exposed to the frontend by
/// <c>GET api/Brand/networks</c>.
/// </summary>
public static class BrandNetworks
{
    /// <summary>Maximum extra links (<see cref="BrandNetwork.Link"/>) per brand (research R4).</summary>
    public const int MAX_LINKS = 10;

    /// <summary>Every network of the catalog, the extra link (<see cref="BrandNetwork.Link"/>) last.</summary>
    public static readonly IReadOnlyList<BrandNetworkInfo> All = new[]
    {
        Define(BrandNetwork.Instagram, "Instagram", new[] { "instagram.com" }, false,
            EntryActionType.InstagramFollow, EntryActionType.InstagramVisitProfile, EntryActionType.InstagramLike,
            EntryActionType.InstagramComment, EntryActionType.InstagramTagFriends, EntryActionType.InstagramShare,
            EntryActionType.InstagramPublishPost),
        Define(BrandNetwork.Facebook, "Facebook", new[] { "facebook.com", "fb.com" }, false, EntryActionType.Facebook),
        Define(BrandNetwork.X, "X", new[] { "x.com", "twitter.com" }, true, EntryActionType.X),
        Define(BrandNetwork.TikTok, "TikTok", new[] { "tiktok.com" }, true, EntryActionType.TikTok),
        Define(BrandNetwork.YouTube, "YouTube", new[] { "youtube.com", "youtu.be" }, false, EntryActionType.YouTube),
        Define(BrandNetwork.LinkedIn, "LinkedIn", new[] { "linkedin.com" }, false, EntryActionType.LinkedIn),
        Define(BrandNetwork.Threads, "Threads", new[] { "threads.net", "threads.com" }, true, EntryActionType.Threads),
        Define(BrandNetwork.Pinterest, "Pinterest", new[] { "pinterest.com", "pin.it" }, false, EntryActionType.Pinterest),
        Define(BrandNetwork.Twitch, "Twitch", new[] { "twitch.tv" }, true, EntryActionType.Twitch),
        Define(BrandNetwork.Telegram, "Telegram", new[] { "t.me", "telegram.me" }, true, EntryActionType.Telegram),
        Define(BrandNetwork.Discord, "Discord", new[] { "discord.gg", "discord.com" }, false, EntryActionType.Discord),
        Define(BrandNetwork.Spotify, "Spotify", new[] { "open.spotify.com" }, false, EntryActionType.Spotify),
        Define(BrandNetwork.SoundCloud, "SoundCloud", new[] { "soundcloud.com" }, true, EntryActionType.SoundCloud),
        Define(BrandNetwork.Bluesky, "Bluesky", new[] { "bsky.app" }, true, EntryActionType.Bluesky),
        Define(BrandNetwork.Kick, "Kick", new[] { "kick.com" }, true, EntryActionType.Kick),
        Define(BrandNetwork.Reddit, "Reddit", new[] { "reddit.com" }, true, EntryActionType.Reddit),
        Define(BrandNetwork.Snapchat, "Snapchat", new[] { "snapchat.com" }, true, EntryActionType.Snapchat),
        Define(BrandNetwork.Tumblr, "Tumblr", new[] { "tumblr.com" }, true, EntryActionType.Tumblr),
        Define(BrandNetwork.Medium, "Medium", new[] { "medium.com" }, true, EntryActionType.Medium),
        Define(BrandNetwork.Substack, "Substack", new[] { "substack.com" }, true, EntryActionType.Substack),
        Define(BrandNetwork.Patreon, "Patreon", new[] { "patreon.com" }, true, EntryActionType.Patreon),
        Define(BrandNetwork.Vimeo, "Vimeo", new[] { "vimeo.com" }, false, EntryActionType.Vimeo),
        Define(BrandNetwork.Bandcamp, "Bandcamp", new[] { "bandcamp.com" }, true, EntryActionType.Bandcamp),
        Define(BrandNetwork.Steam, "Steam", new[] { "steampowered.com", "steamcommunity.com" }, false, EntryActionType.Steam),
        Define(BrandNetwork.Etsy, "Etsy", new[] { "etsy.com" }, true, EntryActionType.Etsy),
        Define(BrandNetwork.Ebay, "eBay", new[] { "ebay.com" }, false, EntryActionType.Ebay),
        Define(BrandNetwork.Goodreads, "Goodreads", new[] { "goodreads.com" }, false, EntryActionType.Goodreads),
        // Extra link: any http(s) host, label required; serves the types without network (research R4).
        Define(BrandNetwork.Link, "Link", Array.Empty<string>(), true)
    };

    /// <summary>
    /// Types whose profile is the whole target (follow / visit the Instagram profile): with a URL, it must
    /// be the brand profile itself. They always use the brand profile (research R3).
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> ProfileOnlyTypes = new HashSet<EntryActionType>
    {
        EntryActionType.InstagramFollow,
        EntryActionType.InstagramVisitProfile
    };

    /// <summary>
    /// Link types without network (research R3): their URL must be on the brand website host (or a
    /// subdomain) or start with one of the brand extra links (<see cref="BrandNetwork.Link"/>).
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> NoNetworkTypes = new HashSet<EntryActionType>
    {
        EntryActionType.VisitPage,
        EntryActionType.CreateYourOwn,
        EntryActionType.BlogComment,
        EntryActionType.DownloadApp,
        EntryActionType.LeaveReview,
        EntryActionType.Eventbrite,
        EntryActionType.Rss,
        EntryActionType.Podcast,
        EntryActionType.Crowdfunding,
        EntryActionType.ProductHunt
    };

    private static readonly IReadOnlyDictionary<BrandNetwork, BrandNetworkInfo> BY_NETWORK =
        All.ToDictionary(n => (BrandNetwork)n.Network);

    private static readonly IReadOnlyDictionary<int, BrandNetwork> BY_ENTRY_TYPE =
        All.SelectMany(n => n.EntryTypes.Select(t => (Type: t, Network: (BrandNetwork)n.Network)))
            .ToDictionary(x => x.Type, x => x.Network);

    /// <summary>True for a value of <see cref="BrandNetwork"/> (1–27 or 99).</summary>
    public static bool IsKnown(int network) => BY_NETWORK.ContainsKey((BrandNetwork)network);

    /// <summary>Catalog entry of <paramref name="network"/>, or null when unknown.</summary>
    public static BrandNetworkInfo Get(BrandNetwork network) =>
        BY_NETWORK.TryGetValue(network, out var info) ? info : null;

    /// <summary>Network bound to the entry type (research R2), or null for types without network.</summary>
    public static BrandNetwork? NetworkForEntryType(EntryActionType entryType) =>
        BY_ENTRY_TYPE.TryGetValue((int)entryType, out var network) ? network : null;

    /// <inheritdoc cref="NetworkForEntryType(EntryActionType)"/>
    public static BrandNetwork? NetworkForEntryType(int entryType) => NetworkForEntryType((EntryActionType)entryType);

    /// <summary>Display name of the network (e.g. "TikTok"), or the number when unknown.</summary>
    public static string NameOf(int network) =>
        BY_NETWORK.TryGetValue((BrandNetwork)network, out var info) ? info.Name : network.ToString();

    private static BrandNetworkInfo Define(BrandNetwork network, string name, string[] domains, bool contentUrlHasProfile,
        params EntryActionType[] entryTypes) => new()
    {
        Network = (int)network,
        Name = name,
        Domains = domains,
        EntryTypes = entryTypes.Select(t => (int)t).ToArray(),
        ContentUrlHasProfile = contentUrlHasProfile
    };
}
