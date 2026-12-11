import { createContext, useState, useCallback, useEffect, useMemo, type PropsWithChildren } from 'react';
import { useLocation, useNavigate } from 'react-router-dom';
import { authService } from '../Services/authService';
import {
  ApiError, AUTH_STORAGE_KEY, AUTH_UNAUTHORIZED_EVENT, EMAIL_NOT_CONFIRMED_EVENT, LOGIN_PATH,
  loadSession, saveSession, removeLegacySession, parseUtcDate,
} from '../Services/apiHelpers';
import { isEmailConfirmed } from '../types/auth';
import type {
  AuthSession, AuthUser, UserProfile, AuthActionResult, RegisterInfo, LoginInfo,
  UpdateProfileInfo, ChangePasswordInfo, ForgotPasswordInfo, ResetPasswordInfo,
} from '../types/auth';
import type { EmailSendOutcome } from '../types/campaignEntry';

interface AuthContextType {
  // State
  /** Stored session (`viralt:auth`), or null when signed out or expired */
  session: AuthSession | null;
  /** Signed-in organizer (from the session; refreshed by loadProfile/updateProfile) */
  user: AuthUser | null;
  /** Full profile from `GET /me` (with createdAt), loaded on demand */
  profile: UserProfile | null;
  isAuthenticated: boolean;
  /**
   * Feature 010: the organizer's e-mail is confirmed (true when signed out or for a session saved
   * before the feature, until `GET /me` answers). False shows the panel notice.
   */
  emailConfirmed: boolean;
  loading: boolean;
  error: string | null;
  /** Feature 010: confirms the account e-mail with the link code (anonymous); refusals keep `code`. */
  confirmEmail: (code: string) => Promise<AuthActionResult>;
  /** Feature 010: new confirmation link (Bearer); 429 comes as `CONFIRMATION_RATE_LIMITED` + seconds. */
  resendConfirmation: () => Promise<EmailSendOutcome>;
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
    return { sucesso: false, mensagem: err.message, erros: err.erros, status: err.status, code: err.code };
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
        const next: AuthSession = {
          ...prev,
          user: { userId: me.userId, name: me.name, email: me.email, emailConfirmed: me.emailConfirmed },
        };
        saveSession(next);
        return next;
      });
    }),
    [run],
  );

  const updateProfile = useCallback(
    (info: UpdateProfileInfo) => run(async () => {
      const answer = await authService.updateMe(info);
      if (!answer || typeof answer.userId !== 'number') throw new Error('Invalid profile response');
      // A new e-mail is not confirmed (feature 010), also if an older API omits the field.
      const stored = loadSession();
      const normalize = (value: string | undefined): string => (value ?? '').trim().toLowerCase();
      const emailChanged = !!stored && normalize(stored.user.email) !== normalize(answer.email);
      const updated: AuthUser = {
        ...answer,
        emailConfirmed: answer.emailConfirmed ?? (emailChanged ? false : stored?.user.emailConfirmed),
      };
      setProfile((current): UserProfile | null => (
        current ? { ...current, ...updated, emailConfirmed: updated.emailConfirmed !== false } : current
      ));
      setSession((prev): AuthSession | null => {
        if (!prev) return prev;
        const next: AuthSession = { ...prev, user: updated };
        saveSession(next);
        return next;
      });
    }),
    [run],
  );

  /** Marks the signed-in organizer's e-mail as confirmed (session + profile). */
  const markEmailConfirmed = useCallback(() => {
    setSession((prev): AuthSession | null => {
      if (!prev) return prev;
      const next: AuthSession = { ...prev, user: { ...prev.user, emailConfirmed: true } };
      saveSession(next);
      return next;
    });
    setProfile((current): UserProfile | null => (current ? { ...current, emailConfirmed: true } : current));
  }, []);

  const confirmEmail = useCallback(async (code: string): Promise<AuthActionResult> => {
    try {
      const result = await authService.confirmEmail(code);
      // The link may belong to another account: the session state comes from GET /me when signed in.
      if (loadSession()) {
        try {
          const me = await authService.getMe();
          if (me && typeof me.userId === 'number') {
            setProfile(me);
            setSession((prev): AuthSession | null => {
              if (!prev) return prev;
              const next: AuthSession = {
                ...prev,
                user: { userId: me.userId, name: me.name, email: me.email, emailConfirmed: me.emailConfirmed },
              };
              saveSession(next);
              return next;
            });
          }
        } catch {
          markEmailConfirmed();
        }
      }
      return { ...success(result?.mensagem ?? null), code: null };
    } catch (err) {
      return toFailure(err);
    }
  }, [markEmailConfirmed]);

  const resendConfirmation = useCallback(async (): Promise<EmailSendOutcome> => {
    try {
      await authService.resendConfirmation();
      return { ok: true };
    } catch (err) {
      if (err instanceof ApiError) {
        if (err.code === 'EMAIL_ALREADY_CONFIRMED') {
          markEmailConfirmed();
          return { ok: false, code: err.code };
        }
        if (err.status === 429 || err.code === 'CONFIRMATION_RATE_LIMITED') {
          return { ok: false, code: 'CONFIRMATION_RATE_LIMITED', retryAfterSeconds: err.retryAfterSeconds };
        }
        if (err.code) return { ok: false, code: err.code, network: err.status >= 500 };
      }
      return { ok: false, network: true };
    }
  }, [markEmailConfirmed]);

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

  // Feature 016: a panel call answered 403 EMAIL_NOT_CONFIRMED. The session turns unconfirmed (so
  // RequireAuth sends the organizer to /account/confirm-email) and GET /me refreshes the real state.
  useEffect(() => {
    const onEmailNotConfirmed = (): void => {
      setSession((prev): AuthSession | null => {
        if (!prev || prev.user.emailConfirmed === false) return prev;
        const next: AuthSession = { ...prev, user: { ...prev.user, emailConfirmed: false } };
        saveSession(next);
        return next;
      });
      setProfile((current): UserProfile | null => (current ? { ...current, emailConfirmed: false } : current));
      void loadProfile();
    };
    window.addEventListener(EMAIL_NOT_CONFIRMED_EVENT, onEmailNotConfirmed);
    return () => window.removeEventListener(EMAIL_NOT_CONFIRMED_EVENT, onEmailNotConfirmed);
  }, [loadProfile]);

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
    emailConfirmed: isEmailConfirmed(session?.user),
    loading,
    error,
    login, register, loadProfile, updateProfile, changePassword, forgotPassword, resetPassword,
    confirmEmail, resendConfirmation,
    logout, clearError,
  }), [
    session, profile, loading, error,
    login, register, loadProfile, updateProfile, changePassword, forgotPassword, resetPassword,
    confirmEmail, resendConfirmation,
    logout, clearError,
  ]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
};

export default AuthContext;
