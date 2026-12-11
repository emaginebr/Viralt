namespace Viralt.DTO.Brand;

/// <summary>
/// Network of a brand profile, persisted as integer in <c>brand_profiles.network</c> (feature 014,
/// research R2). Values are fixed and never reused. <see cref="Link"/> is an extra link with a label
/// (app store, review page…), up to 10 per brand.
/// </summary>
public enum BrandNetwork
{
    Instagram = 1,
    Facebook = 2,
    X = 3,
    TikTok = 4,
    YouTube = 5,
    LinkedIn = 6,
    Threads = 7,
    Pinterest = 8,
    Twitch = 9,
    Telegram = 10,
    Discord = 11,
    Spotify = 12,
    SoundCloud = 13,
    Bluesky = 14,
    Kick = 15,
    Reddit = 16,
    Snapchat = 17,
    Tumblr = 18,
    Medium = 19,
    Substack = 20,
    Patreon = 21,
    Vimeo = 22,
    Bandcamp = 23,
    Steam = 24,
    Etsy = 25,
    Ebay = 26,
    Goodreads = 27,
    /// <summary>Extra link with label (research R4); no uniqueness, up to 10 per brand.</summary>
    Link = 99
}
