/**
 * Saved campaign (API) → campaign builder form state (feature 015, T016). Pure functions shared by
 * the builder (edit mode) and the campaign detail page, so both build the same preview with
 * `buildPreviewModel(campaignToFormState(...), campaign, { brand, networks })`.
 */
import { DEFAULT_ENTRY_TYPE } from '../Components/CampaignStatusBadge';
import { isBrandDefaultBg } from '../Components/campaignTheme';
import {
  ENTRY_ACTION_TYPE, INSTAGRAM_PROFILE_TYPES, getEntryActionKind, isBrandProfileForced,
  isMandatoryForbiddenEntryAction, isOnceOnlyEntryAction,
} from './entryActionCatalog';
import { INSTAGRAM_MIN_MENTIONS_DEFAULT, instagramHandleLabel } from './instagram';
import { utcIsoToWallTime } from './calendarLinks';
import { cloneSurvey } from './entrySurvey';
import { resolveImageSrc } from './imageUrl';
import { toBgImageMode, toBgOverlay, type CampaignInfo } from '../types/campaign';
import type { EntryMethod, EntryMethodFormItem } from '../types/campaignEntry';
import type { ImageValue } from '../types/image';
import type { PrizeInfo } from '../types/prize';
import type {
  BuilderAppearanceValues, BuilderBasicValues, BuilderLoginValues, BuilderSettingsValues, CampaignBuilderFormState,
  PrizeFormItem,
} from '../types/campaignBuilder';

/** Default primary color of a campaign: brand magenta (theme.css `--color-primary`). */
export const DEFAULT_THEME_PRIMARY_COLOR = '#ff4f9a';
/** Default secondary color of a campaign. */
export const DEFAULT_THEME_SECONDARY_COLOR = '#10b981';

/**
 * Stored image value → builder field (feature 007): `key` is the raw value loaded from the API
 * (platform key or legacy link), `url` the resolved `*Url`. Empty → `null`.
 */
export const toImageValue = (raw: string | null | undefined, url: string | null | undefined): ImageValue | null => {
  // The key is kept byte for byte: a legacy link must go back unchanged (the API refuses a new link).
  if (!raw || !raw.trim()) return null;
  return { key: raw, url: resolveImageSrc(url, raw) };
};

/**
 * Saved entry action → builder item (edit mode). The event dates (UTC) become wall time of the
 * campaign timezone; the secret code comes as saved (masked by the field); the survey is copied
 * (the editor changes the copy).
 */
export const toEntryFormItem = (entry: EntryMethod, timezone: string | null): EntryMethodFormItem => {
  const kind = getEntryActionKind(entry.entryType);
  const isInstagram = kind === 'instagram';
  // Instagram profile (2, 52, 57): the field shows `@marca` (entry-methods.md §12.6); a legacy value
  // that is not an Instagram profile stays as typed (no error until the blur or the publish).
  const targetUrl = isInstagram && INSTAGRAM_PROFILE_TYPES.has(entry.entryType)
    ? instagramHandleLabel(entry.targetUrl) ?? entry.targetUrl ?? ''
    : entry.targetUrl ?? '';
  return {
    key: `saved-${entry.entryId}`,
    entryId: entry.entryId,
    entryType: entry.entryType,
    title: entry.title,
    entries: entry.entries,
    // A once-only action (3, 4, 47, 50, 51; Instagram 2, 53, 54, 55) is never daily, and the
    // referral / e-mail invite never mandatory (server rules).
    daily: isOnceOnlyEntryAction(entry.entryType) ? false : entry.daily,
    mandatory: isMandatoryForbiddenEntryAction(entry.entryType) ? false : entry.mandatory,
    unlockAfterPoints: entry.mandatory ? 0 : entry.unlockAfterPoints,
    targetUrl,
    entryLabel: entry.entryLabel ?? '',
    entryValue: entry.entryValue ?? '',
    instructions: entry.instructions ?? '',
    eventStartAt: utcIsoToWallTime(entry.eventStartAt, timezone),
    eventEndAt: utcIsoToWallTime(entry.eventEndAt, timezone),
    referralLimit: entry.referralLimit ?? null,
    // The API fills 1 when empty; the form shows the same default.
    minPreviousCampaigns: kind === 'loyalty' ? (entry.minPreviousCampaigns ?? 1) : (entry.minPreviousCampaigns ?? null),
    survey: cloneSurvey(entry.survey),
    // Feature 011: minimum of friends (55, default 2).
    minMentions: entry.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_TAG_FRIENDS
      ? (entry.minMentions ?? INSTAGRAM_MIN_MENTIONS_DEFAULT)
      : null,
    stats: entry.stats ?? null,
    // Feature 014: legacy tasks (no flag) open in "Link de conteúdo" with the saved URL (R10).
    useBrandProfile: entry.useBrandProfile ?? false,
  };
};

