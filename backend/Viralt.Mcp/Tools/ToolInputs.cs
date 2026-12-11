using System.ComponentModel;
using System.Text.Json.Serialization;
using Viralt.DTO.Campaign;

namespace Viralt.Mcp.Tools;

/// <summary>
/// Campaign fields accepted by <c>campaign_create</c> and <c>campaign_update</c> (same JSON names as
/// <c>CampaignInfo</c> of the API). Omitted (null) fields are not changed by an update.
/// </summary>
public sealed class CampaignInput
{
    [JsonPropertyName("title")]
    [Description("Campaign title shown on the public page. Required on create. Example: \"Win a JBL headphone\".")]
    public string? Title { get; set; }

    [JsonPropertyName("brandId")]
    [Description("Brand of the campaign (from brand_list; create one with brand_create). Required on create: every campaign belongs to a brand, " +
                 "whose name, logo, website and social profiles the public page shows. On update it can change only while the campaign was never " +
                 "published and has no participants (otherwise BRAND_CHANGE_NOT_ALLOWED).")]
    public long? BrandId { get; set; }

    [JsonPropertyName("description")]
    [Description("Description shown on the public page (plain text or simple HTML).")]
    public string? Description { get; set; }

    [JsonPropertyName("startTime")]
    [Description("Start date/time, ISO 8601 UTC, e.g. 2026-12-10T12:00:00Z. Empty = starts immediately.")]
    public string? StartTime { get; set; }

    [JsonPropertyName("endTime")]
    [Description("End date/time, ISO 8601 UTC, e.g. 2026-12-31T23:59:00Z. Required by add-to-calendar tasks without their own end.")]
    public string? EndTime { get; set; }

    [JsonPropertyName("status")]
    [Description("Status: 0 draft, 1 scheduled, 2 active, 3 ended, 4 paused, 5 archived. New campaigns default to 2 (active, as in the panel). Visibility is controlled by campaign_set_published.")]
    public int? Status { get; set; }

    [JsonPropertyName("entryType")]
    [Description("Campaign type: 1 giveaway (draw, default), 2 leaderboard, 3 contest, 4 coupon.")]
    public int? EntryType { get; set; }

    [JsonPropertyName("timezone")]
    [Description("IANA time zone used for daily tasks and dates shown to participants, e.g. America/Sao_Paulo (default when empty).")]
    public string? Timezone { get; set; }

    [JsonPropertyName("language")]
    [Description("Language of the public page and participant e-mails: pt, en or es.")]
    public string? Language { get; set; }

    [JsonPropertyName("winnerCount")]
    [Description("Number of winners planned for the draw (>= 1).")]
    public int? WinnerCount { get; set; }

    [JsonPropertyName("nameRequired")]
    [Description("Registration asks for the participant's name (default true).")]
    public bool? NameRequired { get; set; }

    [JsonPropertyName("emailRequired")]
    [Description("Registration asks for the participant's e-mail (default true).")]
    public bool? EmailRequired { get; set; }

    [JsonPropertyName("phoneRequired")]
    [Description("Registration asks for the participant's phone.")]
    public bool? PhoneRequired { get; set; }

    [JsonPropertyName("requireEmailVerification")]
    [Description("Participants must confirm their e-mail before completing tasks (also turns emailRequired on).")]
    public bool? RequireEmailVerification { get; set; }

    [JsonPropertyName("minAge")]
    [Description("Minimum participant age (optional).")]
    public int? MinAge { get; set; }

    [JsonPropertyName("minEntry")]
    [Description("Optional numeric setting kept as-is (not used by the panel builder).")]
    public int? MinEntry { get; set; }

    [JsonPropertyName("maxEntriesPerUser")]
    [Description("Optional numeric setting kept as-is (not used by the panel builder).")]
    public int? MaxEntriesPerUser { get; set; }

    [JsonPropertyName("slug")]
    [Description("Public address /c/{slug}. Lowercase letters, digits and hyphens; generated from the title when empty.")]
    public string? Slug { get; set; }

    [JsonPropertyName("password")]
    [Description("Optional password to open the public page..")]
    public string? Password { get; set; }

    [JsonPropertyName("topImage")]
    [Description("Cover image key returned by image_upload_campaign. Empty string removes it.")]
    public string? TopImage { get; set; }

    [JsonPropertyName("bgImage")]
    [Description("Background image key returned by image_upload_campaign. Empty string removes it.")]
    public string? BgImage { get; set; }

