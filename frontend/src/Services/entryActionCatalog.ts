/** Entry action catalog: the 57 `EntryActionType` values (data-model §3), fixed and never reused. */
import {
  faArrowUpRightFromSquare,
  faAward,
  faCalendarPlus,
  faCamera,
  faComment,
  faCommentDots,
  faEye,
  faHeart,
  faShare,
  faUserTag,
  faEnvelopeCircleCheck,
  faEnvelopeOpenText,
  faPaperPlane,
  faFileArrowUp,
  faHandHoldingDollar,
  faKey,
  faListCheck,
  faMobileScreenButton,
  faNewspaper,
  faPodcast,
  faReceipt,
  faRss,
  faSquarePollVertical,
  faStar,
  faTicket,
  faUserPlus,
  faVideo,
  faWallet,
  faWandMagicSparkles,
} from '@fortawesome/free-solid-svg-icons';
import {
  faBandcamp,
  faBluesky,
  faDiscord,
  faEbay,
  faEtsy,
  faFacebook,
  faGoodreads,
  faInstagram,
  faLinkedin,
  faMedium,
  faPatreon,
  faPinterest,
  faProductHunt,
  faReddit,
  faShopify,
  faSnapchat,
  faSoundcloud,
  faSpotify,
  faSteam,
  faTelegram,
  faThreads,
  faTiktok,
  faTumblr,
  faTwitch,
  faVimeoV,
  faWordpress,
  faXTwitter,
  faYoutube,
} from '@fortawesome/free-brands-svg-icons';
import type { IconDefinition } from '@fortawesome/fontawesome-svg-core';
import type {
  EntryActionCategory,
  EntryActionCategoryGroup,
  EntryActionDefinition,
  EntryActionExtraField,
  EntryActionKind,
} from '../types/entryAction';

/** `EntryActionType` values (mirror of `Viralt.DTO/Campaign/EntryActionType.cs`). */
export const ENTRY_ACTION_TYPE = {
  VISIT_PAGE: 1,
  INSTAGRAM_FOLLOW: 2,
  REFER_A_FRIEND: 3,
  NEWSLETTER_SUBSCRIPTION: 4,
  UPLOAD_FILE: 5,
  CREATE_YOUR_OWN: 6,
  BONUS_FORM_FIELD: 7,
  SECRET_CODE: 8,
  FACEBOOK: 9,
  YOUTUBE: 10,
  TIKTOK: 11,
  X: 12,
  PINTEREST: 13,
  SHOPIFY_PURCHASE: 14,
  WOOCOMMERCE_PURCHASE: 15,
  MANUAL_PURCHASE: 16,
  THREADS: 17,
  TWITCH: 18,
  LINKEDIN: 19,
  TELEGRAM: 20,
  BLOG_COMMENT: 21,
  CRYPTO_WALLET: 22,
  DISCORD: 23,
  DOWNLOAD_APP: 24,
  LEAVE_REVIEW: 25,
  BLUESKY: 26,
  KICK: 27,
  REDDIT: 28,
  SPOTIFY: 29,
  SOUNDCLOUD: 30,
  TUMBLR: 31,
  MEDIUM: 32,
  ETSY: 33,
  EVENTBRITE: 34,
  RSS: 35,
  PATREON: 36,
  STEAM: 37,
  SNAPCHAT: 38,
  EBAY: 39,
  PODCAST: 40,
  BANDCAMP: 41,
  SUBSTACK: 42,
  CROWDFUNDING: 43,
  PRODUCT_HUNT: 44,
  VIMEO: 45,
  SURVEY: 46,
  LOYALTY_BONUS: 47,
  GOODREADS: 48,
  ADD_TO_CALENDAR: 49,
  // Feature 010: e-mail actions.
  CONFIRM_EMAIL: 50,
  EMAIL_INVITE: 51,
  // Feature 011: Instagram actions (2 is "Seguir perfil").
  INSTAGRAM_VISIT_PROFILE: 52,
  INSTAGRAM_LIKE: 53,
  INSTAGRAM_COMMENT: 54,
  INSTAGRAM_TAG_FRIENDS: 55,
  INSTAGRAM_SHARE: 56,
  INSTAGRAM_PUBLISH_POST: 57,
} as const;

