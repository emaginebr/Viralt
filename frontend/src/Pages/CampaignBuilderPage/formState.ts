import { useCallback, type Dispatch, type SetStateAction } from 'react';
import { DEFAULT_ENTRY_TYPE, ENTRY_TYPE_DRAW } from '../../Components/CampaignStatusBadge';
import { hasEntryMethodErrors, needsTargetUrl } from '../../Services/entryMethodValidation';
import {
  ENTRY_ACTION_TYPE, INSTAGRAM_POST_TYPES, INSTAGRAM_PROFILE_TYPES, hasExtraField,
  isInstagramEntryAction, isMandatoryForbiddenEntryAction, isOnceOnlyEntryAction, usesBrandProfile,
} from '../../Services/entryActionCatalog';
import type { EntryBrandContext } from '../../Services/brandTarget';
import { normalizeHashtags, normalizeInstagramPost, normalizeInstagramProfile } from '../../Services/instagram';
import { wallTimeToUtcIso } from '../../Services/calendarLinks';
import { normalizeSurveyForSave } from '../../Services/entrySurvey';
import { DEFAULT_THEME_PRIMARY_COLOR, DEFAULT_THEME_SECONDARY_COLOR } from '../../Services/campaignFormMapping';
import type { EntryMethodFormItem, EntryMethodInsertInfo } from '../../types/campaignEntry';
import type { ImageValue } from '../../types/image';

// Moved to Services/campaignFormMapping (feature 015); re-exported for the existing imports.
export { toEntryFormItem, toImageValue } from '../../Services/campaignFormMapping';
import { DEFAULT_BG_IMAGE_MODE, DEFAULT_BG_OVERLAY } from '../../types/campaign';
import type {
  BuilderAppearanceValues, BuilderBasicValues, BuilderFieldSetter, BuilderLoginValues, BuilderSettingsValues,
  CampaignBuilderFormState,
} from '../../types/campaignBuilder';

/** Builder steps, in order (contracts/builder-ui.md §1). */
export const BUILDER_STEPS = ['basic', 'entries', 'prizes', 'login', 'appearance', 'settings', 'review'] as const;
export type BuilderStepId = (typeof BUILDER_STEPS)[number];

/** Optional steps: "Opcional" badge, never an error and never blocking "Próximo". */
export const OPTIONAL_STEPS: ReadonlySet<string> = new Set<BuilderStepId>(['login', 'appearance', 'settings']);

export const DEFAULT_BASIC: BuilderBasicValues = {
  // Feature 014: chosen in the "Básico" step (auto-selected with one brand or `?brandId=`).
  brandId: null,
  title: '',
  description: '',
  startTime: '',
  endTime: '',
  timezone: '',
  // New campaign: 1 = Sorteio (database default).
  entryType: DEFAULT_ENTRY_TYPE,
  winnerCount: 1,
  password: '',
};

/** Default of the optional "Login" step: name and e-mail required, no e-mail verification. */
export const DEFAULT_LOGIN: BuilderLoginValues = {
  nameRequired: true,
  emailRequired: true,
  phoneRequired: false,
  requireEmailVerification: false,
};

export const DEFAULT_APPEARANCE: BuilderAppearanceValues = {
  // Brand magenta (theme.css `--color-primary`): a new campaign starts with the brand look.
  themePrimaryColor: DEFAULT_THEME_PRIMARY_COLOR,
  themeSecondaryColor: DEFAULT_THEME_SECONDARY_COLOR,
  // '' = "Padrão da marca": no organizer background (campaignTheme.isBrandDefaultBg).
  themeBgColor: '',
  themeFont: '',
  topImage: null,
  bgImage: null,
  bgImageMode: DEFAULT_BG_IMAGE_MODE,
  bgOverlay: DEFAULT_BG_OVERLAY,
  customCss: '',
};

/** Builder image field → value sent to the API: only the key (or the unchanged legacy link), or ''. */
export const imageKeyOf = (value: ImageValue | null | undefined): string => value?.key ?? '';

export const DEFAULT_SETTINGS: BuilderSettingsValues = {
  termsUrl: '',
  redirectUrl: '',
  geoCountries: '',
  blockVpn: false,
  welcomeEmailEnabled: false,
  welcomeEmailSubject: '',
  welcomeEmailBody: '',
  gaTrackingId: '',
  fbPixelId: '',
  tiktokPixelId: '',
  gtmId: '',
};

/** Something that blocks publishing, with the step that fixes it (contracts/builder-ui.md §1). */
export interface ReviewPending {
  /** i18n: `campaignBuilder.review.pending.<key>` */
  key: 'brand' | 'title' | 'entriesMissing' | 'entriesInvalid' | 'prizesMissing';
  step: BuilderStepId;
}

/**
 * Pendencies that block publishing: no brand (feature 014), empty title, no entry action, an
 * invalid entry action (with the brand rules when `brand` is given) and, for a draw ("Sorteio"),
 * no prize. Optional steps never add a pendency.
 */
