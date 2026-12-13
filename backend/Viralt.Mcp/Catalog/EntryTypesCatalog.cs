using System.Text.Json.Nodes;
using Viralt.DTO.Billing;
using Viralt.DTO.Campaign;

namespace Viralt.Mcp.Catalog;

/// <summary>
/// Static catalog of entry method types for <c>entry_types_catalog</c> (contracts/mcp-tools.md). The
/// type list and the flags (enabled, link, Instagram, moderated, answers, once only) come from
/// <see cref="EntryActionTypes"/> in <c>Viralt.DTO</c>, so a type enabled in the API shows up here on the
/// next build. The per-type field rules mirror <c>CampaignEntryValidator</c> (Domain, which the MCP does
/// not reference); the API stays the authority and refuses invalid data with its own messages.
/// </summary>
public static class EntryTypesCatalog
{
    /// <summary>Catalog as JSON: <c>{ commonFields, types: [...], disabledTypes: [...] }</c>.</summary>
    public static JsonObject Build()
    {
        var enabled = EntryActionTypes.Enabled.OrderBy(t => (int)t).ToList();
        var types = new JsonArray();
        foreach (var type in enabled)
            types.Add(Describe(type));

        var disabled = new JsonArray();
        foreach (var type in Enum.GetValues<EntryActionType>().Where(t => !EntryActionTypes.Enabled.Contains(t)).OrderBy(t => (int)t))
            disabled.Add(new JsonObject { ["entryType"] = (int)type, ["name"] = type.ToString() });

        return new JsonObject
        {
            ["enabledCount"] = enabled.Count,
            ["commonFields"] = new JsonObject
            {
                ["title"] = "required, 1-300 chars: label shown to the participant",
                ["entries"] = "required, >= 1: points earned",
                ["daily"] = "optional bool: once per calendar day in the campaign time zone; refused for onceOnly types",
                ["mandatory"] = "optional bool: must be completed first; refused when canBeMandatory is false; a mandatory task cannot have unlockAfterPoints",
                ["unlockAfterPoints"] = "optional, >= 0: locked until the participant has this many points",
                ["sortOrder"] = "optional: position in the list (0 = first)",
                ["instructions"] = "optional (<= 500 chars) unless required by the type",
                ["icon"] = "optional icon key",
                ["useBrandProfile"] = "optional bool (feature 014): true = target is the campaign brand's profile of the task network, or the brand website for type 1; " +
                                      "always true for 2 and 52; not for 53-56. Missing profile → BRAND_PROFILE_MISSING. With false, targetUrl must belong to the brand → otherwise URL_NOT_FROM_BRAND"
            },
            ["notes"] = new JsonArray(
                "Publishing a campaign requires at least one entry method.",
                "Answers of answerListed types are read with answers_list; files of moderated types with entry_submissions_list / entry_submission_get_file and approved/rejected with entry_submission_approve / entry_submission_reject (points only on approval).",
                "Instagram types are honor system: points are credited immediately and nothing is verified automatically (requireVerification is always saved false).",
                "Plans (feature 017): types with requiresPaidPlan = true (Instagram follow, like, comment, tag friends, share and publish) are refused on the free plan " +
                "of the campaign owner with 403 PLAN_LIMIT_REACHED (limit: social); existing tasks keep working and can be edited without changing the type. " +
                "Use 52 (visit Instagram profile) or the visit link types instead, or ask the user to upgrade (billing_plans_list).",
                "minMentions must be empty for every type except 55.",
                "Brand rules (feature 014): a targetUrl is accepted only when it belongs to the campaign brand — on the brand website domain (or a subdomain), starting with a brand extra link, " +
                "or on the network of a profile registered in the brand (for X, TikTok, Threads, Twitch, Telegram, Reddit and similar, inside the registered profile). " +
                "Prefer useBrandProfile: true for follow/subscribe/visit tasks."),
            ["types"] = types,
            ["disabledTypes"] = disabled
        };
    }

    private static JsonObject Describe(EntryActionType type)
    {
        var id = (int)type;
        var (category, required, optional, notes) = Rules(type);
        var onceOnly = EntryActionTypes.IsOnceOnly(id);
        return new JsonObject
        {
            ["entryType"] = id,
            ["name"] = type.ToString(),
            ["category"] = category,
            ["requiredFields"] = ToArray(required),
            ["optionalFields"] = ToArray(optional),
            ["onceOnly"] = onceOnly,
            ["canBeDaily"] = !onceOnly,
            ["canBeMandatory"] = type is not (EntryActionType.ReferAFriend or EntryActionType.EmailInvite),
            ["moderated"] = EntryActionTypes.IsModerated(id),
            ["answerListed"] = EntryActionTypes.IsAnswer(id),
            ["honorSystem"] = EntryActionTypes.IsLink(id) || EntryActionTypes.IsInstagram(id),
            ["requiresPaidPlan"] = PlanCatalog.RequiresPaidPlan(id),
            ["notes"] = notes
        };
    }

    private static JsonArray ToArray(IEnumerable<string> values) =>
        new(values.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray());

