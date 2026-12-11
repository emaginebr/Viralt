/** Campaign Types — Types for the campaign system */

import type { EntryMethod } from './campaignEntry';
import type { CampaignBrandInfo } from './brand';

/** How the background image is shown (`campaigns.bg_image_mode`, feature 007). */
export const BG_IMAGE_MODE = { COVER: 1, TILE: 2, FIXED: 3 } as const;
export type BgImageMode = (typeof BG_IMAGE_MODE)[keyof typeof BG_IMAGE_MODE];
/** Default mode: Cover. */
export const DEFAULT_BG_IMAGE_MODE: BgImageMode = BG_IMAGE_MODE.COVER;

/** Layer over the background image (`campaigns.bg_overlay`, feature 007). */
export const BG_OVERLAY = { NONE: 0, LIGHT: 1, MEDIUM: 2, STRONG: 3 } as const;
export type BgOverlay = (typeof BG_OVERLAY)[keyof typeof BG_OVERLAY];
/** Default layer: Medium. */
export const DEFAULT_BG_OVERLAY: BgOverlay = BG_OVERLAY.MEDIUM;

/** A stored mode (any number) → a known mode; unknown values fall back to Cover. */
export const toBgImageMode = (value: number | null | undefined): BgImageMode =>
  value === BG_IMAGE_MODE.TILE || value === BG_IMAGE_MODE.FIXED ? (value as BgImageMode) : BG_IMAGE_MODE.COVER;

/** A stored layer (any number) → a known layer; unknown values fall back to Medium. */
export const toBgOverlay = (value: number | null | undefined): BgOverlay =>
  value === BG_OVERLAY.NONE || value === BG_OVERLAY.LIGHT || value === BG_OVERLAY.STRONG
    ? (value as BgOverlay)
    : BG_OVERLAY.MEDIUM;

/** Main campaign information */
export interface CampaignInfo {
  campaignId: number;
  userId: number;
  title: string;
  description: string;
  startTime: string | null;
  endTime: string | null;
  status: number;
  nameRequired: boolean;
  emailRequired: boolean;
  phoneRequired: boolean;
  minAge: number | null;
  bgImage: string;
  topImage: string;
  youtubeUrl: string;
  customCss: string;
  minEntry: number | null;
  slug: string | null;
  timezone: string | null;
  maxEntriesPerUser: number | null;
  winnerCount: number | null;
  isPublished: boolean;
  password: string | null;
  themePrimaryColor: string | null;
  themeSecondaryColor: string | null;
  themeBgColor: string | null;
  themeFont: string | null;
  logoImage: string | null;
  termsUrl: string | null;
  redirectUrl: string | null;
  welcomeEmailEnabled: boolean;
  welcomeEmailSubject: string | null;
  welcomeEmailBody: string | null;
  geoCountries: string | null;
  blockVpn: boolean;
  requireEmailVerification: boolean;
  entryType: number | null;
  totalEntries: number;
  totalParticipants: number;
  viewCount: number;
  gaTrackingId: string | null;
  fbPixelId: string | null;
  tiktokPixelId: string | null;
  gtmId: string | null;
  brandId: number | null;
  language: string | null;
  /**
   * Read-only (feature 007): public URL resolved by the API from `logoImage` (platform key or legacy
   * link); `null` when there is no image. Use it (not the raw field) as `src`. Optional because the
   * builder preview and older payloads may not carry it (see `Services/imageUrl.ts`).
   */
  logoImageUrl?: string | null;
  /** Read-only: URL resolved from `topImage` (cover). */
  topImageUrl?: string | null;
  /** Read-only: URL resolved from `bgImage` (page background). */
  bgImageUrl?: string | null;
  /** Background mode: 1 Cover (default), 2 Tile, 3 Fixed. Optional on older payloads. */
  bgImageMode?: number | null;
  /** Layer over the background: 0 None, 1 Light, 2 Medium (default), 3 Strong. */
  bgOverlay?: number | null;
  /**
   * Read-only (feature 014): brand of the campaign; `null` only for legacy data. REST carries
   * `{ brandId, name, logoImageUrl }`, GraphQL also the site, the public e-mail and the profiles.
   */
  brand?: CampaignBrandInfo | null;
  /**
   * Read-only, REST only (feature 014): false once the campaign was published or has participants
   * (a brand change is refused with 409 `BRAND_CHANGE_NOT_ALLOWED`). Missing = true.
   */
  canChangeBrand?: boolean;
}

/** Data required to create a new campaign (no ID) */
export interface CampaignInsertInfo {
  userId: number;
  title: string;
  description: string;
  startTime: string | null;
  endTime: string | null;
  status: number;
  nameRequired: boolean;
  emailRequired: boolean;
  phoneRequired: boolean;
  minAge: number | null;
  /** Platform key, unchanged legacy link or '' (a new link is refused by the API). */
  bgImage: string;
  /** Platform key, unchanged legacy link or '' (a new link is refused by the API). */
  topImage: string;
  youtubeUrl: string;
  customCss: string;
  minEntry: number | null;
  slug: string | null;
  timezone: string | null;
  maxEntriesPerUser: number | null;
  winnerCount: number | null;
  isPublished: boolean;
  password: string | null;
  themePrimaryColor: string | null;
  themeSecondaryColor: string | null;
  themeBgColor: string | null;
  themeFont: string | null;
  /** Platform key, unchanged legacy link or '' (a new link is refused by the API). */
  logoImage: string | null;
  termsUrl: string | null;
  redirectUrl: string | null;
  welcomeEmailEnabled: boolean;
  welcomeEmailSubject: string | null;
  welcomeEmailBody: string | null;
  geoCountries: string | null;
  blockVpn: boolean;
  requireEmailVerification: boolean;
  entryType: number | null;
  gaTrackingId: string | null;
  fbPixelId: string | null;
  tiktokPixelId: string | null;
  gtmId: string | null;
  /** Required on insert (400 `BRAND_REQUIRED`); another owner's brand → 404 `BRAND_NOT_FOUND`. */
  brandId: number | null;
  language: string | null;
  /**
   * Always sent: the update overwrites the whole row, so a missing value would reset it to the
   * DTO default (1 Cover / 2 Medium).
   */
  bgImageMode: number;
  bgOverlay: number;
}

/**
 * Data required to update an existing campaign (includes ID).
 * The backend overwrites the whole row, so the counters must be sent back unchanged.
 */
export interface CampaignUpdateInfo extends CampaignInsertInfo {
  campaignId: number;
  totalEntries?: number;
  totalParticipants?: number;
  viewCount?: number;
}

/** Campaign list API result */
export interface CampaignListResult {
  campaigns: CampaignInfo[];
  /** Total available on the server (GraphQL offset paging) */
  totalCount?: number;
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** Campaign get API result */
export interface CampaignGetResult {
  campaign: CampaignInfo | null;
  /**
   * Entry actions of the campaign ordered by `sortOrder`. Filled by `campaignService.getById`
   * (admin `campaignById { campaignEntries }`); absent on insert/update/getBySlug.
   */
  entryMethods?: EntryMethod[];
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** `campaignService.getById` result: always carries `entryMethods` (empty when not found). */
export interface CampaignDetailResult extends CampaignGetResult {
  entryMethods: EntryMethod[];
}

/** Status-only result (reuse from user types if preferred) */
export interface StatusResult {
  sucesso: boolean;
  mensagem: string;
  erros: string[] | null;
}
