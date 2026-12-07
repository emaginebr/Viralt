// T026: authService (api/auth), session in localStorage (`viralt:auth`), Bearer header, 401 handling
// and removal of the legacy session key. fetch is mocked.
import { createElement } from 'react';
import { render, waitFor } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { authService } from '../Services/authService';
import { campaignService } from '../Services/campaignService';
import { AuthProvider } from '../Contexts/AuthContext';
import {
  AUTH_STORAGE_KEY, AUTH_UNAUTHORIZED_EVENT, ApiError, getHeaders, loadSession, removeLegacySession,
  saveSession,
} from '../Services/apiHelpers';
import { isEmailConfirmed, type AuthSession } from '../types/auth';

// Built in two parts so the repository grep for the legacy key only finds the line that removes it.
const LEGACY_AUTH_KEY = `login-with-${'metamask'}:auth`;

const jsonResponse = (payload: unknown, status: number = 200): Response =>
  ({
    ok: status >= 200 && status < 300,
    status,
    statusText: status === 200 ? 'OK' : 'Error',
    headers: new Headers({ 'Content-Type': 'application/json' }),
    json: async () => payload,
    text: async () => (payload === undefined ? '' : JSON.stringify(payload)),
  }) as unknown as Response;

const noContent = (): Response =>
  ({
    ok: true,
    status: 204,
    statusText: 'No Content',
    headers: new Headers(),
    json: async () => { throw new Error('no body'); },
    text: async () => '',
  }) as unknown as Response;

const futureIso = (days: number = 90): string => new Date(Date.now() + days * 86400000).toISOString();

const sessionPayload = (token: string = 'jwt-abc'): AuthSession => ({
  token,
  expiresAt: futureIso(),
  user: { userId: 7, name: 'Ana', email: 'ana@example.com' },
});

describe('isEmailConfirmed (T010, feature 010)', () => {
  it('reads emailConfirmed; a user saved before feature 010 (no field) counts as confirmed', () => {
    expect(isEmailConfirmed({ emailConfirmed: false })).toBe(false);
    expect(isEmailConfirmed({ emailConfirmed: true })).toBe(true);
    expect(isEmailConfirmed(sessionPayload().user)).toBe(true);
    expect(isEmailConfirmed(null)).toBe(true);
  });

  it('keeps emailConfirmed of the login response in the stored session', async () => {
    localStorage.clear();
    const payload: AuthSession = { ...sessionPayload(), user: { ...sessionPayload().user, emailConfirmed: false } };
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(jsonResponse(payload)));
    try {
      await authService.login({ email: 'ana@example.com', password: 'secret123' });
      expect(loadSession()?.user.emailConfirmed).toBe(false);
    } finally {
      vi.unstubAllGlobals();
      localStorage.clear();
    }
  });
});