    private static (string Category, string[] Required, string[] Optional, string Notes) Rules(EntryActionType type)
    {
        var id = (int)type;
        if (EntryActionTypes.IsLink(id))
            return ("link", new[] { "useBrandProfile: true (brand profile/website) or targetUrl (absolute http/https URL of the brand, <= 500 chars)" }, Array.Empty<string>(),
                "The participant opens the link and earns the points (honor system).");

        if (EntryActionTypes.IsInstagramProfile(id))
            return ("instagram", Array.Empty<string>(), Array.Empty<string>(),
                (type == EntryActionType.InstagramFollow ? "Follow profile; once only." : "Visit profile; may be daily.") +
                " Always uses the Instagram profile of the campaign brand (useBrandProfile is forced true; targetUrl is ignored).");

        return type switch
        {
            EntryActionType.InstagramLike => ("instagram", new[] { "targetUrl (Instagram post or reel link)" }, Array.Empty<string>(), "Like a post; once only."),
            EntryActionType.InstagramComment => ("instagram", new[] { "targetUrl (Instagram post or reel link)" },
                new[] { "entryLabel (word the comment must contain, <= 100 chars)" }, "Comment on a post; once only."),
            EntryActionType.InstagramTagFriends => ("instagram", new[] { "targetUrl (Instagram post or reel link)", "minMentions (1-5 friends to tag)" },
                Array.Empty<string>(), "Tag friends in the comments; once only."),
            EntryActionType.InstagramShare => ("instagram", new[] { "targetUrl (Instagram post or reel link)" }, Array.Empty<string>(), "Share a post (e.g. in a story); may be daily."),
            EntryActionType.InstagramPublishPost => ("instagram", new[] { "entryLabel (hashtags, e.g. #viralt #natal) and/or targetUrl (profile to mention): at least one" },
                Array.Empty<string>(), "Publish a post with the hashtags/mention; may be daily."),
            EntryActionType.CreateYourOwn => ("custom", new[] { "instructions (what to do, <= 500 chars)" },
                new[] { "targetUrl (absolute http/https URL)" }, "Custom action completed on the honor system."),
            EntryActionType.BonusFormField => ("question", new[] { "entryLabel (the question, <= 300 chars)" }, Array.Empty<string>(),
                "The participant answers a question; answers in answers_list."),
            EntryActionType.SecretCode => ("secretCode", new[] { "entryValue (the secret code, <= 100 chars, no leading/trailing spaces)" },
                new[] { "instructions (hint, <= 500 chars)" },
                "The participant types the code; private (only entries_list shows it). 5 wrong codes lock the participant for 10 minutes."),
            EntryActionType.CryptoWallet => ("wallet", Array.Empty<string>(), new[] { "entryLabel (network name, <= 60 chars)" },
                "The participant informs a wallet address; answers in answers_list."),
            EntryActionType.AddToCalendar => ("calendar", Array.Empty<string>(),
                new[] { "entryLabel (event title, <= 300 chars)", "eventStartAt (ISO 8601 UTC; default campaign start)", "eventEndAt (ISO 8601 UTC, >= eventStartAt; default campaign end)" },
                "Without eventEndAt the campaign needs an endTime to be published."),
            EntryActionType.ReferAFriend => ("referral", Array.Empty<string>(), new[] { "referralLimit (referrals that earn points, 1-1000; empty = no limit)" },
                "Credited automatically when a friend registers with the participant's link. One per campaign; never daily nor mandatory."),
            EntryActionType.EmailInvite => ("inviteByEmail", Array.Empty<string>(), new[] { "referralLimit (invites that score, 1-20; empty = 20)" },
                "Points per invite sent by e-mail (up to 5 per call, 20 per participant). One per campaign; never daily nor mandatory."),
            EntryActionType.NewsletterSubscription => ("newsletter", new[] { "entryLabel (consent text, <= 300 chars)" }, Array.Empty<string>(),
                "The participant accepts the consent; export with newsletter_export. Once only."),
            EntryActionType.ConfirmEmail => ("confirmEmail", Array.Empty<string>(), Array.Empty<string>(),
                "Credited when the participant opens the e-mail confirmation link (or immediately if already confirmed). Once only."),
            EntryActionType.UploadFile => ("upload", new[] { "instructions (what the participant must send, <= 500 chars)" }, Array.Empty<string>(),
                "File (JPG/PNG/WEBP/GIF/PDF <= 10 MB) moderated by the organizer; points only on approval."),
            EntryActionType.ManualPurchase => ("purchase", Array.Empty<string>(),
                new[] { "instructions (<= 500 chars)", "entryLabel (label of the order number field, <= 300 chars)" },
                "Proof of purchase moderated by the organizer; points only on approval."),
            EntryActionType.Survey => ("survey", new[] { "survey (1-10 questions: { id, text, kind: text|single|multiple, required, options [{ id, text }] with 2-10 options for single/multiple })" },
                new[] { "instructions (introduction, <= 500 chars)" }, "Answers in answers_list."),
            EntryActionType.LoyaltyBonus => ("loyalty", Array.Empty<string>(), new[] { "minPreviousCampaigns (1-10; default 1)" },
                "Credited to participants who joined previous campaigns of this organizer with the same e-mail. Once only."),
            _ => ("other", Array.Empty<string>(), Array.Empty<string>(), "See the API validation messages.")
        };
    }
}
