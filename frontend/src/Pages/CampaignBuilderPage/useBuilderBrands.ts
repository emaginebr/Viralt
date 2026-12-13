import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { useBrand } from '../../hooks/useBrand';
import { accessOf } from '../../types/access';
import type { BrandInfo, BrandNetworkInfo, CampaignBrandInfo } from '../../types/brand';
import { campaignBrandFromBrand } from '../../Services/brandTarget';

/** Minimum time between two automatic reloads (focus / visibility), brands.md §5.9. */
export const BRAND_RELOAD_THROTTLE_MS = 5000;

export type BuilderBrandsStatus = 'loading' | 'error' | 'ready';

export interface BuilderBrands {
  /** Every brand the user reads (own + team). */
  brands: BrandInfo[];
  /**
   * Feature 016: brands where a campaign can be created/saved — own brands plus team brands with
   * `canWrite` (read-only brands never appear in the selector). Missing access = own brand.
   */
  writableBrands: BrandInfo[];
  count: number;
  /** Feature 017: brand limit of the plan; null = unlimited. */
  max: number | null;
  status: BuilderBrandsStatus;
  networks: BrandNetworkInfo[];
  /** Manual or automatic reload running (the list stays on screen). */
  refreshing: boolean;
  /** Text of the polite live region after a reload ("Lista de marcas atualizada."). */
  refreshedAt: number;
  /** Reloads the brands (button "Atualizar marcas", "Atualizar" of a task). */
  reload: () => void;
  /** Brand of `brandId` in the list, or null. */
  findBrand: (brandId: number | null | undefined) => BrandInfo | null;
}

interface UseBuilderBrandsArgs {
  /** False until the builder is ready to auto-select (edit mode: after the campaign is loaded). */
  enabled: boolean;
}

/**
 * Brands of the organizer in the builder (feature 014, brands.md §5.9 and §6): loads the list and
 * the network catalog once, reloads the list when the tab gets the focus back (at most once per
 * 5 s) and on demand. The brand is edited in another tab, so the list must follow it.
 */
export const useBuilderBrands = ({ enabled }: UseBuilderBrandsArgs): BuilderBrands => {
  const { brands, count, max, loaded, networks, loadBrands, loadNetworks } = useBrand();
  const [status, setStatus] = useState<BuilderBrandsStatus>(loaded ? 'ready' : 'loading');
  const [refreshing, setRefreshing] = useState(false);
  const [refreshedAt, setRefreshedAt] = useState(0);
  const lastLoadRef = useRef(0);
  const runningRef = useRef(false);

  const run = useCallback(async (manual: boolean) => {
    if (runningRef.current) return;
    runningRef.current = true;
    lastLoadRef.current = Date.now();
    if (manual) setRefreshing(true);
    try {
      await loadBrands();
      setStatus('ready');
      if (manual) setRefreshedAt(Date.now());
    } catch {
      // A failed reload keeps the list already shown; only the first load shows the error.
      setStatus((current) => (current === 'ready' ? 'ready' : 'error'));
    } finally {
      runningRef.current = false;
      setRefreshing(false);
    }
  }, [loadBrands]);

  useEffect(() => {
    if (!enabled) return;
    void run(false);
    void loadNetworks();
  }, [enabled, run, loadNetworks]);

  // Back to the tab (after creating/editing a brand in a new tab): reload, at most once per 5 s.
  useEffect(() => {
    if (!enabled) return undefined;
    const onVisible = () => {
      if (document.visibilityState !== 'visible') return;
      if (Date.now() - lastLoadRef.current < BRAND_RELOAD_THROTTLE_MS) return;
      void run(true);
    };
    document.addEventListener('visibilitychange', onVisible);
    window.addEventListener('focus', onVisible);
    return () => {
      document.removeEventListener('visibilitychange', onVisible);
      window.removeEventListener('focus', onVisible);
    };
  }, [enabled, run]);

  const reload = useCallback(() => { void run(true); }, [run]);

  const findBrand = useCallback(
    (brandId: number | null | undefined): BrandInfo | null => (brandId ? brands.find((brand) => brand.brandId === brandId) ?? null : null),
    [brands],
  );

  const writableBrands = useMemo(() => brands.filter((brand) => accessOf(brand).canWrite), [brands]);

  return { brands, writableBrands, count, max, status, networks, refreshing, refreshedAt, reload, findBrand };
};

/**
 * Brand shown by the builder: the one of the list (fresh) or, when it is not there (list still
 * loading or failed), the brand the campaign came with.
 */
export const selectedCampaignBrand = (
  brandId: number | null | undefined,
  listed: BrandInfo | null,
  loaded: CampaignBrandInfo | null | undefined,
): CampaignBrandInfo | null => {
  if (!brandId) return null;
  if (listed) return campaignBrandFromBrand(listed);
  return loaded && loaded.brandId === brandId ? loaded : null;
};

export default useBuilderBrands;
