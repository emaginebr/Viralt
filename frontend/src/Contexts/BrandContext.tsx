import { createContext, useState, useCallback, useRef, type PropsWithChildren } from 'react';
import { brandService } from '../Services/brandService';
import {
  BRAND_DEFAULT_MAX,
  type BrandGetResult,
  type BrandInfo,
  type BrandInsertInfo,
  type BrandListResult,
  type BrandNetworkInfo,
  type BrandNetworksResult,
  type BrandStatusResult,
  type BrandUpdateInfo,
} from '../types/brand';

interface BrandContextType {
  // State
  brands: BrandInfo[];
  /** Brands the organizer has (`count` of `api/Brand/list`). */
  count: number;
  /** Limit of brands of the plan (`max` of `api/Brand/list`, null = unlimited); never hard-coded. */
  max: number | null;
  /** True once `loadBrands` answered at least once (count/max are known). */
  loaded: boolean;
  /** Catalog of `GET api/Brand/networks` (empty until `loadNetworks`). */
  networks: BrandNetworkInfo[];
  networksLoading: boolean;
  networksError: string | null;
  loading: boolean;
  error: string | null;
  // API Methods (return the API result; errors are thrown as BrandApiError)
  listBrands: () => Promise<BrandListResult>;
  getBrandById: (brandId: number) => Promise<BrandGetResult>;
  insertBrand: (data: BrandInsertInfo) => Promise<BrandGetResult>;
  updateBrand: (data: BrandUpdateInfo) => Promise<BrandGetResult>;
  deleteBrand: (brandId: number) => Promise<BrandStatusResult>;
  getNetworks: () => Promise<BrandNetworksResult>;
  // State Management
  loadBrands: () => Promise<void>;
  /** Loads the network catalog once (later calls reuse it). */
  loadNetworks: () => Promise<void>;
  clearError: () => void;
}

export const BrandContext = createContext<BrandContextType | undefined>(undefined);

export const BrandProvider = ({ children }: PropsWithChildren) => {
  const [brands, setBrands] = useState<BrandInfo[]>([]);
  const [count, setCount] = useState<number>(0);
  const [max, setMax] = useState<number | null>(BRAND_DEFAULT_MAX);
  const [loaded, setLoaded] = useState<boolean>(false);
  const [networks, setNetworks] = useState<BrandNetworkInfo[]>([]);
  const [networksLoading, setNetworksLoading] = useState<boolean>(false);
  const [networksError, setNetworksError] = useState<string | null>(null);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  const networksRef = useRef<BrandNetworkInfo[]>(networks);
  networksRef.current = networks;

  const handleError = (err: unknown): never => {
    const errorMsg = err instanceof Error ? err.message : 'Unknown error';
    setError(errorMsg);
    throw err;
  };

  // --- API Methods ---

  const listBrands = useCallback(async (): Promise<BrandListResult> => {
    try { setError(null); return await brandService.list(); }
    catch (err) { return handleError(err); }
  }, []);

  const getBrandById = useCallback(async (brandId: number): Promise<BrandGetResult> => {
    try { setError(null); return await brandService.getById(brandId); }
    catch (err) { return handleError(err); }
  }, []);

  const insertBrand = useCallback(async (data: BrandInsertInfo): Promise<BrandGetResult> => {
    try {
      setError(null);
      const result = await brandService.insert(data);
      if (result.sucesso && result.brand) {
        const created = result.brand;
        setBrands((prev) => [...prev.filter((item) => item.brandId !== created.brandId), created]);
        setCount((prev) => prev + 1);
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const updateBrand = useCallback(async (data: BrandUpdateInfo): Promise<BrandGetResult> => {
    try {
      setError(null);
      const result = await brandService.update(data);
      if (result.sucesso && result.brand) {
        const saved = result.brand;
        setBrands((prev) => prev.map((item) => (item.brandId === saved.brandId ? saved : item)));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const deleteBrand = useCallback(async (brandId: number): Promise<BrandStatusResult> => {
    try {
      setError(null);
      const result = await brandService.delete(brandId);
      if (result.sucesso) {
        setBrands((prev) => prev.filter((item) => item.brandId !== brandId));
        setCount((prev) => Math.max(0, prev - 1));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const getNetworks = useCallback(async (): Promise<BrandNetworksResult> => {
    try { setError(null); return await brandService.networks(); }
    catch (err) { return handleError(err); }
  }, []);

  // --- State Management ---

  const loadBrands = useCallback(async (): Promise<void> => {
    try {
      setLoading(true);
      setError(null);
      const result = await brandService.list();
      if (!result.sucesso) throw new Error(result.mensagem || 'Failed to load brands');
      setBrands(result.brands);
      setCount(result.count);
      setMax(result.max);
      setLoaded(true);
    } catch (err) { handleError(err); }
    finally { setLoading(false); }
  }, []);

  const loadNetworks = useCallback(async (): Promise<void> => {
    if (networksRef.current.length > 0) return;
    try {
      setNetworksLoading(true);
      setNetworksError(null);
      const result = await brandService.networks();
      if (!result.sucesso) throw new Error(result.mensagem || 'Failed to load networks');
      setNetworks(result.networks);
    } catch (err) {
      setNetworksError(err instanceof Error ? err.message : 'Unknown error');
    } finally {
      setNetworksLoading(false);
    }
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value: BrandContextType = {
    brands, count, max, loaded, networks, networksLoading, networksError, loading, error,
    listBrands, getBrandById, insertBrand, updateBrand, deleteBrand, getNetworks,
    loadBrands, loadNetworks, clearError,
  };

  return <BrandContext.Provider value={value}>{children}</BrandContext.Provider>;
};

export default BrandContext;
