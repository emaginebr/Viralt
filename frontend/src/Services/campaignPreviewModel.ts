import type { CampaignInfo } from '../types/campaign';
import type { PrizeInfo } from '../types/prize';
import type { EntryMethodData } from '../types/campaignEntry';
import type { CampaignBuilderFormState } from '../types/campaignBuilder';
import type { EntryMethodStateResult } from './entryMethodState';
import type { LeaderboardEntry } from './publicService';
import { needsTargetUrl } from './entryMethodValidation';
import {
  INSTAGRAM_POST_TYPES, INSTAGRAM_PROFILE_TYPES, hasExtraField, isInstagramEntryAction, usesBrandProfile,
  type EntryBrandNetwork,
} from './entryActionCatalog';
import { brandTargetUrl } from './brandTarget';
import type { CampaignBrandInfo } from '../types/brand';
import { normalizeHashtags, normalizeInstagramPost, normalizeInstagramProfile } from './instagram';
import { wallTimeToUtcIso } from './calendarLinks';
import { normalizeSurveyForSave } from './entrySurvey';
import { resolveImageSrc } from './imageUrl';
import type { ImageValue } from '../types/image';

/** Status shown by the preview of a campaign not saved yet (2 = Active, as after publishing). */
const PREVIEW_STATUS_ACTIVE = 2;

/** Props of `CampaignPageView` in `mode="preview"` (everything but the mode and the callbacks). */
export interface CampaignPreviewModel {
  campaign: CampaignInfo;
  prizes: PrizeInfo[];
  entryMethods: EntryMethodData[];
  entryStates: Map<number, EntryMethodStateResult>;
  participant: { registered: boolean; totalPoints: number; completedCount: number; referralLink: string | null };
  leaderboard: LeaderboardEntry[];
  pendingMandatory: boolean;
  campaignOpen: boolean;
  /** Campaign primary color (applied by the preview container as the page theme) */
  themePrimaryColor: string | null;
  /** Organizer background (`null` = brand default), applied like on the public page */
  themeBgColor: string | null;
}

/** Brand side of the preview (feature 014): the chosen brand and the network catalog. */
export interface PreviewBrand {
  brand: CampaignBrandInfo | null;
  networks?: readonly EntryBrandNetwork[];
}

const orNull = (value: string): string | null => (value.trim() ? value : null);

/** Display URL of a builder image field: the `url` of the form (upload result or loaded `*Url`). */
const imageSrcOf = (value: ImageValue | null): string | null => (value ? resolveImageSrc(value.url, value.key) : null);

/**
 * Builds the preview of the public page from the builder form, in memory (research R11): no
 * request, nothing saved. Entry actions keep the list order and are `available`, or `locked` when
 * they unlock after some points (the preview shows a new visitor, with 0 points).
 *
 * `base` is the campaign as loaded in edit mode: fields without a form control (video, slug,
 * counters…) come from it. Images and background options always come from the form.
 *
 * `brand` (feature 014): the chosen brand. The logo is the legacy campaign logo or, without it,
 * the brand logo (same rule as the API); "Perfil da marca" tasks show the brand profile/website.
 * Without it the brand of `base` is used.
 */
