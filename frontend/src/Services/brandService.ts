import type {
  BrandCampaignRef,
  BrandGetResult,
  BrandInfo,
  BrandInsertInfo,
  BrandListResult,
  BrandNetworkInfo,
  BrandNetworksResult,
  BrandProfileInfo,
  BrandStatusResult,
  BrandUpdateInfo,
} from '../types/brand';
import { BRAND_DEFAULT_MAX } from '../types/brand';
import { toAccessInfo, toOwnerInfo } from '../types/access';
import type { PlanLimitInfo } from '../types/billing';
import { ApiError, getApiUrl, getHeaders, handleUnauthorized, panelError, toPlanLimitInfo } from './apiHelpers';

const API_BASE = `${getApiUrl()}/api/Brand`;

interface BrandServiceConfig {
  onUnauthorized?: () => void;
}

/**
 * ApiError of `api/Brand`, with the campaigns of a 409 `BRAND_PROFILE_IN_USE` (empty for the other
 * refusals).
 */
export class BrandApiError extends ApiError {
  readonly campaigns: BrandCampaignRef[];

  constructor(
    status: number,
    message: string,
    erros: string[] | null = null,
    code: string | null = null,
    campaigns: BrandCampaignRef[] = [],
    planLimit: PlanLimitInfo | null = null,
  ) {
    super(status, message, erros, code, null, null, planLimit);
    this.name = 'BrandApiError';
    this.campaigns = campaigns;
  }
}

/** Raw error body: `{ sucesso:false, mensagem, erros, code?, campaigns? }`. */
interface BrandErrorBody {
  mensagem?: unknown;
  erros?: unknown;
  code?: unknown;
  campaigns?: unknown;
}

const toCampaignRefs = (value: unknown): BrandCampaignRef[] => {
  if (!Array.isArray(value)) return [];
  return value
    .filter((item): item is { campaignId: unknown; title: unknown } => !!item && typeof item === 'object')
    .map((item) => ({ campaignId: Number(item.campaignId), title: String(item.title ?? '') }))
    .filter((item) => Number.isFinite(item.campaignId) && item.campaignId > 0);
};

/** Builds a BrandApiError from a failed response (reads the body once). */
const readBrandError = async (response: Response): Promise<BrandApiError> => {
  let text = '';
  try {
    text = await response.text();
  } catch {
    /* no body */
  }
  if (text) {
    try {
      const body = JSON.parse(text) as BrandErrorBody;
      if (body && typeof body === 'object') {
        const erros = Array.isArray(body.erros) ? body.erros.map(String) : null;
        const code = typeof body.code === 'string' && body.code ? body.code : null;
        const mensagem = typeof body.mensagem === 'string' ? body.mensagem : '';
        const message = mensagem || (erros && erros.length > 0 ? erros.join(' ') : '');
        return new BrandApiError(
          response.status,
          message || response.statusText || 'Request failed',
          erros,
          code,
          toCampaignRefs(body.campaigns),
          toPlanLimitInfo(body as unknown as Record<string, unknown>),
        );
      }
    } catch {
      /* plain-text body */
    }
  }
  return new BrandApiError(response.status, text || response.statusText || 'Request failed');
};

/** Raw brand: tolerates missing fields. */
type BrandBody = Partial<BrandInfo> | null | undefined;

const toProfile = (value: Partial<BrandProfileInfo> | null | undefined): BrandProfileInfo | null => {
  if (!value || typeof value.network !== 'number' || typeof value.url !== 'string') return null;
  return { network: value.network, url: value.url, label: value.label ?? null };
};

/** Normalizes a brand of the API (missing lists → empty, missing strings → null). */
export const toBrandInfo = (value: BrandBody): BrandInfo | null => {
  if (!value || typeof value.brandId !== 'number') return null;
  return {
    brandId: value.brandId,
    name: value.name ?? '',
    slug: value.slug ?? null,
    logoImage: value.logoImage || null,
    logoImageUrl: value.logoImageUrl || null,
    websiteUrl: value.websiteUrl || null,
    contactEmail: value.contactEmail || null,
    showContactEmail: !!value.showContactEmail,
    profiles: (value.profiles ?? []).map(toProfile).filter((item): item is BrandProfileInfo => item !== null),
    campaignCount: value.campaignCount ?? 0,
    createdAt: value.createdAt ?? '',
    updatedAt: value.updatedAt ?? null,
    // Feature 016: only when the API sent them (missing access = owner).
    ...(value.owner ? { owner: toOwnerInfo(value.owner) } : {}),
    ...(value.access ? { access: toAccessInfo(value.access) } : {}),
  };
};

interface BrandListBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
  brands?: BrandBody[] | null;
  count?: number;
  /** Feature 017: plan limit; null = unlimited. */
  max?: number | null;
}

interface BrandGetBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
  brand?: BrandBody;
}

interface BrandNetworksBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
  networks?: Array<Partial<BrandNetworkInfo>> | null;
}

