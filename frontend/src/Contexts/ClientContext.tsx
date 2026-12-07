import { createContext, useState, useCallback, PropsWithChildren } from 'react';
import { clientService } from '../Services/clientService';
import type {
  ClientInfo, ClientListResult, ClientGetResult, StatusResult, EntryAnswerListResult, EntrySubmissionListResult,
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
  /** Files/proofs sent to moderated tasks (5, 16); errors are thrown to the caller. */
  listSubmissions: (campaignId: number, status?: number) => Promise<EntrySubmissionListResult>;
  /** Private file of a submission as a Blob (revoke the object URL when done). */
  getSubmissionFile: (clientEntryId: number) => Promise<Blob>;
  /** Approve (credits the task points); 409 → ApiError with `code`. */
  approveSubmission: (clientEntryId: number) => Promise<StatusResult>;
  /** Reject with an optional reason; 409 → ApiError with `code`. */
  rejectSubmission: (clientEntryId: number, reason: string | null) => Promise<StatusResult>;
  /** Newsletter subscribers (CSV Blob + file name). */
  exportNewsletter: (campaignId: number) => Promise<{ blob: Blob; fileName: string }>;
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

  // --- Moderation and newsletter (feature 009): the page shows its own messages, `error` is not touched. ---

  const listSubmissions = useCallback(
    (campaignId: number, status?: number): Promise<EntrySubmissionListResult> => clientService.listSubmissions(campaignId, status),
    [],
  );

  const getSubmissionFile = useCallback(
    (clientEntryId: number): Promise<Blob> => clientService.getSubmissionFile(clientEntryId),
    [],
  );

  const approveSubmission = useCallback(
    (clientEntryId: number): Promise<StatusResult> => clientService.approveSubmission(clientEntryId),
    [],
  );

  const rejectSubmission = useCallback(
    (clientEntryId: number, reason: string | null): Promise<StatusResult> => clientService.rejectSubmission(clientEntryId, reason),
    [],
  );

  const exportNewsletter = useCallback(
    (campaignId: number): Promise<{ blob: Blob; fileName: string }> => clientService.exportNewsletter(campaignId),
    [],
  );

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
    listSubmissions, getSubmissionFile, approveSubmission, rejectSubmission, exportNewsletter,
    loadClients, setSelectedClient, clearError,
  };

  return <ClientContext.Provider value={value}>{children}</ClientContext.Provider>;
};

export default ClientContext;
