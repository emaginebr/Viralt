/** Access Token Types — personal access tokens of the organizer and the MCP server settings (feature 013) */

/** Derived status of a token (never stored): `expiring` = active and expiring in 7 days or less. */
export type AccessTokenStatus = 'active' | 'expiring' | 'expired' | 'revoked';

/** Codes of the 400/403 answers of `api/AccessToken/*` (contracts/api-access-tokens.md). */
export type AccessTokenErrorCode =
  | 'NAME_REQUIRED'
  | 'NAME_TOO_LONG'
  | 'EXPIRES_AT_INVALID'
  | 'TOO_MANY_TOKENS'
  | 'INTERACTIVE_SESSION_REQUIRED';

/** Token as listed in the panel (Viralt.DTO.AccessToken.AccessTokenInfo): never carries the value nor the hash. */
export interface AccessTokenInfo {
  patId: number;
  /** 1–60 characters. */
  name: string;
  /** 12-character display prefix (`vrt_pat_XXXX`). */
  tokenPrefix: string;
  /** UTC, serialized without zone designator. */
  createdAt: string;
  /** UTC, serialized without zone designator. */
  expiresAt: string;
  /** UTC; `null` = never used. */
  lastUsedAt: string | null;
  /** UTC; `null` = not revoked. */
  revokedAt: string | null;
  status: AccessTokenStatus;
}

/** Body of `POST api/AccessToken/insert`. */
export interface AccessTokenInsertInfo {
  name: string;
  /** ISO UTC: end of the chosen day in the browser time zone. */
  expiresAt: string;
}

/**
 * Answer of `POST api/AccessToken/insert`. `value` is the only moment the token value exists: it
 * must live only in the creation modal state and never be stored (context, localStorage…).
 */
export interface AccessTokenCreatedResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  token: AccessTokenInfo | null;
  /** `vrt_pat_` + 43 base64url characters. */
  value: string | null;
}

/** Answer of `GET api/AccessToken/list` (newest first). */
export interface AccessTokenListResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
  tokens: AccessTokenInfo[];
  /** Tokens neither revoked nor expired (active + expiring). */
  activeCount: number;
  maxActive: number;
}

/** Answer of `GET api/AccessToken/settings`: what the "How to use" section needs. */
export interface McpSettingsInfo {
  sucesso: boolean;
  /** Public address of the MCP server; empty when not configured. */
  mcpUrl: string;
  tokenPrefix: string;
  maxActive: number;
  maxDays: number;
}

/** Answer of `POST api/AccessToken/revoke/{patId}`. */
export interface AccessTokenStatusResult {
  sucesso: boolean;
  mensagem: string | null;
  erros: string[] | null;
}

/** Default limit of active tokens (used until `list`/`settings` answers). */
export const ACCESS_TOKEN_MAX_ACTIVE = 10;
/** Maximum length of the token name. */
export const ACCESS_TOKEN_NAME_MAX = 60;