/** Display order of the categories in the picker (docs/design/entry-methods.md §2.1 and §12.8: Instagram first). */
export const ENTRY_ACTION_CATEGORIES: EntryActionCategory[] = ['instagram', 'social', 'engagement', 'purchase', 'other'];

/**
 * Level 1 "link" actions (mirror of backend `EntryActionTypes.LinkTypes`, 35 types): the participant
 * opens the organizer link and earns the points (honor system, same mechanism as VisitPage). The
 * Instagram follow (2) left this set in feature 011 (it has its own mechanism).
 */
export const LINK_TYPES: ReadonlySet<number> = new Set<number>([
  1, 9, 10, 11, 12, 13, 17, 18, 19, 20, 21,
  23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45,
  48,
]);

/** Instagram actions (mirror of backend `EntryActionTypes.InstagramTypes`, feature 011 R1). */
export const INSTAGRAM_TYPES: ReadonlySet<number> = new Set<number>([2, 52, 53, 54, 55, 56, 57]);

/** Instagram actions that can be done only once (follow, like, comment, tag friends; R2). */
export const INSTAGRAM_ONCE_ONLY_TYPES: ReadonlySet<number> = new Set<number>([2, 53, 54, 55]);

/** Instagram actions whose profile is the target (`targetUrl` = profile URL; optional mention on 57). */
export const INSTAGRAM_PROFILE_TYPES: ReadonlySet<number> = new Set<number>([2, 52, 57]);

/** Instagram actions whose post is the target (`targetUrl` = post or reel URL). */
export const INSTAGRAM_POST_TYPES: ReadonlySet<number> = new Set<number>([53, 54, 55, 56]);

/**
 * Level 2 "answer" actions (feature 008, data-model §1) and level 3 actions with their own flow
 * (feature 009, data-model §Conjuntos), with their completion mechanism.
 */
const ANSWER_KINDS: ReadonlyMap<number, EntryActionKind> = new Map<number, EntryActionKind>([
  [ENTRY_ACTION_TYPE.REFER_A_FRIEND, 'referral'],
  [ENTRY_ACTION_TYPE.NEWSLETTER_SUBSCRIPTION, 'newsletter'],
  [ENTRY_ACTION_TYPE.UPLOAD_FILE, 'upload'],
  [ENTRY_ACTION_TYPE.CREATE_YOUR_OWN, 'custom'],
  [ENTRY_ACTION_TYPE.BONUS_FORM_FIELD, 'question'],
  [ENTRY_ACTION_TYPE.SECRET_CODE, 'secretCode'],
  [ENTRY_ACTION_TYPE.MANUAL_PURCHASE, 'purchase'],
  [ENTRY_ACTION_TYPE.CRYPTO_WALLET, 'wallet'],
  [ENTRY_ACTION_TYPE.SURVEY, 'survey'],
  [ENTRY_ACTION_TYPE.LOYALTY_BONUS, 'loyalty'],
  [ENTRY_ACTION_TYPE.ADD_TO_CALENDAR, 'calendar'],
  // Feature 010 (data-model §Tipos de ação).
  [ENTRY_ACTION_TYPE.CONFIRM_EMAIL, 'confirmEmail'],
  [ENTRY_ACTION_TYPE.EMAIL_INVITE, 'emailInvite'],
]);

/**
 * Types whose completion keeps the participant's answer, listed in the "Respostas" modal (mirror of
 * backend `EntryActionTypes.AnswerTypes`: 7, 8, 22 and the survey 46).
 */
export const ANSWER_TYPES: ReadonlySet<number> = new Set<number>([
  ENTRY_ACTION_TYPE.BONUS_FORM_FIELD,
  ENTRY_ACTION_TYPE.SECRET_CODE,
  ENTRY_ACTION_TYPE.CRYPTO_WALLET,
  ENTRY_ACTION_TYPE.SURVEY,
]);

/**
 * Types enabled in this release (mirror of backend `EntryActionTypes.Enabled`: 55 types). Only the
 * store integrations (14 Shopify, 15 WooCommerce) stay "Em breve".
 */
