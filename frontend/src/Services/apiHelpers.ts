import i18next from 'i18next';
import type { AuthSession, StatusResult } from '../types/auth';
import type { PlanLimitInfo, PlanLimitKind } from '../types/billing';

/** Organizer session in localStorage (data-model §5): `{ token, expiresAt, user }`. */
export const AUTH_STORAGE_KEY = 'viralt:auth';
/** Fired on `window` when an authenticated call answers 401 (AuthProvider redirects to the login). */
export const AUTH_UNAUTHORIZED_EVENT = 'viralt:unauthorized';
export const LOGIN_PATH = '/account/login';

const PARTICIPANT_TOKEN_PREFIX = 'viralt:participant:';
/** Suffix of the key that keeps the participant's public referral code next to the secret token. */
const PARTICIPANT_REFERRAL_SUFFIX = ':ref';

/**
 * Get the API base URL from environment (no trailing slash).
 * Empty `VITE_API_URL` = same origin: requests go to `/api/...` and `/graphql` on the current host.
 */
export const getApiUrl = (): string => {
  return (import.meta.env.VITE_API_URL || '').replace(/\/+$/, '');
};

/** Parses an ISO date as UTC when it has no zone designator (the API serializes UTC). */
export const parseUtcDate = (value: string | null | undefined): number => {
  if (!value) return Number.NaN;
  const hasZone = /([zZ]|[+-]\d{2}:?\d{2})$/.test(value);
  return Date.parse(hasZone ? value : `${value}Z`);
};

/** True when the session has no valid `expiresAt` or it is already in the past. */
export const isSessionExpired = (session: AuthSession, now: number = Date.now()): boolean => {
  const expiresAt = parseUtcDate(session.expiresAt);
  return Number.isNaN(expiresAt) || expiresAt <= now;
};

const isAuthSession = (value: unknown): value is AuthSession => {
  if (!value || typeof value !== 'object') return false;
  const session = value as Partial<AuthSession>;
  return (
    typeof session.token === 'string' &&
    session.token.length > 0 &&
    typeof session.expiresAt === 'string' &&
    !!session.user &&
    typeof session.user.userId === 'number'
  );
};

/** Removes the session key of the old NAuth/MonexUp frontend, if it is still in the browser. */
export const removeLegacySession = (): void => {
  try {
    localStorage.removeItem('login-with-metamask:auth');
  } catch {
    /* storage unavailable */
  }
};

/** Clear the organizer session from localStorage */
export const clearSession = (): void => {
  try {
    localStorage.removeItem(AUTH_STORAGE_KEY);
  } catch {
    /* storage unavailable */
  }
};

/** Save the organizer session to localStorage */
export const saveSession = (session: AuthSession): void => {
  try {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(session));
  } catch {
    /* storage unavailable: the session lives only in memory */
  }
};

/**
 * Load the organizer session from localStorage. A malformed or expired session is removed and
 * `null` is returned.
 */
export const loadSession = (): AuthSession | null => {
  let raw: string | null;
  try {
    raw = localStorage.getItem(AUTH_STORAGE_KEY);
  } catch {
    return null;
  }
  if (!raw) return null;
  try {
    const parsed: unknown = JSON.parse(raw);
    if (isAuthSession(parsed) && !isSessionExpired(parsed)) return parsed;
  } catch {
    /* malformed JSON: dropped below */
  }
  clearSession();
  return null;
};

/** JWT of the current (non-expired) session, or null. */
export const getToken = (): string | null => {
  const session = loadSession();
  return session ? session.token : null;
};

/** Logged-in organizer id from the stored session, or null. */
export const getSessionUserId = (): number | null => {
  const session = loadSession();
  return session ? session.user.userId : null;
};

/**
 * Get request headers.
 * @param auth If true, includes `Authorization: Bearer {token}` with the stored session token.
 * @param json If false, omits `Content-Type` (multipart uploads: the browser sets the boundary).
 */
export const getHeaders = (auth: boolean = false, json: boolean = true): Record<string, string> => {
  const headers: Record<string, string> = {};
  if (json) headers['Content-Type'] = 'application/json';
  if (auth) {
    const token = getToken();
    if (token) headers['Authorization'] = `Bearer ${token}`;
  }
  return headers;
};

/**
 * Called when an authenticated request answers 401: clears the session and notifies the
 * AuthProvider, which redirects to `/account/login`.
 */
