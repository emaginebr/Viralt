/**
 * Pending team invite of this browser (feature 016 fix): `/invite/:token` keeps the token while the
 * invite cannot be accepted yet (signed out or e-mail not confirmed), so that the confirmation of the
 * e-mail and the login bring the user back to the invite instead of the panel. Discarded after 30
 * days, on accept, on a definitive refusal or when the user dismisses it.
 */

export const PENDING_INVITE_KEY = 'viralt:pendingInvite';
export const PENDING_INVITE_MAX_AGE_MS = 30 * 24 * 60 * 60 * 1000;

interface StoredInvite {
  token: string;
  /** Epoch ms of the last save. */
  savedAt: number;
}

const storage = (): Storage | null => {
  try {
    return typeof window !== 'undefined' ? window.localStorage : null;
  } catch {
    return null;
  }
};

export const clearPendingInvite = (token?: string): void => {
  const store = storage();
  if (!store) return;
  try {
    if (token !== undefined && getPendingInvite() !== token) return;
    store.removeItem(PENDING_INVITE_KEY);
  } catch {
    // Storage unavailable: nothing to clear.
  }
};

/** Stores the token; saving the same token again keeps its first date (30 days from the first visit). */
export const savePendingInvite = (token: string, now: number = Date.now()): void => {
  const store = storage();
  if (!store || !token) return;
  if (getPendingInvite(now) === token) return;
  try {
    const value: StoredInvite = { token, savedAt: now };
    store.setItem(PENDING_INVITE_KEY, JSON.stringify(value));
  } catch {
    // Full or blocked storage: the panel notice (GET api/TeamInvite/pending) still covers it.
  }
};

/** The stored token, or null (missing, corrupt or older than 30 days — those are removed). */
export const getPendingInvite = (now: number = Date.now()): string | null => {
  const store = storage();
  if (!store) return null;
  let raw: string | null;
  try {
    raw = store.getItem(PENDING_INVITE_KEY);
  } catch {
    return null;
  }
  if (!raw) return null;
  try {
    const value = JSON.parse(raw) as Partial<StoredInvite> | null;
    const valid = !!value && typeof value.token === 'string' && value.token.length > 0
      && typeof value.savedAt === 'number' && now - value.savedAt <= PENDING_INVITE_MAX_AGE_MS
      && value.savedAt <= now + 60_000;
    if (valid) return value.token as string;
  } catch {
    // Corrupt value: dropped below.
  }
  try { store.removeItem(PENDING_INVITE_KEY); } catch { /* ignore */ }
  return null;
};

export const invitePath = (token: string): string => `/invite/${encodeURIComponent(token)}`;

/** `/invite/{token}` of the stored invite, or null. */
export const pendingInvitePath = (): string | null => {
  const token = getPendingInvite();
  return token ? invitePath(token) : null;
};

/**
 * Where to go after signing in / confirming the e-mail: the stored invite when there is one (unless
 * the target already is an invite), else `fallback`.
 */
export const afterAuthPath = (fallback: string): string => {
  if (fallback.startsWith('/invite/')) return fallback;
  return pendingInvitePath() ?? fallback;
};
