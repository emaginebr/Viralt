/** Brand Types — brands of the organizer (feature 014, contracts/api-brands.md, base `api/Brand`) */
import type { AccessInfo, OwnerInfo } from './access';

/** Network of a profile (Viralt.DTO.Brand.BrandNetwork): 1–27 social networks, 99 = extra link. */
export const BRAND_NETWORK_LINK = 99;

/** Extra links (network 99) allowed per brand. */
export const BRAND_MAX_LINKS = 10;
/** Maximum length of the brand name. */
export const BRAND_NAME_MAX = 120;
/** Maximum length of the website. */
export const BRAND_WEBSITE_MAX = 500;
/** Maximum length of the contact e-mail. */
export const BRAND_EMAIL_MAX = 260;
/** Maximum length of the label of an extra link. */
export const BRAND_LINK_LABEL_MAX = 80;
/**
 * Feature 017: the brand limit comes from the plan (`max` of `api/Brand/list`, null = unlimited).
 * Until `list` answers nothing is assumed (null).
 */
export const BRAND_DEFAULT_MAX: number | null = null;

/** Codes of the refusals of `api/Brand/*` (Viralt.DTO.Brand.BrandCodes) plus `EMAIL_NOT_CONFIRMED`. */
export type BrandErrorCode =
  | 'BRAND_REQUIRED'
  | 'BRAND_NOT_FOUND'
  | 'BRAND_HAS_CAMPAIGNS'
  | 'BRAND_CHANGE_NOT_ALLOWED'
  | 'BRAND_PROFILE_MISSING'
  | 'BRAND_PROFILE_IN_USE'
  | 'URL_NOT_FROM_BRAND'
  | 'INVALID_BRAND_PROFILE'
  | 'EMAIL_NOT_CONFIRMED';

/** Social profile (one per network) or extra link (network 99, `label` required). */
export interface BrandProfileInfo {
  /** 1–27, or 99 (extra link). */
  network: number;
  url: string;
  /** Required for extra links (1–80 characters); null for the networks. */
  label: string | null;
}

/** Brand as returned by `api/Brand` (Viralt.DTO.Brand.BrandInfo). */
export interface BrandInfo {
  brandId: number;
  name: string;
  /** Generated from the name, unique per organizer. */
  slug: string | null;
  /** Stored key (`campaigns/{userId}/{guid}.{ext}`) or null. */
  logoImage: string | null;
  /** Public URL of `logoImage`, or null. */
  logoImageUrl: string | null;
  websiteUrl: string | null;
  contactEmail: string | null;
  /** Shows `contactEmail` on the public page of the campaigns. */
  showContactEmail: boolean;
  /** Networks and extra links, in the saved order. */
  profiles: BrandProfileInfo[];
  /** Campaigns of the brand (any status). */
  campaignCount: number;
  /** UTC, serialized without zone designator. */
  createdAt: string;
  updatedAt: string | null;
  /** Feature 016: owner of the brand (team brands come from other owners). Missing = the user. */
  owner?: OwnerInfo | null;
  /** Feature 016: role of the user on the brand. Missing = owner. */
  access?: AccessInfo;
}

/** Body of `POST api/Brand/insert` (no `brandId`). `profiles` is the complete list. */
export interface BrandInsertInfo {
  name: string;
  /** Key returned by `POST api/image/campaign`; empty/null clears the logo. */
  logoImage: string | null;
  websiteUrl: string | null;
  contactEmail: string | null;
  showContactEmail: boolean;
  profiles: BrandProfileInfo[];
}

/** Body of `POST api/Brand/update`: every field, the profiles replace the stored ones. */
export interface BrandUpdateInfo extends BrandInsertInfo {
  brandId: number;
}

/** One network of the catalog (`GET api/Brand/networks`, research R2). */
export interface BrandNetworkInfo {
  network: number;
  name: string;
  /** Accepted hosts (subdomains included); empty for the extra link (99). */
  domains: string[];
  /** Entry action types bound to the network. */
  entryTypes: number[];
  /** True when a content link contains the profile (must start with it). */
  contentUrlHasProfile: boolean;
}

/** Answer of `GET api/Brand/list`. */
export interface BrandListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  brands: BrandInfo[];
  /** Brands the organizer has. */
  count: number;
  /** Feature 017: brand limit of the account plan; null = unlimited. */
  max: number | null;
}

/** Answer of `get`, `insert` and `update`. */
export interface BrandGetResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  brand: BrandInfo | null;
}

/** Answer of `GET api/Brand/networks`. */
export interface BrandNetworksResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  networks: BrandNetworkInfo[];
}

/** Answer of `DELETE api/Brand/delete/{id}`. */
export interface BrandStatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/**
 * Brand of a campaign (feature 014, US2). REST `api/Campaign/*` sends `{ brandId, name, logoImageUrl }`;
 * GraphQL (public, admin and widget share the type) adds the website, the public e-mail (null when
 * the brand did not authorize it) and the profiles.
 */
export interface CampaignBrandInfo {
  brandId: number;
  name: string;
  logoImageUrl: string | null;
  websiteUrl?: string | null;
  /** Only when the brand shows it on the public page (`showContactEmail`). */
  contactEmail?: string | null;
  /** Networks (1–27) and extra links (99), in the saved order. */
  profiles?: BrandProfileInfo[];
}

/** Brand data the task rules need (a `BrandInfo` or a `CampaignBrandInfo` fits). */
export interface BrandTargetBrand {
  name: string;
  websiteUrl?: string | null;
  profiles?: readonly BrandProfileInfo[];
}

/** Campaign that blocks the removal of a profile (409 `BRAND_PROFILE_IN_USE`). */
export interface BrandCampaignRef {
  campaignId: number;
  title: string;
}
