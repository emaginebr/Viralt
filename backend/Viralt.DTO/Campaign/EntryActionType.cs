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
    /// <summary>Feature 011: Instagram "Seguir perfil" (follow a profile); once only, honor system.</summary>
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
    AddToCalendar = 49,
    /// <summary>Feature 010: confirm the participant's e-mail through a link (24 h, single use).</summary>
    ConfirmEmail = 50,
    /// <summary>Feature 010: invite friends by e-mail; points per invite sent.</summary>
    EmailInvite = 51,
    /// <summary>Feature 011: Instagram visit profile (honor system; may be daily).</summary>
    InstagramVisitProfile = 52,
    /// <summary>Feature 011: Instagram like a post (once only; honor system).</summary>
    InstagramLike = 53,
    /// <summary>Feature 011: Instagram comment on a post, optional required keyword (once only; honor system).</summary>
    InstagramComment = 54,
    /// <summary>Feature 011: Instagram tag friends on a post, 1–5 mentions (once only; honor system).</summary>
    InstagramTagFriends = 55,
    /// <summary>Feature 011: Instagram share a post, e.g. in a story (may be daily; honor system).</summary>
    InstagramShare = 56,
    /// <summary>Feature 011: Instagram publish a post with hashtags and/or a mention (may be daily; honor system).</summary>
    InstagramPublishPost = 57
}

/// <summary>Entry action types that can be configured and completed in this release.</summary>
public static class EntryActionTypes
{
    /// <summary>Default icon of <see cref="EntryActionType.VisitPage"/> when none is informed.</summary>
    public const string VISIT_PAGE_ICON = "visit-page";

    /// <summary>
    /// Level 1 (feature 008, research R1): link actions completed on the honor system, exactly
    /// like <see cref="EntryActionType.VisitPage"/>. <c>targetUrl</c> is required and the
    /// participant's <c>entryValue</c> is ignored. 35 types (VisitPage included); Instagram follow (2)
    /// left this set in feature 011 and belongs to <see cref="InstagramTypes"/>.
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> LinkTypes = new HashSet<EntryActionType>
    {
        EntryActionType.VisitPage,
        EntryActionType.Facebook,
        EntryActionType.YouTube,
        EntryActionType.TikTok,
        EntryActionType.X,
        EntryActionType.Pinterest,
        EntryActionType.Threads,
        EntryActionType.Twitch,
        EntryActionType.LinkedIn,
        EntryActionType.Telegram,
        EntryActionType.BlogComment,
        EntryActionType.Discord,
        EntryActionType.DownloadApp,
        EntryActionType.LeaveReview,
        EntryActionType.Bluesky,
        EntryActionType.Kick,
        EntryActionType.Reddit,
        EntryActionType.Spotify,
        EntryActionType.SoundCloud,
        EntryActionType.Tumblr,
        EntryActionType.Medium,
        EntryActionType.Etsy,
        EntryActionType.Eventbrite,
        EntryActionType.Rss,
        EntryActionType.Patreon,
        EntryActionType.Steam,
        EntryActionType.Snapchat,
        EntryActionType.Ebay,
        EntryActionType.Podcast,
        EntryActionType.Bandcamp,
        EntryActionType.Substack,
        EntryActionType.Crowdfunding,
        EntryActionType.ProductHunt,
        EntryActionType.Vimeo,
        EntryActionType.Goodreads
    };

    /// <summary>
    /// Actions whose participant answer is listed to the owner by <c>GET api/Client/answers</c>:
    /// bonus question (7), secret code (8) and crypto wallet (22), stored in
    /// <c>client_entries.entry_value</c> (feature 008, research R2), plus the survey (46), stored in
    /// <c>client_entries.answer_data</c> (feature 009, research R8).
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> AnswerTypes = new HashSet<EntryActionType>
    {
        EntryActionType.BonusFormField,
        EntryActionType.SecretCode,
        EntryActionType.CryptoWallet,
        EntryActionType.Survey
    };

    /// <summary>
    /// Level 3 actions moderated by the organizer (feature 009, research R1): upload file (5) and
    /// manual purchase (16). Sent through <c>submit-entry</c>; points only on approval.
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> ModeratedTypes = new HashSet<EntryActionType>
    {
        EntryActionType.UploadFile,
        EntryActionType.ManualPurchase
    };

    /// <summary>
    /// Actions that can never be daily (feature 009): refer a friend (3), newsletter (4) and
    /// loyalty bonus (47); feature 010: confirm e-mail (50) and invite by e-mail (51); feature 011:
    /// Instagram follow (2), like (53), comment (54) and tag friends (55). The validator refuses
    /// <c>daily: true</c> for them.
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> OnceOnlyTypes = new HashSet<EntryActionType>
    {
        EntryActionType.ReferAFriend,
        EntryActionType.NewsletterSubscription,
        EntryActionType.LoyaltyBonus,
        EntryActionType.ConfirmEmail,
        EntryActionType.EmailInvite,
        EntryActionType.InstagramFollow,
        EntryActionType.InstagramLike,
        EntryActionType.InstagramComment,
        EntryActionType.InstagramTagFriends
    };

