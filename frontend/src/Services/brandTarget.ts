/**
 * Brand side of the campaign (feature 014, US2/US3, docs/design/brands.md §6–§10): the brand of a
 * campaign as the pages read it, the URL a "Perfil da marca" task resolves to and the local check of
 * a content link. The API stays the authority (`BRAND_PROFILE_MISSING`, `URL_NOT_FROM_BRAND`).
 */
import {
  BRAND_NETWORK_LINK,
  type BrandInfo,
  type BrandNetworkInfo,
  type BrandProfileInfo,
  type BrandTargetBrand,
  type CampaignBrandInfo,
} from '../types/brand';
import {
  brandTargetMode,
  entryTypeBrandNetwork,
  type EntryBrandNetwork,
} from './entryActionCatalog';
import { brandUrlHost, isUrlOfDomains } from './brandNetworkCatalog';

/** Router basename (`VITE_SITE_BASENAME`) without the trailing slash ("/" → ""). */
const BASENAME = (import.meta.env.VITE_SITE_BASENAME ?? '').replace(/\/+$/, '');

/**
 * Href of a brand page opened in a new tab from the builder (it keeps the form in memory):
 * `/brands/new?from=builder`, `/brands/{id}?from=builder[&add={network}]`.
 */
export const brandPageHref = (brandId: number | null, add?: number | null): string => {
  const path = brandId ? `/brands/${brandId}` : '/brands/new';
  const query = add ? `?from=builder&add=${add}` : '?from=builder';
  return `${BASENAME}${path}${query}`;
};

/** Href of the brand list (`/brands`), outside the router (new tab). */
export const brandListHref = (): string => `${BASENAME}/brands`;

/** Brand side of the task rules: the chosen brand (null = none) and the network catalog. */
export interface EntryBrandContext {
  brand: BrandTargetBrand | null;
  networks: readonly EntryBrandNetwork[];
}

/**
 * What the "Como pontuar" step knows about the brand (passed by the builder; without it the step
 * works as before feature 014, with free links).
 */
export interface EntryBrandState {
  /** Chosen brand with its profiles; null = no brand chosen yet. */
  brand: (BrandTargetBrand & { brandId: number; logoImageUrl?: string | null }) | null;
  /** False while the brand data is unknown (list loading): the brand rules wait. */
  ready: boolean;
  networks: readonly BrandNetworkInfo[];
  /** Reloads the brand (after editing it in another tab). */
  onRefresh?: () => void;
  refreshing?: boolean;
  /** Goes to the "Básico" step (no brand chosen). */
  onGoToBasic?: () => void;
}

/** Validation context of a brand state (undefined while the brand data is unknown). */
export const toEntryBrandContext = (state: EntryBrandState | undefined): EntryBrandContext | undefined =>
  state && state.ready ? { brand: state.brand, networks: state.networks } : undefined;

/** Social profiles (1–27) of a brand, in the saved order. */
export const brandSocialProfiles = (brand: BrandTargetBrand | null | undefined): BrandProfileInfo[] =>
  (brand?.profiles ?? []).filter((profile) => profile.network !== BRAND_NETWORK_LINK && !!profile.url);

/** Extra links (99) of a brand. */
export const brandExtraLinks = (brand: BrandTargetBrand | null | undefined): BrandProfileInfo[] =>
  (brand?.profiles ?? []).filter((profile) => profile.network === BRAND_NETWORK_LINK && !!profile.url);

/** URL of the brand profile of a network, or null. */
export const brandProfileUrl = (brand: BrandTargetBrand | null | undefined, network: number | null): string | null => {
  if (!brand || network === null) return null;
  return brandSocialProfiles(brand).find((profile) => profile.network === network)?.url ?? null;
};

/**
 * URL a "Perfil da marca" task uses: the website (type 1) or the profile of its network; null when
 * the brand does not have it (the API refuses with `BRAND_PROFILE_MISSING`).
 */
export const brandTargetUrl = (
  entryType: number,
  brand: BrandTargetBrand | null | undefined,
  networks: readonly EntryBrandNetwork[] = [],
): string | null => {
  if (!brand) return null;
  const mode = brandTargetMode(entryType, networks);
  if (mode === 'site') return brand.websiteUrl?.trim() || null;
  if (mode === 'network' || mode === 'forcedProfile' || mode === 'instagramPost') {
    return brandProfileUrl(brand, entryTypeBrandNetwork(entryType, networks));
  }
  return null;
};

/** `host/path` in lower case, without scheme, `www.`/`m.` and the trailing slash. */
const comparableUrl = (value: string): string | null => {
  try {
    const url = new URL(value.trim());
    const host = url.hostname.toLowerCase().replace(/^(www|m)\./, '');
    const path = url.pathname.replace(/\/+$/, '').toLowerCase();
    return `${host}${path}`;
  } catch {
    return null;
  }
};

/** Whether `url` is the profile or inside it (`instagram.com/pontua` accepts `…/pontua/reel/1`). */
export const isUrlInsideProfile = (url: string, profile: string): boolean => {
  const target = comparableUrl(url);
  const base = comparableUrl(profile);
  if (!target || !base) return true;
  return target === base || target.startsWith(`${base}/`);
};

/** Whether the host of `url` is the host of `other` or a subdomain of it. */
const sameSite = (url: string, other: string): boolean => {
  const host = brandUrlHost(url);
  const base = brandUrlHost(other);
  if (!host || !base) return false;
  return host === base || host.endsWith(`.${base}`);
};

