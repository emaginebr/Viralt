/** Campaign Types — Types for the campaign system */

import type { EntryMethod } from './campaignEntry';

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
  gaTrackingId: string | null;
  fbPixelId: string | null;
  tiktokPixelId: string | null;
  gtmId: string | null;
  brandId: number | null;
  language: string | null;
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
