/** Entry action catalog: the 49 `EntryActionType` values (data-model §3), fixed and never reused. */
import {
  faArrowUpRightFromSquare,
  faAward,
  faCalendarPlus,
  faCommentDots,
  faEnvelopeOpenText,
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
} as const;

/** Display order of the categories in the picker (docs/design/entry-methods.md §2.1). */
export const ENTRY_ACTION_CATEGORIES: EntryActionCategory[] = ['social', 'engagement', 'purchase', 'other'];

/** Types enabled in this release (mirror of backend `EntryActionTypes.Enabled`). */
const ENABLED_TYPES: ReadonlySet<number> = new Set<number>([ENTRY_ACTION_TYPE.VISIT_PAGE]);

const EXTRA_FIELDS: Partial<Record<number, EntryActionExtraField[]>> = {
  [ENTRY_ACTION_TYPE.VISIT_PAGE]: ['targetUrl'],
};

const define = (type: number, key: string, category: EntryActionCategory, icon: IconDefinition): EntryActionDefinition => ({
  type,
  key,
  category,
  icon,
  available: ENABLED_TYPES.has(type),
  extraFields: EXTRA_FIELDS[type] ?? [],
});

const T = ENTRY_ACTION_TYPE;

/** All entry actions, ordered by `type`. */
export const ENTRY_ACTION_CATALOG: EntryActionDefinition[] = [
  define(T.VISIT_PAGE, 'visitPage', 'engagement', faArrowUpRightFromSquare),
  define(T.INSTAGRAM_FOLLOW, 'instagramFollow', 'social', faInstagram),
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
];

const BY_TYPE: ReadonlyMap<number, EntryActionDefinition> = new Map(
  ENTRY_ACTION_CATALOG.map((action) => [action.type, action]),
);

/** Definition for an `EntryActionType`, or `undefined` for an unknown value. */
export const getEntryAction = (type: number): EntryActionDefinition | undefined => BY_TYPE.get(type);

/** Whether the type can be created/edited in this release. */
export const isEntryActionAvailable = (type: number): boolean => getEntryAction(type)?.available ?? false;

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
