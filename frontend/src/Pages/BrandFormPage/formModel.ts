import type { TFunction } from 'i18next';
import { brandNetworkName } from '../../Components/BrandNetworkTile';
import { isHttpUrl, isUrlOfDomains } from '../../Services/brandNetworkCatalog';
import {
  BRAND_EMAIL_MAX,
  BRAND_LINK_LABEL_MAX,
  BRAND_NAME_MAX,
  BRAND_NETWORK_LINK,
  BRAND_WEBSITE_MAX,
  type BrandInfo,
  type BrandInsertInfo,
  type BrandNetworkInfo,
  type BrandProfileInfo,
} from '../../types/brand';
import type { ImageValue } from '../../types/image';

/** Social profile row of the form (one per network). */
export interface ProfileRow {
  rowId: string;
  network: number;
  url: string;
}

/** Extra link row of the form (network 99). */
export interface LinkRow {
  rowId: string;
  label: string;
  url: string;
}

export interface BrandFormState {
  name: string;
  logo: ImageValue | null;
  websiteUrl: string;
  contactEmail: string;
  showContactEmail: boolean;
  profiles: ProfileRow[];
  links: LinkRow[];
}

/** Errors by field id. */
export type BrandFormErrors = Record<string, string>;

export const FIELD_NAME = 'brand-name';
export const FIELD_WEBSITE = 'brand-website';
export const FIELD_EMAIL = 'brand-email';
export const profileFieldId = (rowId: string): string => `brand-profile-${rowId}`;
export const linkLabelFieldId = (rowId: string): string => `brand-link-${rowId}-label`;
export const linkUrlFieldId = (rowId: string): string => `brand-link-${rowId}-url`;

let rowSequence = 0;
/** Unique, stable row id (keys and field ids). */
export const nextRowId = (): string => {
  rowSequence += 1;
  return `r${rowSequence}`;
};

export const emptyBrandForm = (): BrandFormState => ({
  name: '',
  logo: null,
  websiteUrl: '',
  contactEmail: '',
  showContactEmail: false,
  profiles: [],
  links: [],
});

/** Rows of a list of profiles (as saved by the API). */
export const rowsFromProfiles = (profiles: BrandProfileInfo[]): Pick<BrandFormState, 'profiles' | 'links'> => ({
  profiles: profiles
    .filter((profile) => profile.network !== BRAND_NETWORK_LINK)
    .map((profile) => ({ rowId: nextRowId(), network: profile.network, url: profile.url })),
  links: profiles
    .filter((profile) => profile.network === BRAND_NETWORK_LINK)
    .map((profile) => ({ rowId: nextRowId(), label: profile.label ?? '', url: profile.url })),
});

/** Form state of a brand loaded from the API. */
export const formFromBrand = (brand: BrandInfo): BrandFormState => ({
  name: brand.name,
  logo: brand.logoImage ? { key: brand.logoImage, url: brand.logoImageUrl } : null,
  websiteUrl: brand.websiteUrl ?? '',
  contactEmail: brand.contactEmail ?? '',
  showContactEmail: brand.showContactEmail && !!brand.contactEmail,
  ...rowsFromProfiles(brand.profiles),
});

/** Body of insert/update (profiles first, then the extra links). */
export const toSaveInfo = (form: BrandFormState): BrandInsertInfo => ({
  name: form.name.trim(),
  logoImage: form.logo?.key ?? null,
  websiteUrl: form.websiteUrl.trim() || null,
  contactEmail: form.contactEmail.trim() || null,
  showContactEmail: !!form.contactEmail.trim() && form.showContactEmail,
  profiles: [
    ...form.profiles.map((row): BrandProfileInfo => ({ network: row.network, url: row.url.trim(), label: null })),
    ...form.links.map((row): BrandProfileInfo => ({
      network: BRAND_NETWORK_LINK, url: row.url.trim(), label: row.label.trim(),
    })),
  ],
});

const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

export const validateName = (t: TFunction, value: string): string | null => {
  const text = value.trim();
  if (!text || text.length > BRAND_NAME_MAX) return t('brands.form.nameRequired');
  return null;
};

export const validateWebsite = (t: TFunction, value: string): string | null => {
  const text = value.trim();
  if (!text) return null;
  return isHttpUrl(text) && text.length <= BRAND_WEBSITE_MAX ? null : t('brands.form.websiteInvalid');
};

export const validateEmail = (t: TFunction, value: string): string | null => {
  const text = value.trim();
  if (!text) return null;
  return EMAIL_PATTERN.test(text) && text.length <= BRAND_EMAIL_MAX ? null : t('brands.form.contactEmailInvalid');
};

export const validateProfile = (t: TFunction, row: ProfileRow, catalog: BrandNetworkInfo[]): string | null => {
  const text = row.url.trim();
  if (!text) return t('brands.form.profiles.required');
  const info = catalog.find((item) => item.network === row.network);
  const domains = info?.domains ?? [];
  if (!isUrlOfDomains(text, domains)) {
    return t('brands.form.profiles.wrongDomain', {
      network: brandNetworkName(t, row.network, info?.name),
      domains: domains.length > 0 ? domains.join(', ') : 'https://',
    });
  }
  return null;
};

export const validateLinkLabel = (t: TFunction, value: string): string | null => {
  const text = value.trim();
  return !text || text.length > BRAND_LINK_LABEL_MAX ? t('brands.form.links.labelRequired') : null;
};

export const validateLinkUrl = (t: TFunction, value: string): string | null =>
  (isHttpUrl(value.trim()) ? null : t('brands.form.links.urlInvalid'));

/** Every error of the form, in the visual order (the first one gets the focus). */
export const validateBrandForm = (t: TFunction, form: BrandFormState, catalog: BrandNetworkInfo[]): BrandFormErrors => {
  const errors: BrandFormErrors = {};
  const put = (id: string, message: string | null) => {
    if (message) errors[id] = message;
  };
  put(FIELD_NAME, validateName(t, form.name));
  put(FIELD_WEBSITE, validateWebsite(t, form.websiteUrl));
  put(FIELD_EMAIL, validateEmail(t, form.contactEmail));
  form.profiles.forEach((row) => put(profileFieldId(row.rowId), validateProfile(t, row, catalog)));
  form.links.forEach((row) => {
    put(linkLabelFieldId(row.rowId), validateLinkLabel(t, row.label));
    put(linkUrlFieldId(row.rowId), validateLinkUrl(t, row.url));
  });
  return errors;
};

/**
 * Restores the rows removed since the last save, at their original position (`BRAND_PROFILE_IN_USE`,
 * "Desfazer remoção"). Returns the new list and the restored rows.
 */
export const restoreRemoved = <T extends { rowId: string }>(
  current: T[],
  saved: T[],
  same: (a: T, b: T) => boolean,
): { rows: T[]; restored: T[] } => {
  const rows = [...current];
  const restored: T[] = [];
  saved.forEach((item, index) => {
    if (rows.some((row) => same(row, item))) return;
    const copy = { ...item, rowId: nextRowId() };
    rows.splice(Math.min(index, rows.length), 0, copy);
    restored.push(copy);
  });
  return { rows, restored };
};