export const ENABLED_TYPES: ReadonlySet<number> = new Set<number>([...LINK_TYPES, ...ANSWER_KINDS.keys(), ...INSTAGRAM_TYPES]);

/**
 * Kinds whose "Diária" is forbidden (mirror of backend `EntryActionTypes.OnceOnlyTypes`: 3, 4, 47,
 * 50, 51). The Instagram once-only types are per type (`INSTAGRAM_ONCE_ONLY_TYPES`).
 */
export const ONCE_ONLY_KINDS: ReadonlySet<EntryActionKind> = new Set<EntryActionKind>([
  'referral', 'newsletter', 'loyalty', 'confirmEmail', 'emailInvite',
]);

/**
 * Kinds that can never be mandatory (server rules: the points of the referral 3 and of the e-mail
 * invite 51 come later, from friends).
 */
export const NO_MANDATORY_KINDS: ReadonlySet<EntryActionKind> = new Set<EntryActionKind>(['referral', 'emailInvite']);

/**
 * Types allowed once per campaign (`CampaignEntryService`: referral 3, confirm e-mail 50, e-mail
 * invite 51); the picker shows "Já adicionada" for a second one.
 */
export const SINGLE_PER_CAMPAIGN_TYPES: ReadonlySet<number> = new Set<number>([
  ENTRY_ACTION_TYPE.REFER_A_FRIEND,
  ENTRY_ACTION_TYPE.CONFIRM_EMAIL,
  ENTRY_ACTION_TYPE.EMAIL_INVITE,
]);

/** Kinds reviewed by the organizer (mirror of backend `EntryActionTypes.ModeratedTypes`: 5, 16). */
export const MODERATED_KINDS: ReadonlySet<EntryActionKind> = new Set<EntryActionKind>(['upload', 'purchase']);

/** "Convites que pontuam" of the e-mail invite (51), stored in `referralLimit`: 1–20, empty = 20. */
export const EMAIL_INVITE_LIMIT_MIN = 1;
export const EMAIL_INVITE_LIMIT_MAX = 20;

/**
 * Own fields of each kind in the builder (contracts/frontend-ui.md §Catálogo and §Construtor).
 * `consentText` (4) and `orderNumberLabel` (16) are persisted in `entryLabel` (see `hasExtraField`).
 */
const KIND_FIELDS: Record<EntryActionKind, EntryActionExtraField[]> = {
  link: ['targetUrl'],
  custom: ['instructions', 'targetUrl'],
  question: ['entryLabel'],
  secretCode: ['entryValue', 'instructions'],
  wallet: ['entryLabel'],
  calendar: ['entryLabel', 'eventStartAt', 'eventEndAt'],
  referral: ['referralLimit'],
  newsletter: ['consentText'],
  upload: ['instructions'],
  purchase: ['instructions', 'orderNumberLabel'],
  survey: ['instructions', 'survey'],
  loyalty: ['minPreviousCampaigns'],
  confirmEmail: [],
  emailInvite: ['referralLimit'],
  // Per type (INSTAGRAM_FIELDS).
  instagram: [],
};

/** Own fields of each Instagram action (research R11, entry-methods.md §12.2). */
const INSTAGRAM_FIELDS: ReadonlyMap<number, EntryActionExtraField[]> = new Map<number, EntryActionExtraField[]>([
  [2, ['profile']],
  [52, ['profile']],
  [53, ['post']],
  [54, ['post', 'keyword']],
  [55, ['post', 'minMentions']],
  [56, ['post']],
  [57, ['hashtags', 'profile', 'instructions']],
]);

/** Builder fields stored in the `entryLabel` column under another name. */
const ENTRY_LABEL_ALIASES: readonly EntryActionExtraField[] = ['consentText', 'orderNumberLabel', 'keyword', 'hashtags'];

/** Builder fields stored in the `targetUrl` column under another name (Instagram profile or post). */
const TARGET_URL_ALIASES: readonly EntryActionExtraField[] = ['profile', 'post'];

const kindOf = (type: number): EntryActionKind | null => {
  if (!ENABLED_TYPES.has(type)) return null;
  if (LINK_TYPES.has(type)) return 'link';
  if (INSTAGRAM_TYPES.has(type)) return 'instagram';
  return ANSWER_KINDS.get(type) ?? null;
};

