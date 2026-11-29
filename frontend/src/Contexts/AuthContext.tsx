import { createContext, useState, useCallback, useEffect, useMemo, type PropsWithChildren } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { authService } from '../Services/authService';
import {
  ApiError, AUTH_STORAGE_KEY, AUTH_UNAUTHORIZED_EVENT, LOGIN_PATH,
  loadSession, saveSession, removeLegacySession, parseUtcDate,
} from '../Services/apiHelpers';
import type {
  AuthSession, AuthUser, UserProfile, AuthActionResult, RegisterInfo, LoginInfo,
  UpdateProfileInfo, ChangePasswordInfo, ForgotPasswordInfo, ResetPasswordInfo,
} from '../types/auth';

interface AuthContextType {
  // State
  /** Stored session (`viralt:auth`), or null when signed out or expired */
  session: AuthSession | null;
  /** Signed-in organizer (from the session; refreshed by loadProfile/updateProfile) */
  user: AuthUser | null;
  /** Full profile from `GET /me` (with createdAt), loaded on demand */
  profile: UserProfile | null;
  isAuthenticated: boolean;
  loading: boolean;
  error: string | null;
  // Methods (return a result for the caller to check `sucesso`)
  login: (info: LoginInfo) => Promise<AuthActionResult>;
  register: (info: RegisterInfo) => Promise<AuthActionResult>;
  loadProfile: () => Promise<AuthActionResult>;
  updateProfile: (info: UpdateProfileInfo) => Promise<AuthActionResult>;
  changePassword: (info: ChangePasswordInfo) => Promise<AuthActionResult>;
  forgotPassword: (info: ForgotPasswordInfo) => Promise<AuthActionResult>;
  resetPassword: (info: ResetPasswordInfo) => Promise<AuthActionResult>;
  // State management
  logout: () => void;
  clearError: () => void;
}

const AuthContext = createContext<AuthContextType | undefined>(undefined);

/** setTimeout accepts at most 2^31-1 ms (~24.8 days); longer sessions are checked on use. */
const MAX_TIMEOUT_MS = 2147483647;

const success = (mensagem: string | null = null): AuthActionResult => ({
  sucesso: true, mensagem, erros: null, status: 200,
});

const toFailure = (err: unknown): AuthActionResult => {
  if (err instanceof ApiError) {
    return { sucesso: false, mensagem: err.message, erros: err.erros, status: err.status };
  }
  return {
    sucesso: false,
    mensagem: err instanceof Error ? err.message : 'Unknown error',
    erros: null,
    status: 0,
  };
};

/** Initial session: drops the legacy NAuth key and any expired session (data-model §5). */
const initialSession = (): AuthSession | null => {
  removeLegacySession();
  return loadSession();
};

export const AuthProvider = ({ children }: PropsWithChildren) => {
  const navigate = useNavigate();
  const location = useLocation();

  const [session, setSession] = useState<AuthSession | null>(initialSession);
  const [profile, setProfile] = useState<UserProfile | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  /** Runs an API call with loading/error handling and turns it into an AuthActionResult. */
  const run = useCallback(async (action: () => Promise<string | null | void>): Promise<AuthActionResult> => {
    try {
      setLoading(true);
      setError(null);
      const mensagem = await action();
      return success(mensagem || null);
    } catch (err) {
      const failure = toFailure(err);
      setError(failure.mensagem);
      return failure;
    } finally {
      setLoading(false);
    }
  }, []);

  const login = useCallback(
    (info: LoginInfo) => run(async () => {
      const result = await authService.login(info);
      setSession(result);
      setProfile(null);
    }),
    [run],
  );

  const register = useCallback(
    (info: RegisterInfo) => run(async () => {
      const result = await authService.register(info);
      setSession(result);
      setProfile(null);
    }),
    [run],
  );

  const loadProfile = useCallback(
    () => run(async () => {
      const me = await authService.getMe();
      if (!me || typeof me.userId !== 'number') throw new Error('Invalid profile response');
      setProfile(me);
      setSession((prev): AuthSession | null => {
        if (!prev) return prev;
        const next: AuthSession = { ...prev, user: { userId: me.userId, name: me.name, email: me.email } };
        saveSession(next);
        return next;
      });
    }),
    [run],
  );

  const updateProfile = useCallback(
    (info: UpdateProfileInfo) => run(async () => {
      const updated = await authService.updateMe(info);
      if (!updated || typeof updated.userId !== 'number') throw new Error('Invalid profile response');
      setProfile((prev): UserProfile | null => (prev ? { ...prev, ...updated } : prev));
      setSession((prev): AuthSession | null => {
        if (!prev) return prev;
        const next: AuthSession = { ...prev, user: updated };
        saveSession(next);
        return next;
      });
    }),
    [run],
  );

  const changePassword = useCallback(
    (info: ChangePasswordInfo) => run(async () => { await authService.changePassword(info); }),
    [run],
  );

  const forgotPassword = useCallback(
    (info: ForgotPasswordInfo) => run(async () => {
      const result = await authService.forgotPassword(info);
      return result.mensagem;
    }),
    [run],
  );

  const resetPassword = useCallback(
    (info: ResetPasswordInfo) => run(async () => { await authService.resetPassword(info); }),
    [run],
  );

  const logout = useCallback(() => {
    authService.logout();
    setSession(null);
    setProfile(null);
  }, []);

  const clearError = useCallback(() => { setError(null); }, []);

  // A 401 on an authenticated call: the session was already cleared by handleUnauthorized.
  useEffect(() => {
    const onUnauthorized = (): void => {
      setSession(null);
      setProfile(null);
      if (location.pathname.startsWith('/account/')) return;
      const returnUrl = `${location.pathname}${location.search}`;
      navigate(`${LOGIN_PATH}?returnUrl=${encodeURIComponent(returnUrl)}`, { replace: true });
    };
    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, onUnauthorized);
    return () => window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, onUnauthorized);
  }, [location.pathname, location.search, navigate]);

  // Sign-in or sign-out in another tab.
  useEffect(() => {
    const onStorage = (event: StorageEvent): void => {
      if (event.key === AUTH_STORAGE_KEY || event.key === null) setSession(loadSession());
    };
    window.addEventListener('storage', onStorage);
    return () => window.removeEventListener('storage', onStorage);
  }, []);

  // Sign out when the session expires while the app is open.
  useEffect(() => {
    if (!session) return undefined;
    const delay = parseUtcDate(session.expiresAt) - Date.now();
    if (Number.isNaN(delay) || delay > MAX_TIMEOUT_MS) return undefined;
    const timer = window.setTimeout(logout, Math.max(0, delay));
    return () => window.clearTimeout(timer);
  }, [session, logout]);

  const value = useMemo<AuthContextType>(() => ({
    session,
    user: session ? session.user : null,
    profile,
    isAuthenticated: !!session,
    loading,
    error,
    login, register, loadProfile, updateProfile, changePassword, forgotPassword, resetPassword,
    logout, clearError,
  }), [
    session, profile, loading, error,
    login, register, loadProfile, updateProfile, changePassword, forgotPassword, resetPassword,
    logout, clearError,
  ]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
};

export default AuthContext;