export const getReviewPendings = (
  form: Pick<CampaignBuilderFormState, 'basic' | 'entryItems' | 'prizeItems'>,
  brand?: EntryBrandContext,
): ReviewPending[] => {
  const pendings: ReviewPending[] = [];
  if (!form.basic.brandId) pendings.push({ key: 'brand', step: 'basic' });
  if (!form.basic.title.trim()) pendings.push({ key: 'title', step: 'basic' });
  if (form.entryItems.length === 0) pendings.push({ key: 'entriesMissing', step: 'entries' });
  else if (hasEntryMethodErrors(form.entryItems, { campaignEndTime: form.basic.endTime, brand })) pendings.push({ key: 'entriesInvalid', step: 'entries' });
  if (form.basic.entryType === ENTRY_TYPE_DRAW && form.prizeItems.length === 0) {
    pendings.push({ key: 'prizesMissing', step: 'prizes' });
  }
  return pendings;
};

/**
 * `targetUrl` sent for an Instagram task: the normalized profile / post when it is valid, otherwise
 * the text as typed (the API answers with the precise message), or null when empty.
 */
const instagramTargetUrl = (item: EntryMethodFormItem): string | null => {
  const raw = item.targetUrl.trim();
  if (!raw) return null;
  if (INSTAGRAM_PROFILE_TYPES.has(item.entryType)) return normalizeInstagramProfile(raw) ?? raw;
  if (INSTAGRAM_POST_TYPES.has(item.entryType)) return normalizeInstagramPost(raw)?.url ?? raw;
  return raw;
};

const trimmedOrNull = (value: string | undefined): string | null => {
  const trimmed = (value ?? '').trim();
  return trimmed ? trimmed : null;
};

/**
 * Builder item → REST body (`sortOrder` = position in the list). Each type sends only its own
 * fields (the others go as `null`); the secret code goes as typed (validated without spaces at the
 * ends) and the event dates as UTC. Level 3: referral limit, minimum of campaigns and the survey
 * (text questions with `options: []`).
 */
export const toEntryPayload = (
  item: EntryMethodFormItem,
  campaignId: number,
  sortOrder: number,
  timezone: string,
): EntryMethodInsertInfo => {
  const mandatory = isMandatoryForbiddenEntryAction(item.entryType) ? false : item.mandatory;
  const isInstagram = isInstagramEntryAction(item.entryType);
  // Feature 014: "Perfil da marca" sends no link (the API resolves it from the brand).
  const byBrand = usesBrandProfile(item);
  const targetUrl = !needsTargetUrl(item.entryType) || byBrand
    ? null
    : isInstagram ? instagramTargetUrl(item) : trimmedOrNull(item.targetUrl);
  // Hashtags (57) go with single spaces; the keyword (54) and the other labels trimmed.
  const entryLabel = !hasExtraField(item.entryType, 'entryLabel')
    ? null
    : item.entryType === ENTRY_ACTION_TYPE.INSTAGRAM_PUBLISH_POST
      ? normalizeHashtags(item.entryLabel) || null
      : trimmedOrNull(item.entryLabel);
  return {
    campaignId,
    entryType: item.entryType,
    title: item.title.trim(),
    entries: item.entries,
    daily: isOnceOnlyEntryAction(item.entryType) ? false : item.daily,
    mandatory,
    unlockAfterPoints: mandatory ? 0 : item.unlockAfterPoints,
    sortOrder,
    targetUrl,
    // Empty: the API fills the icon of the type (`visit-page`).
    icon: null,
    entryLabel,
    entryValue: hasExtraField(item.entryType, 'entryValue') && item.entryValue ? item.entryValue : null,
    instructions: hasExtraField(item.entryType, 'instructions') ? trimmedOrNull(item.instructions) : null,
    eventStartAt: hasExtraField(item.entryType, 'eventStartAt') ? wallTimeToUtcIso(item.eventStartAt, timezone) : null,
    eventEndAt: hasExtraField(item.entryType, 'eventEndAt') ? wallTimeToUtcIso(item.eventEndAt, timezone) : null,
    referralLimit: hasExtraField(item.entryType, 'referralLimit') && Number.isFinite(item.referralLimit)
      ? item.referralLimit : null,
    minPreviousCampaigns: hasExtraField(item.entryType, 'minPreviousCampaigns') && Number.isFinite(item.minPreviousCampaigns)
      ? item.minPreviousCampaigns : null,
    survey: hasExtraField(item.entryType, 'survey') ? normalizeSurveyForSave(item.survey) : null,
    // Feature 011: `minMentions` only on 55 (null elsewhere, as the server stores it).
    minMentions: hasExtraField(item.entryType, 'minMentions') && Number.isFinite(item.minMentions)
      ? item.minMentions : null,
    useBrandProfile: byBrand,
  };
};

/** Stable setter of one field of a step's values (`setBasic` → `setField('title', 'x')`). */
export const useFieldSetter = <T extends object>(setValues: Dispatch<SetStateAction<T>>): BuilderFieldSetter<T> =>
  useCallback(
    <K extends keyof T>(field: K, value: T[K]) => setValues((prev) => ({ ...prev, [field]: value })),
    [setValues],
  );