export const handleUnauthorized = (): void => {
  clearSession();
  if (typeof window !== 'undefined') {
    window.dispatchEvent(new Event(AUTH_UNAUTHORIZED_EVENT));
  }
};

/** Error of a non-2xx API response, with the `{ sucesso: false, mensagem, erros }` body. */
export class ApiError extends Error {
  readonly status: number;
  readonly erros: string[] | null;
  /** Machine code of the refusal, when the body has one (e.g. 409 `SUBMISSION_ALREADY_REVIEWED`). */
  readonly code: string | null;
  /**
   * Seconds to wait before trying again (feature 010: 429 `CONFIRMATION_RATE_LIMITED`), from the
   * body `retryAfterSeconds` or the `Retry-After` header; null when the answer has none.
   */
  readonly retryAfterSeconds: number | null;
  /**
   * Network of a brand refusal (feature 014: `BRAND_PROFILE_MISSING` carries the network whose
   * profile is missing; null when the brand website is missing or the body has none).
   */
  readonly network: number | null;
  /** Feature 017: details of a 403 `PLAN_LIMIT_REACHED` (`limit`, `current`, `max`, `requiredPlan`). */
  readonly planLimit: PlanLimitInfo | null;

  constructor(
    status: number,
    message: string,
    erros: string[] | null = null,
    code: string | null = null,
    retryAfterSeconds: number | null = null,
    network: number | null = null,
    planLimit: PlanLimitInfo | null = null,
  ) {
    super(message);
    this.name = 'ApiError';
    this.status = status;
    this.erros = erros;
    this.code = code;
    this.retryAfterSeconds = retryAfterSeconds;
    this.network = network;
    this.planLimit = planLimit;
  }
}

/** Feature 017: code of the plan limit refusal (403). */
export const PLAN_LIMIT_REACHED_CODE = 'PLAN_LIMIT_REACHED';

/**
 * Fired on `window` (detail = `PlanLimitEventDetail`) when a panel call answers 403
 * `PLAN_LIMIT_REACHED`: the BillingProvider refreshes the subscription (usage). The toast with
 * "Ver planos" is shown by the caller (`usePlanLimitToast`), which knows the action.
 */
export const PLAN_LIMIT_EVENT = 'viralt:plan-limit';

/** Detail of `PLAN_LIMIT_EVENT`. */
export interface PlanLimitEventDetail {
  message: string;
  planLimit: PlanLimitInfo;
}

const PLAN_LIMIT_KINDS: readonly PlanLimitKind[] = ['campaigns', 'brands', 'team', 'mcp', 'social'];

/** `limit`/`current`/`max`/`requiredPlan` of a `PLAN_LIMIT_REACHED` body, or null. */
export const toPlanLimitInfo = (body: Record<string, unknown> | null | undefined): PlanLimitInfo | null => {
  if (!body || body.code !== PLAN_LIMIT_REACHED_CODE) return null;
  const limit = typeof body.limit === 'string' ? body.limit.toLowerCase() as PlanLimitKind : null;
  const toCount = (value: unknown): number | null =>
    (typeof value === 'number' && Number.isFinite(value) && value >= 0 ? value : null);
  return {
    limit: limit && PLAN_LIMIT_KINDS.includes(limit) ? limit : null,
    current: toCount(body.current),
    max: toCount(body.max),
    requiredPlan: typeof body.requiredPlan === 'string' && body.requiredPlan ? body.requiredPlan : null,
  };
};

/** True for a 403 `PLAN_LIMIT_REACHED` (feature 017). */
export const isPlanLimitError = (error: unknown): error is ApiError =>
  error instanceof ApiError && error.status === 403 && error.code === PLAN_LIMIT_REACHED_CODE;

/** Notifies `PLAN_LIMIT_EVENT` listeners (BillingProvider). */
export const notifyPlanLimit = (error: ApiError): void => {
  if (typeof window === 'undefined') return;
  const planLimit = error.planLimit ?? { limit: null, current: null, max: null, requiredPlan: null };
  const detail: PlanLimitEventDetail = { message: error.message, planLimit };
  window.dispatchEvent(new CustomEvent<PlanLimitEventDetail>(PLAN_LIMIT_EVENT, { detail }));
};