    [JsonPropertyName("bgImageMode")]
    [Description("Background mode: 1 cover (default), 2 tile, 3 fixed.")]
    public int? BgImageMode { get; set; }

    [JsonPropertyName("bgOverlay")]
    [Description("Dark overlay over the background: 0 none, 1 light, 2 medium (default), 3 strong.")]
    public int? BgOverlay { get; set; }

    [JsonPropertyName("themePrimaryColor")]
    [Description("Primary color, hex, e.g. #e91e63.")]
    public string? ThemePrimaryColor { get; set; }

    [JsonPropertyName("themeSecondaryColor")]
    [Description("Secondary color, hex.")]
    public string? ThemeSecondaryColor { get; set; }

    [JsonPropertyName("themeBgColor")]
    [Description("Page background color, hex.")]
    public string? ThemeBgColor { get; set; }

    [JsonPropertyName("themeFont")]
    [Description("Font family name of the public page (optional).")]
    public string? ThemeFont { get; set; }

    [JsonPropertyName("youtubeUrl")]
    [Description("YouTube video URL shown on the page (optional).")]
    public string? YoutubeUrl { get; set; }

    [JsonPropertyName("customCss")]
    [Description("Custom CSS of the public page (optional).")]
    public string? CustomCss { get; set; }

    [JsonPropertyName("termsUrl")]
    [Description("Absolute URL of the official rules/terms (optional).")]
    public string? TermsUrl { get; set; }

    [JsonPropertyName("redirectUrl")]
    [Description("URL to send participants to after registering (optional).")]
    public string? RedirectUrl { get; set; }

    [JsonPropertyName("welcomeEmailEnabled")]
    [Description("Send a welcome e-mail to new participants.")]
    public bool? WelcomeEmailEnabled { get; set; }

    [JsonPropertyName("welcomeEmailSubject")]
    [Description("Subject of the welcome e-mail..")]
    public string? WelcomeEmailSubject { get; set; }

    [JsonPropertyName("welcomeEmailBody")]
    [Description("Body of the welcome e-mail..")]
    public string? WelcomeEmailBody { get; set; }

    [JsonPropertyName("geoCountries")]
    [Description("Allowed countries, comma-separated country codes, e.g. BR,PT (empty = all)..")]
    public string? GeoCountries { get; set; }

    [JsonPropertyName("blockVpn")]
    [Description("Block registrations coming from VPNs.")]
    public bool? BlockVpn { get; set; }

    [JsonPropertyName("gaTrackingId")]
    [Description("Google Analytics id (optional).")]
    public string? GaTrackingId { get; set; }

    [JsonPropertyName("fbPixelId")]
    [Description("Meta (Facebook) pixel id (optional).")]
    public string? FbPixelId { get; set; }

    [JsonPropertyName("tiktokPixelId")]
    [Description("TikTok pixel id (optional).")]
    public string? TiktokPixelId { get; set; }

    [JsonPropertyName("gtmId")]
    [Description("Google Tag Manager id (optional).")]
    public string? GtmId { get; set; }
}

/// <summary>
/// Entry method ("task") fields accepted by <c>entry_create</c>/<c>entry_update</c> (same JSON names as
/// <c>CampaignEntryDefinitionInfo</c>). See <c>entry_types_catalog</c> for the fields each type requires.
/// </summary>
public sealed class EntryInput
{
    [JsonPropertyName("entryType")]
    [Description("Action type id from entry_types_catalog, e.g. 1 visit page, 2 Instagram follow, 3 refer a friend, 7 bonus question, 8 secret code. Required on create.")]
    public int? EntryType { get; set; }

    [JsonPropertyName("title")]
    [Description("Label shown to the participant (1-300 chars). Required on create. Example: \"Follow us on Instagram\".")]
    public string? Title { get; set; }

    [JsonPropertyName("entries")]
    [Description("Points earned by completing the task (>= 1). Required on create.")]
    public int? Entries { get; set; }

    [JsonPropertyName("daily")]
    [Description("Can be completed once per day (calendar day in the campaign time zone). Not allowed for once-only types (see catalog).")]
    public bool? Daily { get; set; }

    [JsonPropertyName("mandatory")]
    [Description("Must be completed before the other tasks. A mandatory task cannot have unlockAfterPoints.")]
    public bool? Mandatory { get; set; }

    [JsonPropertyName("unlockAfterPoints")]
    [Description("Task stays locked until the participant has this many points (>= 0, default 0).")]
    public int? UnlockAfterPoints { get; set; }

    [JsonPropertyName("sortOrder")]
    [Description("Position in the task list (0 = first). On create, defaults to the end of the list.")]
    public int? SortOrder { get; set; }