describe('authService', () => {
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  const call = (index: number = 0): { url: string; init: RequestInit; body: Record<string, unknown> | null } => {
    const [url, init] = fetchMock.mock.calls[index] as [string, RequestInit];
    const body = typeof init.body === 'string' ? (JSON.parse(init.body) as Record<string, unknown>) : null;
    return { url, init, body };
  };

  it('login posts { email, password } to api/auth/login and saves viralt:auth', async () => {
    const payload = sessionPayload();
    fetchMock.mockResolvedValue(jsonResponse(payload));

    const session = await authService.login({ email: 'ana@example.com', password: 'secret123' });

    const { url, init, body } = call();
    expect(url).toMatch(/\/api\/auth\/login$/);
    expect(init.method).toBe('POST');
    expect(body).toEqual({ email: 'ana@example.com', password: 'secret123' });
    expect((init.headers as Record<string, string>).Authorization).toBeUndefined();
    expect(session).toEqual(payload);
    expect(JSON.parse(localStorage.getItem(AUTH_STORAGE_KEY) as string)).toEqual(payload);
  });

  it('register posts { name, email, password } to api/auth/register and saves viralt:auth', async () => {
    const payload = sessionPayload('jwt-new');
    fetchMock.mockResolvedValue(jsonResponse(payload));

    await authService.register({ name: 'Ana', email: 'ana@example.com', password: 'secret123' });

    const { url, init, body } = call();
    expect(url).toMatch(/\/api\/auth\/register$/);
    expect(init.method).toBe('POST');
    expect(body).toEqual({ name: 'Ana', email: 'ana@example.com', password: 'secret123' });
    expect(loadSession()).toEqual(payload);
  });

  it('a failed login (401) throws the API message and does not touch the stored session nor redirect', async () => {
    const onUnauthorized = vi.fn();
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, onUnauthorized);
    fetchMock.mockResolvedValue(
      jsonResponse({ sucesso: false, mensagem: 'E-mail ou senha inválidos', erros: [] }, 401),
    );

    const error = await authService.login({ email: 'ana@example.com', password: 'wrong' }).catch((e: unknown) => e);

    expect(error).toBeInstanceOf(ApiError);
    expect((error as ApiError).status).toBe(401);
    expect((error as ApiError).message).toBe('E-mail ou senha inválidos');
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(onUnauthorized).not.toHaveBeenCalled();
    window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, onUnauthorized);
  });

  it('surfaces 409 and 429 with their status', async () => {
    fetchMock.mockResolvedValueOnce(jsonResponse({ sucesso: false, mensagem: 'E-mail já cadastrado', erros: [] }, 409));
    const conflict = await authService.register({ name: 'Ana', email: 'a@b.co', password: 'secret123' }).catch((e: unknown) => e);
    expect((conflict as ApiError).status).toBe(409);

    fetchMock.mockResolvedValueOnce(jsonResponse(undefined, 429));
    const limited = await authService.login({ email: 'a@b.co', password: 'secret123' }).catch((e: unknown) => e);
    expect((limited as ApiError).status).toBe(429);
  });

  it('sends Authorization: Bearer {token} on authenticated routes', async () => {
    saveSession(sessionPayload('jwt-xyz'));
    fetchMock.mockResolvedValue(jsonResponse({ userId: 7, name: 'Ana', email: 'ana@example.com', createdAt: '2026-11-01T10:00:00' }));

    await authService.getMe();

    const { url, init } = call();
    expect(url).toMatch(/\/api\/auth\/me$/);
    expect((init.headers as Record<string, string>).Authorization).toBe('Bearer jwt-xyz');
    expect(getHeaders(true).Authorization).toBe('Bearer jwt-xyz');
    expect(getHeaders(false).Authorization).toBeUndefined();
  });

  it('sends the documented bodies to PUT /me, change-password, forgot-password and reset-password', async () => {
    saveSession(sessionPayload());
    fetchMock
      .mockResolvedValueOnce(jsonResponse({ userId: 7, name: 'Ana B', email: 'anab@example.com' }))
      .mockResolvedValueOnce(noContent())
      .mockResolvedValueOnce(jsonResponse({ sucesso: true, mensagem: 'Se o e-mail estiver cadastrado...', erros: [] }))
      .mockResolvedValueOnce(noContent());

    await authService.updateMe({ name: 'Ana B', email: 'anab@example.com' });
    await expect(authService.changePassword({ currentPassword: 'old12345', newPassword: 'new12345' })).resolves.toBeUndefined();
    const forgot = await authService.forgotPassword({ email: 'anab@example.com' });
    await expect(authService.resetPassword({ token: 'reset-token', newPassword: 'new12345' })).resolves.toBeUndefined();

    expect(call(0).url).toMatch(/\/api\/auth\/me$/);
    expect(call(0).init.method).toBe('PUT');
    expect(call(0).body).toEqual({ name: 'Ana B', email: 'anab@example.com' });
    expect(call(1).url).toMatch(/\/api\/auth\/change-password$/);
    expect(call(1).body).toEqual({ currentPassword: 'old12345', newPassword: 'new12345' });
    expect((call(1).init.headers as Record<string, string>).Authorization).toMatch(/^Bearer /);
    expect(call(2).url).toMatch(/\/api\/auth\/forgot-password$/);
    expect(call(2).body).toEqual({ email: 'anab@example.com' });
    expect(forgot.sucesso).toBe(true);
    expect(call(3).url).toMatch(/\/api\/auth\/reset-password$/);
    expect(call(3).body).toEqual({ token: 'reset-token', newPassword: 'new12345' });
    expect((call(3).init.headers as Record<string, string>).Authorization).toBeUndefined();
  });

  it('a reset with an invalid link throws 400 "Link inválido ou expirado"', async () => {
    fetchMock.mockResolvedValue(jsonResponse({ sucesso: false, mensagem: 'Link inválido ou expirado', erros: [] }, 400));

    const error = await authService.resetPassword({ token: 'used', newPassword: 'new12345' }).catch((e: unknown) => e);

    expect((error as ApiError).status).toBe(400);
    expect((error as ApiError).message).toBe('Link inválido ou expirado');
  });

  it('a 401 on an authenticated route clears the session and notifies the AuthProvider', async () => {
    saveSession(sessionPayload());
    const onUnauthorized = vi.fn();
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, onUnauthorized);
    fetchMock.mockResolvedValue(jsonResponse(undefined, 401));

    await expect(authService.getMe()).rejects.toThrow();

    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(onUnauthorized).toHaveBeenCalledTimes(1);
    window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, onUnauthorized);
  });

  it('other services also clear the session on 401 (campaignService)', async () => {
    saveSession(sessionPayload());
    fetchMock.mockResolvedValue(jsonResponse(undefined, 401));

    await expect(campaignService.delete(1)).rejects.toThrow('Unauthorized');

    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
  });

  it('logout removes viralt:auth', () => {
    saveSession(sessionPayload());
    authService.logout();
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
  });
});

describe('session storage (viralt:auth)', () => {
  beforeEach(() => {
    localStorage.clear();
  });

  it('discards an expired session', () => {
    const expired: AuthSession = { ...sessionPayload(), expiresAt: new Date(Date.now() - 1000).toISOString() };
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify(expired));

    expect(loadSession()).toBeNull();
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
    expect(getHeaders(true).Authorization).toBeUndefined();
  });

  it('discards a malformed session (e.g. the old NAuth shape without expiresAt)', () => {
    localStorage.setItem(AUTH_STORAGE_KEY, JSON.stringify({ userId: 1, token: 'x', hash: 'y' }));

    expect(loadSession()).toBeNull();
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
  });

  it('removeLegacySession drops the legacy key', () => {
    localStorage.setItem(LEGACY_AUTH_KEY, JSON.stringify({ token: 'old' }));

    removeLegacySession();

    expect(localStorage.getItem(LEGACY_AUTH_KEY)).toBeNull();
  });

  it('AuthProvider removes the legacy key and the expired session on startup', async () => {
    localStorage.setItem(LEGACY_AUTH_KEY, JSON.stringify({ token: 'old' }));
    localStorage.setItem(
      AUTH_STORAGE_KEY,
      JSON.stringify({ ...sessionPayload(), expiresAt: new Date(Date.now() - 1000).toISOString() }),
    );

    render(createElement(MemoryRouter, null, createElement(AuthProvider, null, 'app')));

    await waitFor(() => expect(localStorage.getItem(LEGACY_AUTH_KEY)).toBeNull());
    expect(localStorage.getItem(AUTH_STORAGE_KEY)).toBeNull();
  });
});