const define = (type: number, key: string, category: EntryActionCategory, icon: IconDefinition): EntryActionDefinition => {
  const kind = kindOf(type);
  return {
    type,
    key,
    category,
    icon,
    available: kind !== null,
    kind,
    ctaKey: kind ? `entryActions.${key}.cta` : null,
    extraFields: kind === 'instagram' ? INSTAGRAM_FIELDS.get(type) ?? [] : kind ? KIND_FIELDS[kind] : [],
    // `onceOnly` comes from the type for Instagram (feature 011) and from the kind otherwise.
    onceOnly: kind !== null && (ONCE_ONLY_KINDS.has(kind) || INSTAGRAM_ONCE_ONLY_TYPES.has(type)),
    mandatoryForbidden: kind !== null && NO_MANDATORY_KINDS.has(kind),
    moderated: kind !== null && MODERATED_KINDS.has(kind),
  };
};

const T = ENTRY_ACTION_TYPE;

/** All entry actions, ordered by `type`. */
export const ENTRY_ACTION_CATALOG: EntryActionDefinition[] = [
  define(T.VISIT_PAGE, 'visitPage', 'engagement', faArrowUpRightFromSquare),
  define(T.INSTAGRAM_FOLLOW, 'instagramFollow', 'instagram', faUserPlus),
  define(T.REFER_A_FRIEND, 'referAFriend', 'engagement', faUserPlus),
  define(T.NEWSLETTER_SUBSCRIPTION, 'newsletterSubscription', 'engagement', faEnvelopeOpenText),
  define(T.UPLOAD_FILE, 'uploadFile', 'engagement', faFileArrowUp),
  define(T.CREATE_YOUR_OWN, 'createYourOwn', 'other', faWandMagicSparkles),
  define(T.BONUS_FORM_FIELD, 'bonusFormField', 'engagement', faListCheck),
  define(T.SECRET_CODE, 'secretCode', 'engagement', faKey),
  define(T.FACEBOOK, 'facebook', 'social', faFacebook),
  define(T.YOUTUBE, 'youtube', 'social', faYoutube),
  define(T.TIKTOK, 'tiktok', 'social', faTiktok),
  define(T.X, 'x', 'social', faXTwitter),
  define(T.PINTEREST, 'pinterest', 'social', faPinterest),
  define(T.SHOPIFY_PURCHASE, 'shopifyPurchase', 'purchase', faShopify),
  define(T.WOOCOMMERCE_PURCHASE, 'wooCommercePurchase', 'purchase', faWordpress),
  define(T.MANUAL_PURCHASE, 'manualPurchase', 'purchase', faReceipt),
  define(T.THREADS, 'threads', 'social', faThreads),
  define(T.TWITCH, 'twitch', 'social', faTwitch),
  define(T.LINKEDIN, 'linkedin', 'social', faLinkedin),
  define(T.TELEGRAM, 'telegram', 'social', faTelegram),
  define(T.BLOG_COMMENT, 'blogComment', 'engagement', faCommentDots),
  define(T.CRYPTO_WALLET, 'cryptoWallet', 'other', faWallet),
  define(T.DISCORD, 'discord', 'social', faDiscord),
  define(T.DOWNLOAD_APP, 'downloadApp', 'engagement', faMobileScreenButton),
  define(T.LEAVE_REVIEW, 'leaveReview', 'engagement', faStar),
  define(T.BLUESKY, 'bluesky', 'social', faBluesky),
  define(T.KICK, 'kick', 'social', faVideo),
  define(T.REDDIT, 'reddit', 'social', faReddit),
  define(T.SPOTIFY, 'spotify', 'social', faSpotify),
  define(T.SOUNDCLOUD, 'soundcloud', 'social', faSoundcloud),
  define(T.TUMBLR, 'tumblr', 'social', faTumblr),
  define(T.MEDIUM, 'medium', 'social', faMedium),
  define(T.ETSY, 'etsy', 'other', faEtsy),
  define(T.EVENTBRITE, 'eventbrite', 'other', faTicket),
  define(T.RSS, 'rss', 'other', faRss),
  define(T.PATREON, 'patreon', 'social', faPatreon),
  define(T.STEAM, 'steam', 'social', faSteam),
  define(T.SNAPCHAT, 'snapchat', 'social', faSnapchat),
  define(T.EBAY, 'ebay', 'other', faEbay),
  define(T.PODCAST, 'podcast', 'social', faPodcast),
  define(T.BANDCAMP, 'bandcamp', 'social', faBandcamp),
  define(T.SUBSTACK, 'substack', 'social', faNewspaper),
  define(T.CROWDFUNDING, 'crowdfunding', 'other', faHandHoldingDollar),
  define(T.PRODUCT_HUNT, 'productHunt', 'other', faProductHunt),
  define(T.VIMEO, 'vimeo', 'social', faVimeoV),
  define(T.SURVEY, 'survey', 'engagement', faSquarePollVertical),
  define(T.LOYALTY_BONUS, 'loyaltyBonus', 'other', faAward),
  define(T.GOODREADS, 'goodreads', 'social', faGoodreads),
  define(T.ADD_TO_CALENDAR, 'addToCalendar', 'engagement', faCalendarPlus),
  define(T.CONFIRM_EMAIL, 'confirmEmail', 'engagement', faEnvelopeCircleCheck),
  define(T.EMAIL_INVITE, 'emailInvite', 'engagement', faPaperPlane),
  // Feature 011 (entry-methods.md §12.1): the glyph of the action; the faInstagram badge goes on the tile.
  define(T.INSTAGRAM_VISIT_PROFILE, 'instagramVisitProfile', 'instagram', faEye),
  define(T.INSTAGRAM_LIKE, 'instagramLike', 'instagram', faHeart),
  define(T.INSTAGRAM_COMMENT, 'instagramComment', 'instagram', faComment),
  define(T.INSTAGRAM_TAG_FRIENDS, 'instagramTagFriends', 'instagram', faUserTag),
  define(T.INSTAGRAM_SHARE, 'instagramShare', 'instagram', faShare),
  define(T.INSTAGRAM_PUBLISH_POST, 'instagramPublishPost', 'instagram', faCamera),
];

