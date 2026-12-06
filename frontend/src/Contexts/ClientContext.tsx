import { createContext, useState, useCallback, PropsWithChildren } from 'react';
import { clientService } from '../Services/clientService';
import type {
  ClientInfo, ClientListResult, ClientGetResult, StatusResult, EntryAnswerListResult,
} from '../types/client';

interface ClientContextType {
  // State
  clients: ClientInfo[];
  selectedClient: ClientInfo | null;
  loading: boolean;
  error: string | null;
  // API Methods (the backend has no client insert/update endpoint)
  listByCampaign: (campaignId: number) => Promise<ClientListResult>;
  getClientById: (id: number) => Promise<ClientGetResult>;
  /** Answers of the participants (question, code, wallet); errors are thrown to the caller. */
  getAnswers: (campaignId: number) => Promise<EntryAnswerListResult>;
  disqualifyClient: (id: number) => Promise<StatusResult>;
  deleteClient: (id: number) => Promise<StatusResult>;
  // State Management
  loadClients: (campaignId: number) => Promise<void>;
  setSelectedClient: (item: ClientInfo | null) => void;
  clearError: () => void;
}

const ClientContext = createContext<ClientContextType | undefined>(undefined);

export const ClientProvider = ({ children }: PropsWithChildren) => {
  const [clients, setClients] = useState<ClientInfo[]>([]);
  const [selectedClient, setSelectedClient] = useState<ClientInfo | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const handleError = (err: unknown): never => {
    const errorMsg = err instanceof Error ? err.message : 'Unknown error';
    setError(errorMsg);
    throw err;
  };

  // --- API Methods ---

  const listByCampaign = useCallback(async (campaignId: number): Promise<ClientListResult> => {
    try { setError(null); return await clientService.listByCampaign(campaignId); }
    catch (err) { return handleError(err); }
  }, []);

  const getClientById = useCallback(async (id: number): Promise<ClientGetResult> => {
    try { setError(null); return await clientService.getById(id); }
    catch (err) { return handleError(err); }
  }, []);

  // The page shows its own "answers unavailable" warning: the shared `error` is not touched.
  const getAnswers = useCallback(
    (campaignId: number): Promise<EntryAnswerListResult> => clientService.getAnswers(campaignId),
    [],
  );

  const disqualifyClient = useCallback(async (id: number): Promise<StatusResult> => {
    try {
      setError(null);
      const result = await clientService.disqualify(id);
      if (result.sucesso) {
        setClients((prev) => prev.map((item) =>
          item.clientId === id ? { ...item, isDisqualified: true } : item
        ));
        setSelectedClient((prev) => (prev?.clientId === id ? { ...prev, isDisqualified: true } : prev));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const deleteClient = useCallback(async (id: number): Promise<StatusResult> => {
    try {
      setError(null);
      const result = await clientService.delete(id);
      if (result.sucesso) {
        setClients((prev) => prev.filter((item) => item.clientId !== id));
        setSelectedClient((prev) => (prev?.clientId === id ? null : prev));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  // --- State Management ---

  const loadClients = useCallback(async (campaignId: number): Promise<void> => {
    try {
      setLoading(true);
      setError(null);
      const result = await clientService.listByCampaign(campaignId);
      if (result.sucesso) setClients(result.clients);
      else throw new Error(result.mensagem || 'Failed to load clients');
    } catch (err) { handleError(err); }
    finally { setLoading(false); }
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value: ClientContextType = {
    clients, selectedClient, loading, error,
    listByCampaign, getClientById, getAnswers, disqualifyClient, deleteClient,
    loadClients, setSelectedClient, clearError,
  };

  return <ClientContext.Provider value={value}>{children}</ClientContext.Provider>;
};

export default ClientContext;
