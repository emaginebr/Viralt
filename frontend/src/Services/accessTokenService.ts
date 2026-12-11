import type {
  AccessTokenCreatedResult,
  AccessTokenInfo,
  AccessTokenInsertInfo,
  AccessTokenListResult,
  AccessTokenStatusResult,
  McpSettingsInfo,
} from '../types/accessToken';
import { ACCESS_TOKEN_MAX_ACTIVE } from '../types/accessToken';
import { getApiUrl, getHeaders, handleUnauthorized, panelError, readApiError } from './apiHelpers';

const API_BASE = `${getApiUrl()}/api/AccessToken`;

interface AccessTokenServiceConfig {
  onUnauthorized?: () => void;
}

/** Raw list body: tolerates missing fields (e.g. an empty body). */
interface AccessTokenListBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
  tokens?: AccessTokenInfo[] | null;
  activeCount?: number;
  maxActive?: number;
}

/** Raw settings body. */
interface McpSettingsBody {
  sucesso?: boolean;
  mcpUrl?: string | null;
  tokenPrefix?: string | null;
  maxActive?: number;
  maxDays?: number;
}

/** Raw insert body. */
interface AccessTokenCreatedBody {
  sucesso?: boolean;
  mensagem?: string | null;
  erros?: string[] | null;
  token?: AccessTokenInfo | null;
  value?: string | null;
}

/**
 * Access Token Service — personal access tokens of the organizer (feature 013). Every route needs
 * the panel session (JWT); a non-2xx answer throws an `ApiError` carrying the `code`.
 */
class AccessTokenService {
  private config: AccessTokenServiceConfig;

  constructor(config: AccessTokenServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  private async handleResponse<T>(response: Response): Promise<T> {
    if (response.status === 401) {
      this.config.onUnauthorized?.();
      throw new Error('Unauthorized');
    }
    if (!response.ok) {
      throw panelError(await readApiError(response));
    }
    return response.json();
  }

  /** MCP server settings (`GET api/AccessToken/settings`). */
  async getSettings(): Promise<McpSettingsInfo> {
    const response = await fetch(`${API_BASE}/settings`, { headers: getHeaders(true) });
    const body = await this.handleResponse<McpSettingsBody | null>(response);
    return {
      sucesso: body?.sucesso !== false,
      mcpUrl: body?.mcpUrl ?? '',
      tokenPrefix: body?.tokenPrefix ?? 'vrt_pat_',
      maxActive: body?.maxActive || ACCESS_TOKEN_MAX_ACTIVE,
      maxDays: body?.maxDays || 366,
    };
  }

  /** Tokens of the signed-in organizer, newest first (`GET api/AccessToken/list`). */
  async list(): Promise<AccessTokenListResult> {
    const response = await fetch(`${API_BASE}/list`, { headers: getHeaders(true) });
    const body = await this.handleResponse<AccessTokenListBody | null>(response);
    return {
      sucesso: body?.sucesso !== false,
      mensagem: body?.mensagem ?? null,
      erros: body?.erros ?? null,
      tokens: body?.tokens ?? [],
      activeCount: body?.activeCount ?? 0,
      maxActive: body?.maxActive || ACCESS_TOKEN_MAX_ACTIVE,
    };
  }

  /** Creates a token (`POST api/AccessToken/insert`); the answer is the only one carrying `value`. */
  async insert(data: AccessTokenInsertInfo): Promise<AccessTokenCreatedResult> {
    const response = await fetch(`${API_BASE}/insert`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(data),
    });
    const body = await this.handleResponse<AccessTokenCreatedBody | null>(response);
    return {
      sucesso: body?.sucesso !== false && !!body?.token && !!body?.value,
      mensagem: body?.mensagem ?? null,
      erros: body?.erros ?? null,
      token: body?.token ?? null,
      value: body?.value ?? null,
    };
  }

  /** Revokes a token (`POST api/AccessToken/revoke/{patId}`); idempotent, 404 when not the owner's. */
  async revoke(patId: number): Promise<AccessTokenStatusResult> {
    const response = await fetch(`${API_BASE}/revoke/${patId}`, {
      method: 'POST', headers: getHeaders(true),
    });
    const body = await this.handleResponse<Partial<AccessTokenStatusResult> | null>(response);
    return { sucesso: body?.sucesso !== false, mensagem: body?.mensagem ?? null, erros: body?.erros ?? null };
  }
}

export const accessTokenService = new AccessTokenService();
export default AccessTokenService;