/** Brand glyph of the badge on the tile of the Instagram actions (entry-methods.md §12.1). */
export const INSTAGRAM_BADGE_ICON: IconDefinition = faInstagram;

const BY_TYPE: ReadonlyMap<number, EntryActionDefinition> = new Map(
  ENTRY_ACTION_CATALOG.map((action) => [action.type, action]),
);

/** Definition for an `EntryActionType`, or `undefined` for an unknown value. */
export const getEntryAction = (type: number): EntryActionDefinition | undefined => BY_TYPE.get(type);

/** Whether the type can be created/edited in this release. */
export const isEntryActionAvailable = (type: number): boolean => getEntryAction(type)?.available ?? false;

/** Completion mechanism of the type (`null` for unknown or not yet available types). */
export const getEntryActionKind = (type: number): EntryActionKind | null => getEntryAction(type)?.kind ?? null;

/**
 * Whether the type has the builder field (`targetUrl`, `entryLabel`…). `entryLabel` is also true
 * for the fields persisted in that column (`consentText`, `orderNumberLabel`), so the builder and
 * the preview keep sending/showing it.
 */
export const hasExtraField = (type: number, field: EntryActionExtraField): boolean => {
  const fields = getEntryAction(type)?.extraFields ?? [];
  if (fields.includes(field)) return true;
  if (field === 'targetUrl') return fields.some((own) => TARGET_URL_ALIASES.includes(own));
  return field === 'entryLabel' && fields.some((own) => ENTRY_LABEL_ALIASES.includes(own));
};

/** Whether the type is one of the 7 Instagram actions (feature 011). */
export const isInstagramEntryAction = (type: number): boolean => INSTAGRAM_TYPES.has(type);

/**
 * Whether "Diária" is forbidden for the type (referral, newsletter, loyalty, confirm e-mail, e-mail
 * invite: the checkbox is disabled; Instagram follow, like, comment, tag friends: it is hidden).
 */
export const isOnceOnlyEntryAction = (type: number): boolean => getEntryAction(type)?.onceOnly ?? false;

