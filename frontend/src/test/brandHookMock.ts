// Feature 014: `useBrand()` for the builder tests (no BrandProvider). Not a test file.
import type { BrandInfo, BrandNetworkInfo } from '../types/brand';

export const makeBrand = (overrides: Partial<BrandInfo> = {}): BrandInfo => ({
  brandId: 1,
  name: 'Pontua',
  slug: 'pontua',
  logoImage: null,
  logoImageUrl: null,
  websiteUrl: 'https://pontua.com.br',
  contactEmail: 'oi@pontua.com.br',
  showContactEmail: true,
  profiles: [{ network: 1, url: 'https://www.instagram.com/pontua/', label: null }],
  campaignCount: 0,
  createdAt: '2026-01-01T00:00:00',
  updatedAt: '2026-01-01T00:00:00',
  ...overrides,
});

/** Network catalog (subset of `GET api/Brand/networks`). */
export const makeNetworks = (): BrandNetworkInfo[] => [
  { network: 1, name: 'Instagram', domains: ['instagram.com'], entryTypes: [2, 52, 53, 54, 55, 56], contentUrlHasProfile: false },
  { network: 4, name: 'TikTok', domains: ['tiktok.com'], entryTypes: [11], contentUrlHasProfile: true },
  { network: 5, name: 'YouTube', domains: ['youtube.com', 'youtu.be'], entryTypes: [10], contentUrlHasProfile: false },
];

export interface BrandHookMock {
  brands: BrandInfo[];
  count: number;
  max: number;
  loaded: boolean;
  networks: BrandNetworkInfo[];
  networksLoading: boolean;
  networksError: string | null;
  loading: boolean;
  error: string | null;
  listBrands: ReturnType<typeof vi.fn>;
  getBrandById: ReturnType<typeof vi.fn>;
  insertBrand: ReturnType<typeof vi.fn>;
  updateBrand: ReturnType<typeof vi.fn>;
  deleteBrand: ReturnType<typeof vi.fn>;
  getNetworks: ReturnType<typeof vi.fn>;
  loadBrands: ReturnType<typeof vi.fn>;
  loadNetworks: ReturnType<typeof vi.fn>;
  clearError: ReturnType<typeof vi.fn>;
}

/**
 * Stable `useBrand()` value: the same object (and the same functions) on every render, so the
 * builder effects that depend on `loadBrands` run once.
 */
export const createBrandHookMock = (
  brands: BrandInfo[] = [makeBrand()],
  networks: BrandNetworkInfo[] = makeNetworks(),
): BrandHookMock => ({
  brands,
  count: brands.length,
  max: 10,
  loaded: true,
  networks,
  networksLoading: false,
  networksError: null,
  loading: false,
  error: null,
  listBrands: vi.fn(),
  getBrandById: vi.fn(),
  insertBrand: vi.fn(),
  updateBrand: vi.fn(),
  deleteBrand: vi.fn(),
  getNetworks: vi.fn(),
  loadBrands: vi.fn(async () => undefined),
  loadNetworks: vi.fn(async () => undefined),
  clearError: vi.fn(),
});
