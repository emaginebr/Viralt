import type {
  AuthSession, AuthUser, UserProfile, RegisterInfo, LoginInfo, UpdateProfileInfo,
  ChangePasswordInfo, ForgotPasswordInfo, ResetPasswordInfo, StatusResult,
} from '../types/auth';
import {
  getApiUrl, getHeaders, handleUnauthorized, readApiError, saveSession, clearSession,
} from './apiHelpers';

const API_BASE = `${getApiUrl()}/api/auth`;

interface AuthServiceConfig {
  onUnauthorized?: () => void;
}

/**
 * Auth Service — organizer authentication against `api/auth` (contracts/auth-api.md).
 * Failed calls throw an `ApiError` with the HTTP status and the `{ mensagem, erros }` of the body.
 */
class AuthService {
  private config: AuthServiceConfig;

  constructor(config: AuthServiceConfig = { onUnauthorized: handleUnauthorized }) {
    this.config = config;
  }

  /**
   * @param authenticated Bearer route: a 401 means the session is no longer valid. On anonymous
   * routes (login) a 401 is just the generic "E-mail ou senha inválidos" answer.
   */
  private async handleResponse<T>(response: Response, authenticated: boolean): Promise<T> {
    if (response.status === 401 && authenticated) {
      this.config.onUnauthorized?.();
    }
    if (!response.ok) {
      throw await readApiError(response);
    }
    if (response.status === 204) {
      return undefined as T;
    }
    return response.json() as Promise<T>;
  }

  /** Create an organizer account; the returned session is saved in localStorage (`viralt:auth`). */
  async register(info: RegisterInfo): Promise<AuthSession> {
    const response = await fetch(`${API_BASE}/register`, {
      method: 'POST', headers: getHeaders(), body: JSON.stringify(info),
    });
    const session = await this.handleResponse<AuthSession>(response, false);
    saveSession(session);
    return session;
  }

  /** Sign in with e-mail and password; the returned session is saved in localStorage. */
  async login(info: LoginInfo): Promise<AuthSession> {
    const response = await fetch(`${API_BASE}/login`, {
      method: 'POST', headers: getHeaders(), body: JSON.stringify(info),
    });
    const session = await this.handleResponse<AuthSession>(response, false);
    saveSession(session);
    return session;
  }

  /** Forget the local session (the JWT is stateless: there is no logout endpoint). */
  logout(): void {
    clearSession();
  }

  /** Current organizer (`GET /me`) */
  async getMe(): Promise<UserProfile> {
    const response = await fetch(`${API_BASE}/me`, { headers: getHeaders(true) });
    return this.handleResponse<UserProfile>(response, true);
  }

  /** Update name and e-mail of the current organizer (`PUT /me`); 409 when the e-mail is in use. */
  async updateMe(info: UpdateProfileInfo): Promise<AuthUser> {
    const response = await fetch(`${API_BASE}/me`, {
      method: 'PUT', headers: getHeaders(true), body: JSON.stringify(info),
    });
    return this.handleResponse<AuthUser>(response, true);
  }

  /** Change the password; 400 when the current password is wrong. */
  async changePassword(info: ChangePasswordInfo): Promise<void> {
    const response = await fetch(`${API_BASE}/change-password`, {
      method: 'POST', headers: getHeaders(true), body: JSON.stringify(info),
    });
    await this.handleResponse<void>(response, true);
  }

  /** Ask for the reset link; the answer is the same whether the e-mail exists or not. */
  async forgotPassword(info: ForgotPasswordInfo): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/forgot-password`, {
      method: 'POST', headers: getHeaders(), body: JSON.stringify(info),
    });
    return this.handleResponse<StatusResult>(response, false);
  }

  /**
   * Feature 010: confirms the account e-mail with the code of the link (`/account/confirm-email?code=`,
   * anonymous). 400 with `code` `INVALID_CONFIRMATION_LINK`, `CONFIRMATION_LINK_EXPIRED` or
   * `CONFIRMATION_LINK_USED` throws an `ApiError`.
   */
  async confirmEmail(code: string): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/confirm-email`, {
      method: 'POST', headers: getHeaders(), body: JSON.stringify({ code }),
    });
    return this.handleResponse<StatusResult>(response, false);
  }

  /**
   * Feature 010: sends a new confirmation link to the account e-mail (Bearer). 429
   * `CONFIRMATION_RATE_LIMITED` (with `retryAfterSeconds`), 400 `EMAIL_ALREADY_CONFIRMED` and 502
   * `SEND_FAILED` throw an `ApiError`.
   */
  async resendConfirmation(): Promise<StatusResult> {
    const response = await fetch(`${API_BASE}/resend-confirmation`, {
      method: 'POST', headers: getHeaders(true),
    });
    return this.handleResponse<StatusResult>(response, true);
  }

  /** Set a new password with the single-use token of the e-mail link; 400 "Link inválido ou expirado". */
  async resetPassword(info: ResetPasswordInfo): Promise<void> {
    const response = await fetch(`${API_BASE}/reset-password`, {
      method: 'POST', headers: getHeaders(), body: JSON.stringify(info),
    });
    await this.handleResponse<void>(response, false);
  }
}

export const authService = new AuthService();
export default AuthService;