    [JsonPropertyName("useBrandProfile")]
    [Description("true = the task points to the campaign brand's profile of the task network (or to the brand website for visit page, 1) and " +
                 "targetUrl is ignored; the link follows the brand when its profile changes. Always true for Instagram follow (2) and visit profile (52). " +
                 "Not for Instagram post tasks (53-56). If the brand lacks that profile the API answers BRAND_PROFILE_MISSING (add it with brand_update).")]
    public bool? UseBrandProfile { get; set; }

    [JsonPropertyName("targetUrl")]
    [Description("Content link when useBrandProfile is false: absolute http(s) URL of a post/video/page that belongs to the campaign brand " +
                 "(on the brand website domain, on a brand extra link, or on the brand profile/network registered in the brand). " +
                 "Otherwise the API answers URL_NOT_FROM_BRAND. Ignored when useBrandProfile is true.")]
    public string? TargetUrl { get; set; }

    [JsonPropertyName("entryLabel")]
    [Description("Type-specific text: the question (7), the consent text (4), the wallet network (22), the event title (49), the order number label (16), the required comment word (54) or the hashtags (57).")]
    public string? EntryLabel { get; set; }

    [JsonPropertyName("entryValue")]
    [Description("Secret code of type 8 (private: never shown to participants; 1-100 chars, no leading/trailing spaces).")]
    public string? EntryValue { get; set; }

    [JsonPropertyName("instructions")]
    [Description("Instructions shown to the participant (<= 500 chars). Required for custom action (6) and upload file (5).")]
    public string? Instructions { get; set; }

    [JsonPropertyName("icon")]
    [Description("Optional icon key (defaults by type).")]
    public string? Icon { get; set; }

    [JsonPropertyName("requireVerification")]
    [Description("Organizer reviews the completion (not available for Instagram types, which are honor system).")]
    public bool? RequireVerification { get; set; }

    [JsonPropertyName("eventStartAt")]
    [Description("Add to calendar (49): event start, ISO 8601 UTC. Default = campaign start.")]
    public string? EventStartAt { get; set; }

    [JsonPropertyName("eventEndAt")]
    [Description("Add to calendar (49): event end, ISO 8601 UTC. Default = campaign end (which must then exist).")]
    public string? EventEndAt { get; set; }

    [JsonPropertyName("referralLimit")]
    [Description("Refer a friend (3): referrals that earn points, 1-1000 (empty = no limit). Invite by e-mail (51): invites that score, 1-20 (empty = 20).")]
    public int? ReferralLimit { get; set; }

    [JsonPropertyName("minPreviousCampaigns")]
    [Description("Loyalty bonus (47): minimum previous campaigns of this organizer the participant joined (same e-mail), 1-10 (default 1).")]
    public int? MinPreviousCampaigns { get; set; }

    [JsonPropertyName("minMentions")]
    [Description("Instagram tag friends (55): friends to tag, 1-5. Must be empty for every other type.")]
    public int? MinMentions { get; set; }

    [JsonPropertyName("survey")]
    [Description("Survey (46): 1-10 questions { id, text, kind: text|single|multiple, required, options: [{ id, text }] (2-10 for single/multiple) }. Ids: 1-20 chars of [A-Za-z0-9_-], unique.")]
    public EntrySurveyInfo? Survey { get; set; }
}

/// <summary>New position of an entry method in <c>entries_reorder</c>.</summary>
public sealed class EntryOrderInput
{
    [JsonPropertyName("entryId")]
    [Description("Entry method id (from entries_list).")]
    public long EntryId { get; set; }

    [JsonPropertyName("sortOrder")]
    [Description("New position (0 = first).")]
    public int SortOrder { get; set; }
}

/// <summary>Profile or extra link of a brand in <c>brand_create</c> / <c>brand_update</c> (feature 014).</summary>
public sealed class BrandProfileInput
{
    [JsonPropertyName("network")]
    [Description("Network number (see the list in brand_create), or 99 for an extra link (app store, review page...).")]
    public int Network { get; set; }

    [JsonPropertyName("url")]
    [Description("Profile URL on the network domain, e.g. https://www.instagram.com/mybrand/ (Instagram also accepts @mybrand). Any http(s) URL for 99.")]
    public string Url { get; set; } = string.Empty;

    [JsonPropertyName("label")]
    [Description("Label of an extra link (99), 1-80 characters, e.g. \"App Store\". Leave empty for the networks.")]
    public string? Label { get; set; }
}