/**
 * Saved task → builder item of a loaded campaign: as `toEntryFormItem`, plus Instagram follow /
 * visit profile always on the brand profile (feature 014, forced by the API).
 */
export const toLoadedEntryFormItem = (entry: EntryMethod, timezone: string | null): EntryMethodFormItem => {
  const item = toEntryFormItem(entry, timezone);
  return isBrandProfileForced(item.entryType) ? { ...item, useBrandProfile: true } : item;
};

/** Saved prize → builder item (`key` is the local key of the list). */
export const toPrizeFormItem = (prize: PrizeInfo, key: number): PrizeFormItem => ({
  key,
  prizeId: prize.prizeId,
  minEntriesRequired: prize.minEntriesRequired,
  title: prize.title,
  description: prize.description || '',
  image: toImageValue(prize.image, prize.imageUrl),
  quantity: prize.quantity,
  prizeType: prize.prizeType,
  couponCode: prize.couponCode || '',
  sortOrder: prize.sortOrder,
});

/** Saved campaign → "Básico" step. */
export const campaignToBasic = (c: CampaignInfo): BuilderBasicValues => ({
  brandId: c.brandId ?? c.brand?.brandId ?? null,
  title: c.title || '',
  description: c.description || '',
  startTime: c.startTime || '',
  endTime: c.endTime || '',
  timezone: c.timezone || '',
  // An unknown loaded value (e.g. 0) is kept as is: no option is checked and the review
  // shows "unknown" until the organizer picks a type.
  entryType: c.entryType ?? DEFAULT_ENTRY_TYPE,
  winnerCount: c.winnerCount ?? 1,
  password: c.password || '',
});

/** Saved campaign → "Login" step. */
export const campaignToLogin = (c: CampaignInfo): BuilderLoginValues => ({
  nameRequired: c.nameRequired,
  emailRequired: c.emailRequired || c.requireEmailVerification,
  phoneRequired: c.phoneRequired,
  requireEmailVerification: c.requireEmailVerification,
});

/** Saved campaign → "Aparência" step. */
export const campaignToAppearance = (c: CampaignInfo): BuilderAppearanceValues => ({
  themePrimaryColor: c.themePrimaryColor || DEFAULT_THEME_PRIMARY_COLOR,
  themeSecondaryColor: c.themeSecondaryColor || DEFAULT_THEME_SECONDARY_COLOR,
  // The legacy white default (and null) is the brand default now ('').
  themeBgColor: isBrandDefaultBg(c.themeBgColor) ? '' : (c.themeBgColor ?? ''),
  themeFont: c.themeFont || '',
  // Key from the raw field, display URL from `*ImageUrl` (feature 007). The logo is not loaded:
  // it is always the brand logo (feature 015, R7).
  topImage: toImageValue(c.topImage, c.topImageUrl),
  bgImage: toImageValue(c.bgImage, c.bgImageUrl),
  bgImageMode: toBgImageMode(c.bgImageMode),
  bgOverlay: toBgOverlay(c.bgOverlay),
  customCss: c.customCss || '',
});

/** Saved campaign → "Configurações" step. */
export const campaignToSettings = (c: CampaignInfo): BuilderSettingsValues => ({
  termsUrl: c.termsUrl || '',
  redirectUrl: c.redirectUrl || '',
  geoCountries: c.geoCountries || '',
  blockVpn: c.blockVpn,
  welcomeEmailEnabled: c.welcomeEmailEnabled,
  welcomeEmailSubject: c.welcomeEmailSubject || '',
  welcomeEmailBody: c.welcomeEmailBody || '',
  gaTrackingId: c.gaTrackingId || '',
  fbPixelId: c.fbPixelId || '',
  tiktokPixelId: c.tiktokPixelId || '',
  gtmId: c.gtmId || '',
});

export interface CampaignToFormStateOptions {
  /** Local key of each prize, called in list order (default: 1, 2, 3…). */
  nextPrizeKey?: () => number;
}

/**
 * Saved campaign + its tasks and prizes (in the saved order) → full builder form state, exactly as
 * the builder loads it in edit mode.
 */
export const campaignToFormState = (
  campaign: CampaignInfo,
  entries: readonly EntryMethod[],
  prizes: readonly PrizeInfo[],
  options: CampaignToFormStateOptions = {},
): CampaignBuilderFormState => {
  let counter = 0;
  const nextPrizeKey = options.nextPrizeKey ?? (() => ++counter);
  return {
    basic: campaignToBasic(campaign),
    login: campaignToLogin(campaign),
    appearance: campaignToAppearance(campaign),
    settings: campaignToSettings(campaign),
    entryItems: entries.map((entry) => toLoadedEntryFormItem(entry, campaign.timezone)),
    prizeItems: prizes.map((prize) => toPrizeFormItem(prize, nextPrizeKey())),
  };
};