/**
 * Fired on `window` when a panel (Bearer) call answers 403 `EMAIL_NOT_CONFIRMED` (feature 016): the
 * AuthProvider marks the session as unconfirmed and reloads the profile, and `RequireAuth` sends the
 * organizer to `/account/confirm-email`.
 */
export const EMAIL_NOT_CONFIRMED_EVENT = 'viralt:email-not-confirmed';
export const EMAIL_NOT_CONFIRMED_CODE = 'EMAIL_NOT_CONFIRMED';

/** True for the "account e-mail not confirmed" refusal of a panel call. */
export const isEmailNotConfirmedError = (error: unknown): boolean =>
  error instanceof ApiError && error.status === 403 && error.code === EMAIL_NOT_CONFIRMED_CODE;

/** Notifies the AuthProvider that the account e-mail is not confirmed. */
export const notifyEmailNotConfirmed = (): void => {
  if (typeof window !== 'undefined') {
    window.dispatchEvent(new Event(EMAIL_NOT_CONFIRMED_EVENT));
  }
};

/**
 * Panel services: returns the error unchanged, notifying the AuthProvider first when it is a 403
 * `EMAIL_NOT_CONFIRMED`. Use as `throw panelError(await readApiError(response))`. Never for the
 * public (participant) routes, whose `EMAIL_NOT_CONFIRMED` is about the participant.
 */
export const panelError = <E>(error: E): E => {
  if (isEmailNotConfirmedError(error)) notifyEmailNotConfirmed();
  if (isPlanLimitError(error)) notifyPlanLimit(error);
  if (isAccessDeniedError(error)) return toAccessDeniedError(error) as unknown as E;
  return error;
};

/**
 * Feature 016: fired on `window` (detail `{ code }`) when a panel call answers 403
 * `ACCESS_WRITE_REQUIRED` / `ACCESS_OWNER_REQUIRED` (permission removed while the page was open):
 * pages listening to it reload the `access` of the brand/campaign.
 */
export const ACCESS_DENIED_EVENT = 'viralt:access-denied';
export const ACCESS_DENIED_CODES: readonly string[] = ['ACCESS_WRITE_REQUIRED', 'ACCESS_OWNER_REQUIRED'];

/** True for the team access refusals (403 `ACCESS_WRITE_REQUIRED` / `ACCESS_OWNER_REQUIRED`). */
export const isAccessDeniedError = (error: unknown): error is ApiError =>
  error instanceof ApiError && error.status === 403 && error.code !== null && ACCESS_DENIED_CODES.includes(error.code);

/**
 * Same error with the clear message of `access.errors.{code}` (so every page that shows
 * `error.message` says "Você não tem mais permissão para editar esta marca."), after notifying the
 * listeners. Without loaded translations the API message is kept.
 */
const toAccessDeniedError = (error: ApiError): ApiError => {
  if (typeof window !== 'undefined') {
    window.dispatchEvent(new CustomEvent(ACCESS_DENIED_EVENT, { detail: { code: error.code } }));
  }
  const key = `access.errors.${error.code}`;
  // Same instance (subclasses such as BrandApiError keep their extra fields).
  if (i18next.isInitialized && i18next.exists(key)) error.message = i18next.t(key);
  return error;
};

/** `network` of an error body: a positive integer, or null. */
export const toErrorNetwork = (value: unknown): number | null =>
  (typeof value === 'number' && Number.isInteger(value) && value > 0 ? value : null);

/** Positive whole seconds, or null. */
const toRetrySeconds = (value: unknown): number | null => {
  const seconds = typeof value === 'string' && value.trim() !== '' ? Number(value) : value;
  return typeof seconds === 'number' && Number.isFinite(seconds) && seconds > 0 ? Math.ceil(seconds) : null;
};

/** `Retry-After` in seconds (the HTTP-date form is ignored). */
const retryAfterHeader = (response: Response): number | null => {
  try {
    return toRetrySeconds(response.headers?.get?.('Retry-After') ?? null);
  } catch {
    return null;
  }
};

/**
 * Builds an ApiError from a failed response, reading `mensagem`/`erros`/`code`/`retryAfterSeconds`
 * when the body is JSON.
 */