/** Whether "Obrigatória" is forbidden for the type (referral, e-mail invite): the checkbox is disabled. */
export const isMandatoryForbiddenEntryAction = (type: number): boolean => getEntryAction(type)?.mandatoryForbidden ?? false;

/** Whether the campaign can have only one task of the type (referral, confirm e-mail, e-mail invite). */
export const isSinglePerCampaignEntryAction = (type: number): boolean => SINGLE_PER_CAMPAIGN_TYPES.has(type);

/** Whether the completion of the type is reviewed by the organizer (upload, purchase). */
export const isModeratedEntryAction = (type: number): boolean => getEntryAction(type)?.moderated ?? false;

/**
 * Brand-color tile per platform (docs/design/entry-picker-redesign.md §4.1, entry-methods.md §9.2).
 * Maps the action `key` to the `--color-platform-<token>` CSS variable name (the hex lives in
 * theme.css; see tokens.md §2.5).
 */
// The Instagram actions never use the brand color (entry-methods.md §12.1): they fall back to the
// semantic tile of the `instagram` category (primary) and carry the faInstagram badge.
const PLATFORM_TOKEN: Readonly<Record<string, string>> = {
  facebook: 'facebook', youtube: 'youtube', tiktok: 'tiktok', x: 'x',
  pinterest: 'pinterest', threads: 'threads', twitch: 'twitch', linkedin: 'linkedin', telegram: 'telegram',
  discord: 'discord', bluesky: 'bluesky', kick: 'kick', reddit: 'reddit', spotify: 'spotify',
  soundcloud: 'soundcloud', tumblr: 'tumblr', medium: 'medium', patreon: 'patreon', steam: 'steam',
  snapchat: 'snapchat', podcast: 'podcast', bandcamp: 'bandcamp', substack: 'substack', vimeo: 'vimeo',
  goodreads: 'goodreads', shopifyPurchase: 'shopify', wooCommercePurchase: 'woocommerce', etsy: 'etsy',
  ebay: 'ebay', eventbrite: 'eventbrite', productHunt: 'producthunt', rss: 'rss',
};

/** Tile color for non-brand actions: a semantic token per category (docs/design/entry-picker-redesign.md §4.2). */
const SEMANTIC_TILE: Readonly<Record<EntryActionCategory, { bg: string; ink: string }>> = {
  instagram: { bg: '--color-primary', ink: '--color-primary-foreground' },
  engagement: { bg: '--color-accent', ink: '--color-accent-foreground' },
  other: { bg: '--color-secondary', ink: '--color-secondary-foreground' },
  purchase: { bg: '--color-success', ink: '--color-success-foreground' },
  social: { bg: '--color-muted', ink: '--color-muted-foreground' },
};

/** Inline CSS vars of an action's icon tile (brand color, or the category token for non-brand actions). */
export const entryActionTileStyle = (action: EntryActionDefinition): { background: string; color: string } => {
  const platform = PLATFORM_TOKEN[action.key];
  if (platform) {
    return { background: `var(--color-platform-${platform})`, color: `var(--color-platform-${platform}-ink)` };
  }
  const sem = SEMANTIC_TILE[action.category] ?? { bg: '--color-muted', ink: '--color-muted-foreground' };
  return { background: `var(${sem.bg})`, color: `var(${sem.ink})` };
};

/** Catalog grouped by category (in `ENTRY_ACTION_CATEGORIES` order); within a group, available actions first. */
export const groupByCategory = (actions: EntryActionDefinition[] = ENTRY_ACTION_CATALOG): EntryActionCategoryGroup[] =>
  ENTRY_ACTION_CATEGORIES.map((category) => ({
    category,
    actions: actions
      .filter((action) => action.category === category)
      .sort((a, b) => Number(b.available) - Number(a.available) || a.type - b.type),
  })).filter((group) => group.actions.length > 0);

/** Icon for an unknown `EntryActionType`. */
export const DEFAULT_ENTRY_ACTION_ICON: IconDefinition = faStar;

// ---------------------------------------------------------------------------------------------
// Feature 014: brand target of the tasks (docs/design/brands.md §9.1)
// ---------------------------------------------------------------------------------------------

