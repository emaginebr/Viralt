import { createContext, useState, useCallback, useRef, type PropsWithChildren } from 'react';
import { accessTokenService } from '../Services/accessTokenService';
import {
  ACCESS_TOKEN_MAX_ACTIVE,
  type AccessTokenCreatedResult,
  type AccessTokenInfo,
  type AccessTokenInsertInfo,
  type AccessTokenListResult,
  type AccessTokenStatusResult,
  type McpSettingsInfo,
} from '../types/accessToken';

interface AccessTokenContextType {
  // State (never the token value: it only lives in the creation modal)
  tokens: AccessTokenInfo[];
  activeCount: number;
  maxActive: number;
  /** True once `loadTokens` answered at least once (the counter is known). */
  loaded: boolean;
  settings: McpSettingsInfo | null;
  settingsLoading: boolean;
  settingsError: string | null;
  loading: boolean;
  error: string | null;
  // API Methods
  getSettings: () => Promise<McpSettingsInfo>;
  listTokens: () => Promise<AccessTokenListResult>;
  /** Creates a token; the returned `value` is not kept anywhere by the context. */
  insertToken: (data: AccessTokenInsertInfo) => Promise<AccessTokenCreatedResult>;
  revokeToken: (patId: number) => Promise<AccessTokenStatusResult>;
  // State Management
  loadTokens: () => Promise<void>;
  loadSettings: () => Promise<void>;
  clearError: () => void;
}

export const AccessTokenContext = createContext<AccessTokenContextType | undefined>(undefined);

const isActive = (token: AccessTokenInfo): boolean => token.status === 'active' || token.status === 'expiring';

export const AccessTokenProvider = ({ children }: PropsWithChildren) => {
  const [tokens, setTokens] = useState<AccessTokenInfo[]>([]);
  const [activeCount, setActiveCount] = useState<number>(0);
  const [maxActive, setMaxActive] = useState<number>(ACCESS_TOKEN_MAX_ACTIVE);
  const [loaded, setLoaded] = useState<boolean>(false);
  const [settings, setSettings] = useState<McpSettingsInfo | null>(null);
  const [settingsLoading, setSettingsLoading] = useState<boolean>(false);
  const [settingsError, setSettingsError] = useState<string | null>(null);
  const [loading, setLoading] = useState<boolean>(false);
  const [error, setError] = useState<string | null>(null);
  // Latest list, read by revokeToken to know whether the counter drops (no stale closure).
  const tokensRef = useRef<AccessTokenInfo[]>(tokens);
  tokensRef.current = tokens;

  const handleError = (err: unknown): never => {
    const errorMsg = err instanceof Error ? err.message : 'Unknown error';
    setError(errorMsg);
    throw err;
  };

  // --- API Methods ---

  const getSettings = useCallback(async (): Promise<McpSettingsInfo> => {
    try { setError(null); return await accessTokenService.getSettings(); }
    catch (err) { return handleError(err); }
  }, []);

  const listTokens = useCallback(async (): Promise<AccessTokenListResult> => {
    try { setError(null); return await accessTokenService.list(); }
    catch (err) { return handleError(err); }
  }, []);

  const insertToken = useCallback(async (data: AccessTokenInsertInfo): Promise<AccessTokenCreatedResult> => {
    try {
      setError(null);
      const result = await accessTokenService.insert(data);
      if (result.sucesso && result.token) {
        const created = result.token;
        setTokens((prev) => [created, ...prev.filter((item) => item.patId !== created.patId)]);
        setActiveCount((prev) => prev + 1);
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  const revokeToken = useCallback(async (patId: number): Promise<AccessTokenStatusResult> => {
    try {
      setError(null);
      const result = await accessTokenService.revoke(patId);
      if (result.sucesso) {
        const current = tokensRef.current.find((item) => item.patId === patId);
        const wasActive = current ? isActive(current) : false;
        setTokens((prev) => prev.map((item): AccessTokenInfo => (item.patId !== patId ? item : {
          ...item,
          status: 'revoked',
          revokedAt: item.revokedAt ?? new Date().toISOString(),
        })));
        if (wasActive) setActiveCount((prev) => Math.max(0, prev - 1));
      }
      return result;
    } catch (err) { return handleError(err); }
  }, []);

  // --- State Management ---

  const loadTokens = useCallback(async (): Promise<void> => {
    try {
      setLoading(true);
      setError(null);
      const result = await accessTokenService.list();
      if (!result.sucesso) throw new Error(result.mensagem || 'Failed to load access tokens');
      setTokens(result.tokens);
      setActiveCount(result.activeCount);
      setMaxActive(result.maxActive);
      setLoaded(true);
    } catch (err) { handleError(err); }
    finally { setLoading(false); }
  }, []);

  const loadSettings = useCallback(async (): Promise<void> => {
    try {
      setSettingsLoading(true);
      setSettingsError(null);
      const result = await accessTokenService.getSettings();
      setSettings(result);
    } catch (err) {
      setSettingsError(err instanceof Error ? err.message : 'Unknown error');
      setSettings(null);
    } finally {
      setSettingsLoading(false);
    }
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  const value: AccessTokenContextType = {
    tokens, activeCount, maxActive, loaded, settings, settingsLoading, settingsError, loading, error,
    getSettings, listTokens, insertToken, revokeToken,
    loadTokens, loadSettings, clearError,
  };

  return <AccessTokenContext.Provider value={value}>{children}</AccessTokenContext.Provider>;
};

export default AccessTokenContext;