export const readApiError = async (response: Response): Promise<ApiError> => {
  let text = '';
  try {
    text = await response.text();
  } catch {
    /* no body */
  }
  const headerRetry = retryAfterHeader(response);
  if (text) {
    try {
      const body = JSON.parse(text) as Partial<StatusResult> & {
        code?: unknown; retryAfterSeconds?: unknown; network?: unknown; limit?: unknown; current?: unknown; max?: unknown; requiredPlan?: unknown;
      };
      if (body && typeof body === 'object' && (body.mensagem || body.erros || typeof body.code === 'string')) {
        const erros = Array.isArray(body.erros) ? body.erros : null;
        const code = typeof body.code === 'string' && body.code ? body.code : null;
        const message = body.mensagem || (erros && erros.length > 0 ? erros.join(' ') : '');
        const retry = toRetrySeconds(body.retryAfterSeconds) ?? headerRetry;
        return new ApiError(
          response.status,
          message || response.statusText || 'Request failed',
          erros,
          code,
          retry,
          toErrorNetwork(body.network),
          toPlanLimitInfo(body as Record<string, unknown>),
        );
      }
    } catch {
      /* plain-text body */
    }
  }
  return new ApiError(response.status, text || response.statusText || 'Request failed', null, null, headerRetry);
};

/**
 * Participant token (returned by POST /api/Public/register), kept per campaign slug so a returning
 * visitor keeps their entries. The public referral code (`referralLink` of the same response) is
 * kept next to it, so the `?ref=` link survives a reload; the secret token never goes in a link.
 * Storage errors (private mode, blocked third-party storage in the widget iframe) are ignored:
 * the values then live only in memory.
 */
export const saveParticipantToken = (slug: string, token: string, referralCode: string | null = null): void => {
  try {
    localStorage.setItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}`, token);
    const referralKey = `${PARTICIPANT_TOKEN_PREFIX}${slug}${PARTICIPANT_REFERRAL_SUFFIX}`;
    if (referralCode) localStorage.setItem(referralKey, referralCode);
    else localStorage.removeItem(referralKey);
  } catch {
    /* storage unavailable */
  }
};

/** Stored participant token for a campaign slug, or null. */
export const loadParticipantToken = (slug: string): string | null => {
  try {
    return localStorage.getItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}`);
  } catch {
    return null;
  }
};

/** Stored public referral code of the participant for a campaign slug, or null. */
export const loadParticipantReferralCode = (slug: string): string | null => {
  try {
    return localStorage.getItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}${PARTICIPANT_REFERRAL_SUFFIX}`);
  } catch {
    return null;
  }
};

/** Suffix of the flag "registered without e-mail" (feature 010): only a boolean, never the address. */
const PARTICIPANT_NO_EMAIL_SUFFIX = ':noemail';

/**
 * Remembers whether the participant registered with an e-mail (feature 010): a mandatory "Confirmar
 * e-mail" task does not block the others for a participant without e-mail (server rule), and the
 * page needs to know it after a reload. Only the flag is kept, never the address.
 */
export const saveParticipantHasEmail = (slug: string, hasEmail: boolean): void => {
  try {
    const key = `${PARTICIPANT_TOKEN_PREFIX}${slug}${PARTICIPANT_NO_EMAIL_SUFFIX}`;
    if (hasEmail) localStorage.removeItem(key);
    else localStorage.setItem(key, '1');
  } catch {
    /* storage unavailable */
  }
};

/** False when the participant of the slug is known to have registered without e-mail; true otherwise. */
export const loadParticipantHasEmail = (slug: string): boolean => {
  try {
    return localStorage.getItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}${PARTICIPANT_NO_EMAIL_SUFFIX}`) !== '1';
  } catch {
    return true;
  }
};

/** Forget the participant token (and referral code) of a campaign slug. */
export const clearParticipantToken = (slug: string): void => {
  try {
    localStorage.removeItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}`);
    localStorage.removeItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}${PARTICIPANT_REFERRAL_SUFFIX}`);
    localStorage.removeItem(`${PARTICIPANT_TOKEN_PREFIX}${slug}${PARTICIPANT_NO_EMAIL_SUFFIX}`);
  } catch {
    /* storage unavailable */
  }
};

/** Public referral link of a campaign: `{origin}/c/{slug}?ref={referralCode}` (contracts/referral.md). */
export const buildReferralLink = (origin: string, slug: string, referralCode: string): string =>
  `${origin}/c/${encodeURIComponent(slug)}?ref=${encodeURIComponent(referralCode)}`;