/** Empty strings become null (the API treats empty as "not informed"). */
const blankToNull = (value: string | null | undefined): string | null => {
  const trimmed = (value ?? '').trim();
  return trimmed ? trimmed : null;
};

/** Trims the body sent to insert/update. */
const toSaveBody = <T extends BrandInsertInfo>(data: T): T => ({
  ...data,
  name: data.name.trim(),
  logoImage: blankToNull(data.logoImage),
  websiteUrl: blankToNull(data.websiteUrl),
  contactEmail: blankToNull(data.contactEmail),
  showContactEmail: !!blankToNull(data.contactEmail) && data.showContactEmail,
  profiles: data.profiles.map((profile) => ({
    network: profile.network,
    url: profile.url.trim(),
    label: blankToNull(profile.label),
  })),
});

/**
 * Brand Service — brands of the organizer (feature 014). Every route needs the panel session; a
 * non-2xx answer throws a `BrandApiError` carrying the `code` (and `campaigns` on 409
 * `BRAND_PROFILE_IN_USE`).
 */
class BrandService {
  private config: BrandServiceConfig;

  constructor(config: BrandServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  private async handleResponse<T>(response: Response): Promise<T> {
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) {
      throw panelError(await readBrandError(response));
    }
    return response.json();
  }

  /** Brands of the organizer with `campaignCount`, plus `count` and `max` (`GET api/Brand/list`). */
  async list(): Promise<BrandListResult> {
    const response = await fetch(`${API_BASE}/list`, { headers: getHeaders(true) });
    const body = await this.handleResponse<BrandListBody | null>(response);
    const brands = (body?.brands ?? []).map(toBrandInfo).filter((item): item is BrandInfo => item !== null);
    return {
      sucesso: body?.sucesso !== false,
      mensagem: body?.mensagem ?? null,
      erros: body?.erros ?? null,
      brands,
      count: typeof body?.count === 'number' ? body.count : brands.length,
      max: typeof body?.max === 'number' && body.max >= 0 ? body.max : BRAND_DEFAULT_MAX,
    };
  }

  /** Brand of the organizer (`GET api/Brand/get/{id}`); 404 `BRAND_NOT_FOUND` when missing or not the owner's. */
  async getById(brandId: number): Promise<BrandGetResult> {
    const response = await fetch(`${API_BASE}/get/${brandId}`, { headers: getHeaders(true) });
    return this.toGetResult(await this.handleResponse<BrandGetBody | null>(response));
  }

  /** Creates a brand (`POST api/Brand/insert`). */
  async insert(data: BrandInsertInfo): Promise<BrandGetResult> {
    const response = await fetch(`${API_BASE}/insert`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(toSaveBody(data)),
    });
    return this.toGetResult(await this.handleResponse<BrandGetBody | null>(response));
  }

  /** Saves a brand (`POST api/Brand/update`): every field, profiles replaced. */
  async update(data: BrandUpdateInfo): Promise<BrandGetResult> {
    const response = await fetch(`${API_BASE}/update`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(toSaveBody(data)),
    });
    return this.toGetResult(await this.handleResponse<BrandGetBody | null>(response));
  }

  /** Deletes a brand without campaigns (`DELETE api/Brand/delete/{id}`); 409 `BRAND_HAS_CAMPAIGNS`. */
  async delete(brandId: number): Promise<BrandStatusResult> {
    const response = await fetch(`${API_BASE}/delete/${brandId}`, {
      method: 'DELETE', headers: getHeaders(true),
    });
    const body = await this.handleResponse<Partial<BrandStatusResult> | null>(response);
    return { sucesso: body?.sucesso !== false, mensagem: body?.mensagem ?? null, erros: body?.erros ?? null };
  }

  /** Catalog of networks (`GET api/Brand/networks`): order, names, domains. */
  async networks(): Promise<BrandNetworksResult> {
    const response = await fetch(`${API_BASE}/networks`, { headers: getHeaders(true) });
    const body = await this.handleResponse<BrandNetworksBody | null>(response);
    const networks = (body?.networks ?? [])
      .filter((item): item is Partial<BrandNetworkInfo> & { network: number } => !!item && typeof item.network === 'number')
      .map((item): BrandNetworkInfo => ({
        network: item.network,
        name: item.name ?? '',
        domains: item.domains ?? [],
        entryTypes: item.entryTypes ?? [],
        contentUrlHasProfile: !!item.contentUrlHasProfile,
      }));
    return { sucesso: body?.sucesso !== false, mensagem: body?.mensagem ?? null, erros: body?.erros ?? null, networks };
  }

  private toGetResult(body: BrandGetBody | null): BrandGetResult {
    const brand = toBrandInfo(body?.brand);
    return {
      sucesso: body?.sucesso !== false && brand !== null,
      mensagem: body?.mensagem ?? null,
      erros: body?.erros ?? null,
      brand,
    };
  }
}

export const brandService = new BrandService();
export default BrandService;