/**
 * Entry type → brand network (`BrandNetwork` 1–27), used while `GET api/Brand/networks` (whose
 * `entryTypes` is the source of truth) is not loaded. Instagram (1) covers 2, 52 and the posts 53–56.
 */
export const ENTRY_TYPE_BRAND_NETWORK: ReadonlyMap<number, number> = new Map<number, number>([
  [2, 1], [52, 1], [53, 1], [54, 1], [55, 1], [56, 1],
  [9, 2], [12, 3], [11, 4], [10, 5], [19, 6], [17, 7], [13, 8], [18, 9], [20, 10], [23, 11],
  [29, 12], [30, 13], [26, 14], [27, 15], [28, 16], [38, 17], [31, 18], [32, 19], [42, 20],
  [36, 21], [45, 22], [41, 23], [37, 24], [33, 25], [39, 26], [48, 27],
]);

/** Instagram follow (2) and visit profile (52): always the brand profile (forced by the API). */
export const BRAND_PROFILE_FORCED_TYPES: ReadonlySet<number> = new Set<number>([
  ENTRY_ACTION_TYPE.INSTAGRAM_FOLLOW,
  ENTRY_ACTION_TYPE.INSTAGRAM_VISIT_PROFILE,
]);

/** Catalog item the brand rules read (`BrandNetworkInfo` of `GET api/Brand/networks` fits). */
export interface EntryBrandNetwork {
  network: number;
  domains: readonly string[];
  entryTypes: readonly number[];
  contentUrlHasProfile: boolean;
}

/**
 * Brand network of an entry type: the network whose `entryTypes` lists it in the catalog, else the
 * static map; null for the types without a network (website, extra links, answers…).
 */
export const entryTypeBrandNetwork = (entryType: number, networks: readonly EntryBrandNetwork[] = []): number | null => {
  const fromCatalog = networks.find((item) => item.network !== 99 && item.entryTypes.includes(entryType));
  if (fromCatalog) return fromCatalog.network;
  return ENTRY_TYPE_BRAND_NETWORK.get(entryType) ?? null;
};

/**
 * How a task points to the brand (brands.md §9.1):
 * - `network`: profile of the network (default) or a content link of that network (group A);
 * - `site`: brand website (default) or a content link of the site / extra links (type 1, group B);
 * - `forcedProfile`: Instagram 2/52, always the brand profile (group C);
 * - `instagramPost`: Instagram post of the brand (53–56, group D);
 * - `siteOrLink`: only a content link of the site or an extra link (group E);
 * - `null`: no URL rule (57 and the answer actions).
 */
export type BrandTargetMode = 'network' | 'site' | 'forcedProfile' | 'instagramPost' | 'siteOrLink';

export const brandTargetMode = (entryType: number, networks: readonly EntryBrandNetwork[] = []): BrandTargetMode | null => {
  if (entryType === ENTRY_ACTION_TYPE.VISIT_PAGE) return 'site';
  if (BRAND_PROFILE_FORCED_TYPES.has(entryType)) return 'forcedProfile';
  if (INSTAGRAM_POST_TYPES.has(entryType)) return 'instagramPost';
  if (entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST) return null;
  if (entryTypeBrandNetwork(entryType, networks) !== null) return 'network';
  if (LINK_TYPES.has(entryType) || entryType === ENTRY_ACTION_TYPE.CREATE_YOUR_OWN) return 'siteOrLink';
  return null;
};

/** Whether the task can use "Perfil da marca" / "Site da marca" (groups A, B and C). */
export const supportsBrandProfile = (entryType: number, networks: readonly EntryBrandNetwork[] = []): boolean => {
  const mode = brandTargetMode(entryType, networks);
  return mode === 'network' || mode === 'site' || mode === 'forcedProfile';
};

/** Whether the type always uses the brand profile (Instagram 2 and 52). */
export const isBrandProfileForced = (entryType: number): boolean => BRAND_PROFILE_FORCED_TYPES.has(entryType);

/** Whether a task uses the brand profile: the choice is on and the type supports it. */
export const usesBrandProfile = (
  item: { entryType: number; useBrandProfile?: boolean },
  networks: readonly EntryBrandNetwork[] = [],
): boolean => !!item.useBrandProfile && supportsBrandProfile(item.entryType, networks);