export const buildPreviewModel = (
  form: CampaignBuilderFormState,
  base: CampaignInfo | null = null,
  brand: PreviewBrand | null = null,
): CampaignPreviewModel => {
  const { basic, login, appearance, settings, entryItems, prizeItems } = form;
  const campaignBrand: CampaignBrandInfo | null = brand ? brand.brand : base?.brand ?? null;
  const networks = brand?.networks ?? [];
  // Legacy campaign logo (kept) or the brand logo.
  const logoUrl = imageSrcOf(appearance.logoImage) ?? campaignBrand?.logoImageUrl ?? null;

  const campaign: CampaignInfo = {
    campaignId: base?.campaignId ?? 0,
    userId: base?.userId ?? 0,
    title: basic.title.trim(),
    description: basic.description,
    startTime: orNull(basic.startTime),
    endTime: orNull(basic.endTime),
    status: base?.status ?? PREVIEW_STATUS_ACTIVE,
    nameRequired: login.nameRequired,
    emailRequired: login.emailRequired,
    phoneRequired: login.phoneRequired,
    minAge: base?.minAge ?? null,
    bgImage: appearance.bgImage?.key ?? '',
    topImage: appearance.topImage?.key ?? '',
    youtubeUrl: base?.youtubeUrl ?? '',
    customCss: appearance.customCss,
    minEntry: base?.minEntry ?? null,
    slug: base?.slug ?? null,
    timezone: orNull(basic.timezone),
    maxEntriesPerUser: base?.maxEntriesPerUser ?? null,
    winnerCount: basic.winnerCount,
    isPublished: true,
    password: orNull(basic.password),
    themePrimaryColor: orNull(appearance.themePrimaryColor),
    themeSecondaryColor: orNull(appearance.themeSecondaryColor),
    themeBgColor: orNull(appearance.themeBgColor),
    themeFont: orNull(appearance.themeFont),
    logoImage: appearance.logoImage?.key ?? null,
    termsUrl: orNull(settings.termsUrl),
    redirectUrl: orNull(settings.redirectUrl),
    welcomeEmailEnabled: settings.welcomeEmailEnabled,
    welcomeEmailSubject: orNull(settings.welcomeEmailSubject),
    welcomeEmailBody: orNull(settings.welcomeEmailBody),
    geoCountries: orNull(settings.geoCountries),
    blockVpn: settings.blockVpn,
    requireEmailVerification: login.requireEmailVerification,
    entryType: basic.entryType,
    totalEntries: base?.totalEntries ?? 0,
    totalParticipants: base?.totalParticipants ?? 0,
    viewCount: base?.viewCount ?? 0,
    gaTrackingId: orNull(settings.gaTrackingId),
    fbPixelId: orNull(settings.fbPixelId),
    tiktokPixelId: orNull(settings.tiktokPixelId),
    gtmId: orNull(settings.gtmId),
    brandId: basic.brandId ?? campaignBrand?.brandId ?? base?.brandId ?? null,
    language: base?.language ?? null,
    // Images are shown by the URL of the form (an upload is reflected at once, FR-004).
    logoImageUrl: logoUrl,
    topImageUrl: imageSrcOf(appearance.topImage),
    bgImageUrl: imageSrcOf(appearance.bgImage),
    bgImageMode: appearance.bgImageMode,
    bgOverlay: appearance.bgOverlay,
    brand: campaignBrand,
  };

  // Unsaved items have no id: negative ids keep the keys and element ids unique.
  const entryMethods: EntryMethodData[] = entryItems.map((item, index): EntryMethodData => {
    const unlockAfterPoints = item.mandatory ? 0 : Math.max(0, Number.isFinite(item.unlockAfterPoints) ? item.unlockAfterPoints : 0);
    const isInstagram = isInstagramEntryAction(item.entryType);
    // Instagram (components.md §37.6): the normalized profile/post at once; no valid target = no link.
    const instagramUrl = !isInstagram
      ? null
      : INSTAGRAM_PROFILE_TYPES.has(item.entryType)
        ? normalizeInstagramProfile(item.targetUrl)
        : INSTAGRAM_POST_TYPES.has(item.entryType) ? normalizeInstagramPost(item.targetUrl)?.url ?? null : null;
    const label = hasExtraField(item.entryType, 'entryLabel')
      ? orNull(isInstagram ? normalizeHashtags(item.entryLabel) : (item.entryLabel ?? '').trim())
      : null;
    // Feature 014 (brands.md §9.6): "Perfil da marca" shows the profile/website of the brand.
    const byBrand = usesBrandProfile(item, networks);
    const url = byBrand
      ? brandTargetUrl(item.entryType, campaignBrand, networks)
      : isInstagram ? instagramUrl : needsTargetUrl(item.entryType) ? orNull(item.targetUrl.trim()) : null;
    return {
      entryMethodId: item.entryId ?? -(index + 1),
      title: item.title.trim(),
      description: null,
      points: Number.isFinite(item.entries) ? item.entries : 0,
      entryType: item.entryType,
      icon: null,
      url,
      useBrandProfile: byBrand || undefined,
      daily: item.daily,
      mandatory: item.mandatory,
      unlockAfterPoints,
      sortOrder: index,
      // Answer actions (feature 008): the form fields are reflected at once. The secret code
      // (`entryValue`) never goes to the preview (§27.8).
      entryLabel: label,
      instructions: hasExtraField(item.entryType, 'instructions') ? orNull((item.instructions ?? '').trim()) : null,
      eventStartAt: hasExtraField(item.entryType, 'eventStartAt') ? wallTimeToUtcIso(item.eventStartAt, basic.timezone) : null,
      eventEndAt: hasExtraField(item.entryType, 'eventEndAt') ? wallTimeToUtcIso(item.eventEndAt, basic.timezone) : null,
      // Level 3 (feature 009, components.md §31.8): limit, minimum and the questions as typed.
      referralLimit: hasExtraField(item.entryType, 'referralLimit') && Number.isFinite(item.referralLimit)
        ? item.referralLimit : null,
      minPreviousCampaigns: hasExtraField(item.entryType, 'minPreviousCampaigns') && Number.isFinite(item.minPreviousCampaigns)
        ? item.minPreviousCampaigns : null,
      survey: hasExtraField(item.entryType, 'survey') ? normalizeSurveyForSave(item.survey) : null,
      // Feature 011: minimum of friends (55).
      minMentions: hasExtraField(item.entryType, 'minMentions') && Number.isFinite(item.minMentions) ? item.minMentions : null,
    };
  });

  const entryStates = new Map<number, EntryMethodStateResult>(
    entryMethods.map((entry): [number, EntryMethodStateResult] => [
      entry.entryMethodId,
      entry.unlockAfterPoints > 0
        ? { state: 'locked', pointsMissing: entry.unlockAfterPoints }
        : { state: 'available', pointsMissing: 0 },
    ]),
  );

  // Same order as the public page (the API sorts the prizes by `sortOrder`; the sort is stable).
  const prizes: PrizeInfo[] = prizeItems.map((prize, index): PrizeInfo => ({
    prizeId: prize.prizeId ?? -(index + 1),
    campaignId: campaign.campaignId,
    title: prize.title,
    description: orNull(prize.description),
    image: prize.image?.key ?? null,
    imageUrl: imageSrcOf(prize.image),
    quantity: prize.quantity,
    prizeType: prize.prizeType,
    couponCode: orNull(prize.couponCode),
    sortOrder: prize.sortOrder,
    minEntriesRequired: prize.minEntriesRequired ?? null,
  })).sort((a, b) => a.sortOrder - b.sortOrder);

  return {
    campaign,
    prizes,
    entryMethods,
    entryStates,
    participant: { registered: false, totalPoints: 0, completedCount: 0, referralLink: null },
    leaderboard: [],
    pendingMandatory: false,
    campaignOpen: true,
    themePrimaryColor: campaign.themePrimaryColor,
    themeBgColor: campaign.themeBgColor,
  };
};

export default buildPreviewModel;
