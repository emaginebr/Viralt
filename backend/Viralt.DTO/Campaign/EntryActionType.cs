using System.Collections.Generic;

namespace Viralt.DTO.Campaign;

/// <summary>
/// Catalog of entry actions ("métodos de pontuar"), persisted as integer in
/// <c>campaign_entries.entry_type</c>. Values are fixed and never reused (data-model §3);
/// only the types in <see cref="EntryActionTypes.Enabled"/> can be created or edited.
/// </summary>
public enum EntryActionType
{
    VisitPage = 1,
    InstagramFollow = 2,
    ReferAFriend = 3,
    NewsletterSubscription = 4,
    UploadFile = 5,
    CreateYourOwn = 6,
    BonusFormField = 7,
    SecretCode = 8,
    Facebook = 9,
    YouTube = 10,
    TikTok = 11,
    X = 12,
    Pinterest = 13,
    ShopifyPurchase = 14,
    WooCommercePurchase = 15,
    ManualPurchase = 16,
    Threads = 17,
    Twitch = 18,
    LinkedIn = 19,
    Telegram = 20,
    BlogComment = 21,
    CryptoWallet = 22,
    Discord = 23,
    DownloadApp = 24,
    LeaveReview = 25,
    Bluesky = 26,
    Kick = 27,
    Reddit = 28,
    Spotify = 29,
    SoundCloud = 30,
    Tumblr = 31,
    Medium = 32,
    Etsy = 33,
    Eventbrite = 34,
    Rss = 35,
    Patreon = 36,
    Steam = 37,
    Snapchat = 38,
    Ebay = 39,
    Podcast = 40,
    Bandcamp = 41,
    Substack = 42,
    Crowdfunding = 43,
    ProductHunt = 44,
    Vimeo = 45,
    Survey = 46,
    LoyaltyBonus = 47,
    Goodreads = 48,
    AddToCalendar = 49
}

/// <summary>Entry action types that can be configured and completed in this release.</summary>
public static class EntryActionTypes
{
    /// <summary>Default icon of <see cref="EntryActionType.VisitPage"/> when none is informed.</summary>
    public const string VISIT_PAGE_ICON = "visit-page";

    public static readonly IReadOnlySet<EntryActionType> Enabled = new HashSet<EntryActionType>
    {
        EntryActionType.VisitPage
    };

    public static bool IsEnabled(int entryType) => Enabled.Contains((EntryActionType)entryType);
}