    /// <summary>
    /// Instagram actions (feature 011, research R1): follow (2), visit profile (52), like (53),
    /// comment (54), tag friends (55), share (56) and publish post (57). All of them are honor system:
    /// the participant completes them through <c>complete-entry</c> and earns the points at once
    /// (<c>require_verification</c> is always stored false; automatic verification is future work).
    /// They are never accepted by <c>submit-entry</c>.
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> InstagramTypes = new HashSet<EntryActionType>
    {
        EntryActionType.InstagramFollow,
        EntryActionType.InstagramVisitProfile,
        EntryActionType.InstagramLike,
        EntryActionType.InstagramComment,
        EntryActionType.InstagramTagFriends,
        EntryActionType.InstagramShare,
        EntryActionType.InstagramPublishPost
    };

    /// <summary>Instagram actions whose target (<c>target_url</c>) is a profile: follow (2) and visit (52); optional in 57.</summary>
    public static readonly IReadOnlySet<EntryActionType> InstagramProfileTypes = new HashSet<EntryActionType>
    {
        EntryActionType.InstagramFollow,
        EntryActionType.InstagramVisitProfile
    };

    /// <summary>Instagram actions whose target (<c>target_url</c>) is a post or reel (53–56).</summary>
    public static readonly IReadOnlySet<EntryActionType> InstagramPostTypes = new HashSet<EntryActionType>
    {
        EntryActionType.InstagramLike,
        EntryActionType.InstagramComment,
        EntryActionType.InstagramTagFriends,
        EntryActionType.InstagramShare
    };

    /// <summary>
    /// <see cref="LinkTypes"/> plus the level 2 actions (6, 7, 8, 22, 49), the level 3 actions
    /// (3, 4, 5, 16, 46, 47), the e-mail actions of feature 010 (50, 51) and the Instagram actions of
    /// feature 011 (2, 52–57): 55 types. Level 4
    /// (14 Shopify, 15 WooCommerce) stays unavailable (refused by the validator and by <c>complete-entry</c>).
    /// </summary>
    public static readonly IReadOnlySet<EntryActionType> Enabled = new HashSet<EntryActionType>(LinkTypes)
    {
        EntryActionType.CreateYourOwn,
        EntryActionType.BonusFormField,
        EntryActionType.SecretCode,
        EntryActionType.CryptoWallet,
        EntryActionType.AddToCalendar,
        EntryActionType.ReferAFriend,
        EntryActionType.NewsletterSubscription,
        EntryActionType.UploadFile,
        EntryActionType.ManualPurchase,
        EntryActionType.Survey,
        EntryActionType.LoyaltyBonus,
        EntryActionType.ConfirmEmail,
        EntryActionType.EmailInvite,
        EntryActionType.InstagramFollow,
        EntryActionType.InstagramVisitProfile,
        EntryActionType.InstagramLike,
        EntryActionType.InstagramComment,
        EntryActionType.InstagramTagFriends,
        EntryActionType.InstagramShare,
        EntryActionType.InstagramPublishPost
    };

    public static bool IsEnabled(int entryType) => Enabled.Contains((EntryActionType)entryType);

    public static bool IsLink(int entryType) => LinkTypes.Contains((EntryActionType)entryType);

    public static bool IsAnswer(int entryType) => AnswerTypes.Contains((EntryActionType)entryType);

    public static bool IsModerated(int entryType) => ModeratedTypes.Contains((EntryActionType)entryType);

    public static bool IsOnceOnly(int entryType) => OnceOnlyTypes.Contains((EntryActionType)entryType);

    public static bool IsInstagram(int entryType) => InstagramTypes.Contains((EntryActionType)entryType);

    public static bool IsInstagramProfile(int entryType) => InstagramProfileTypes.Contains((EntryActionType)entryType);

    public static bool IsInstagramPost(int entryType) => InstagramPostTypes.Contains((EntryActionType)entryType);
}

/// <summary>
/// Moderation status of a completion (<c>client_entries.status</c>, feature 009, research R1).
/// Every row written before feature 009 is <see cref="APPROVED"/> (column default). Pending and
/// rejected rows have <c>entries_earned = 0</c> and never count in <c>clients.total_entries</c>.
/// </summary>
public static class ClientEntryStatus
{
    public const int APPROVED = 1;
    public const int PENDING = 2;
    public const int REJECTED = 3;
}