/**
 * Local check of a content link against the brand (brands.md §9.2/§9.4). Answers true whenever it
 * cannot decide (URL not parseable, network without known domains), so it never blocks more than
 * the server.
 */
export const isContentUrlFromBrand = (
  entryType: number,
  url: string,
  brand: BrandTargetBrand,
  networks: readonly EntryBrandNetwork[] = [],
): boolean => {
  if (!brandUrlHost(url)) return true;
  const mode = brandTargetMode(entryType, networks);
  if (mode === 'network' || mode === 'instagramPost') {
    const network = entryTypeBrandNetwork(entryType, networks);
    const info = networks.find((item) => item.network === network);
    if (!info || info.domains.length === 0) return true;
    if (!isUrlOfDomains(url, [...info.domains])) return false;
    const profile = brandProfileUrl(brand, network);
    return info.contentUrlHasProfile && profile ? isUrlInsideProfile(url, profile) : true;
  }
  if (mode === 'site' || mode === 'siteOrLink') {
    const allowed = [brand.websiteUrl ?? '', ...brandExtraLinks(brand).map((link) => link.url)].filter((item) => !!item.trim());
    if (allowed.length === 0) return false;
    return allowed.some((item) => sameSite(url, item));
  }
  return true;
};

/** Host of the brand website without `www.` (for the hints), or null. */
export const brandSiteHost = (brand: BrandTargetBrand | null | undefined): string | null => brandUrlHost(brand?.websiteUrl);

/** `host/path` of a URL for the summaries ("instagram.com/pontua"), or the text as is. */
export const displayUrl = (value: string): string => {
  try {
    const url = new URL(value.trim());
    const host = url.hostname.replace(/^www\./, '');
    return `${host}${url.pathname.replace(/\/+$/, '')}${url.search}`;
  } catch {
    return value.trim();
  }
};

/**
 * Brand as the public page reads it, from an organizer brand (builder preview): the e-mail only
 * when the brand shows it, like the API.
 */
export const campaignBrandFromBrand = (brand: BrandInfo): CampaignBrandInfo => ({
  brandId: brand.brandId,
  name: brand.name,
  logoImageUrl: brand.logoImageUrl,
  websiteUrl: brand.websiteUrl,
  contactEmail: brand.showContactEmail ? brand.contactEmail : null,
  profiles: brand.profiles,
});

/**
 * Brand of a campaign in GraphQL (feature 014, shared by the admin, public and widget queries):
 * `contactEmail` is null when the brand did not authorize showing it.
 */
export const CAMPAIGN_BRAND_FIELDS = `
    brandId
    name
    logoImageUrl
    websiteUrl
    contactEmail
    profiles {
      network
      url
      label
    }
`;

/**
 * Brand summary of a campaign in GraphQL for paginated lists: name and logo only. The nested
 * `profiles` list multiplies the HotChocolate field cost per item (HC0047 over 1000 with 50 items),
 * so lists never ask it. `toCampaignBrand` keeps `websiteUrl`/`contactEmail`/`profiles` undefined.
 */
export const CAMPAIGN_BRAND_SUMMARY_FIELDS = `
    brandId
    name
    logoImageUrl
`;

/** Raw brand of a campaign (REST or GraphQL): tolerates missing fields; null when absent. */
interface CampaignBrandBody {
  brandId?: unknown;
  name?: unknown;
  logoImageUrl?: unknown;
  websiteUrl?: unknown;
  contactEmail?: unknown;
  profiles?: unknown;
}

const stringOrNull = (value: unknown): string | null => (typeof value === 'string' && value.trim() ? value : null);

const toProfiles = (value: unknown): BrandProfileInfo[] => {
  if (!Array.isArray(value)) return [];
  return value
    .filter((item): item is { network?: unknown; url?: unknown; label?: unknown } => !!item && typeof item === 'object')
    .filter((item) => typeof item.network === 'number' && typeof item.url === 'string' && !!item.url)
    .map((item) => ({ network: item.network as number, url: item.url as string, label: stringOrNull(item.label) }));
};

/**
 * Normalizes the `brand` of a campaign. `fallbackBrandId` is used when the payload has no
 * `brandId` (the campaign one). Optional fields stay `undefined` when the payload does not have them.
 */
export const toCampaignBrand = (value: unknown, fallbackBrandId: number | null = null): CampaignBrandInfo | null => {
  if (!value || typeof value !== 'object') return null;
  const body = value as CampaignBrandBody;
  const brandId = typeof body.brandId === 'number' ? body.brandId : fallbackBrandId;
  const name = typeof body.name === 'string' ? body.name : '';
  if (brandId === null && !name) return null;
  const brand: CampaignBrandInfo = {
    brandId: brandId ?? 0,
    name,
    logoImageUrl: stringOrNull(body.logoImageUrl),
  };
  if ('websiteUrl' in body) brand.websiteUrl = stringOrNull(body.websiteUrl);
  if ('contactEmail' in body) brand.contactEmail = stringOrNull(body.contactEmail);
  if ('profiles' in body) brand.profiles = toProfiles(body.profiles);
  return brand;
};

/** Whether the public brand card has something besides the name and logo (brands.md §10.2). */
export const hasBrandPublicDetails = (brand: CampaignBrandInfo | null | undefined): boolean =>
  !!brand && (!!brand.websiteUrl || !!brand.contactEmail || (brand.profiles ?? []).some((profile) => !!profile.url));
