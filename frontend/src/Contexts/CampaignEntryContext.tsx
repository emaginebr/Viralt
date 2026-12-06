import { createContext, useState, useCallback, PropsWithChildren } from 'react';
import { campaignEntryService } from '../Services/campaignEntryService';
import type {
  EntryMethod, EntryMethodGetResult, EntryMethodStatusResult, EntryMethodListResult,
  EntryMethodInsertInfo, EntryMethodUpdateInfo, EntryMethodReorderItem,
} from '../types/campaignEntry';

interface CampaignEntryContextType {
  // State
  /** Entry actions of the campaign being edited, ordered by `sortOrder`. */
  entryMethods: EntryMethod[];
  selectedEntryMethod: EntryMethod | null;
  loading: boolean;
  error: string | null;
  // API Methods (return API results for the caller to check `sucesso`)
  /** Loads the organizer's tasks of a campaign, with the secret code (REST `list/{campaignId}`). */
  listEntryMethods: (campaignId: number) => Promise<EntryMethodListResult>;
  insertEntryMethod: (data: EntryMethodInsertInfo) => Promise<EntryMethodGetResult>;
  updateEntryMethod: (data: EntryMethodUpdateInfo) => Promise<EntryMethodGetResult>;
  reorderEntryMethods: (items: EntryMethodReorderItem[]) => Promise<EntryMethodStatusResult>;
  deleteEntryMethod: (id: number) => Promise<EntryMethodStatusResult>;
  // State Management
  /** Replace the local list (e.g. with `campaignService.getById(...).entryMethods`). */
  setEntryMethods: (items: EntryMethod[]) => void;
  setSelectedEntryMethod: (item: EntryMethod | null) => void;
  clearError: () => void;
}

const bySortOrder = (a: EntryMethod, b: EntryMethod): number => a.sortOrder - b.sortOrder;

export const CampaignEntryContext = createContext<CampaignEntryContextType | undefined>(undefined);

export const CampaignEntryProvider = ({ children }: PropsWithChildren) => {
  const [entryMethods, setEntryMethodsState] = useState<EntryMethod[]>([]);
  const [selectedEntryMethod, setSelectedEntryMethod] = useState<EntryMethod | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleError = (err: unknown): never => {
    const errorMsg = err instanceof Error ? err.message : 'Unknown error';
    setError(errorMsg);
    throw err;
  };

  // --- API Methods ---

  const listEntryMethods = useCallback(async (campaignId: number): Promise<EntryMethodListResult> => {
    try {
      setLoading(true);
      setError(null);
      const result = await campaignEntryService.list(campaignId);
      if (result.sucesso) setEntryMethodsState(result.entryMethods);
      else setError(result.mensagem);
      return result;
    } catch (err) { return handleError(err); }
    finally { setLoading(false); }
  }, []);

  const insertEntryMethod = useCallback(async (data: EntryMethodInsertInfo): Promise<EntryMethodGetResult> => {
    try {
      setLoading(true);
      setError(null);
      const result = await campaignEntryService.insert(data);
      const saved = result.entryMethod;
      if (result.sucesso && saved) {
        setEntryMethodsState((prev) => [...prev, saved].sort(bySortOrder));
      } else if (!result.sucesso) {
        setError(result.mensagem);
      }
      return result;
    } catch (err) { return handleError(err); }
    finally { setLoading(false); }
  }, []);

  const updateEntryMethod = useCallback(async (data: EntryMethodUpdateInfo): Promise<EntryMethodGetResult> => {
    try {
      setLoading(true);
      setError(null);
      const result = await campaignEntryService.update(data);
      const saved = result.entryMethod;
      if (result.sucesso && saved) {
        setEntryMethodsState((prev) =>
          prev.map((item) => (item.entryId === data.entryId ? saved : item)).sort(bySortOrder));
        setSelectedEntryMethod((prev) => (prev?.entryId === data.entryId ? saved : prev));
      } else if (!result.sucesso) {
        setError(result.mensagem);
      }
      return result;
    } catch (err) { return handleError(err); }
    finally { setLoading(false); }
  }, []);

  const reorderEntryMethods = useCallback(async (items: EntryMethodReorderItem[]): Promise<EntryMethodStatusResult> => {
    try {
      setLoading(true);
      setError(null);
      const result = await campaignEntryService.reorder(items);
      if (result.sucesso) {
        const order = new Map(items.map((item) => [item.entryId, item.sortOrder]));
        setEntryMethodsState((prev) => prev
          .map((item) => (order.has(item.entryId) ? { ...item, sortOrder: order.get(item.entryId) ?? item.sortOrder } : item))
          .sort(bySortOrder));
      } else {
        setError(result.mensagem);
      }
      return result;
    } catch (err) { return handleError(err); }
    finally { setLoading(false); }
  }, []);

  const deleteEntryMethod = useCallback(async (id: number): Promise<EntryMethodStatusResult> => {
    try {
      setLoading(true);
      setError(null);
      const result = await campaignEntryService.delete(id);
      if (result.sucesso) {
        setEntryMethodsState((prev) => prev.filter((item) => item.entryId !== id));
        setSelectedEntryMethod((prev) => (prev?.entryId === id ? null : prev));
      } else {
        setError(result.mensagem);
      }
      return result;
    } catch (err) { return handleError(err); }
    finally { setLoading(false); }
  }, []);

  // --- State Management ---

  const setEntryMethods = useCallback((items: EntryMethod[]): void => {
    setEntryMethodsState([...items].sort(bySortOrder));
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value: CampaignEntryContextType = {
    entryMethods, selectedEntryMethod, loading, error,
    listEntryMethods, insertEntryMethod, updateEntryMethod, reorderEntryMethods, deleteEntryMethod,
    setEntryMethods, setSelectedEntryMethod, clearError,
  };

  return <CampaignEntryContext.Provider value={value}>{children}</CampaignEntryContext.Provider>;
};

export default CampaignEntryContext;
