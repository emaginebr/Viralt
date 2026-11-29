import type { TFunction } from 'i18next';
import type { AuthActionResult } from '../types/auth';

/** Same rule used by the participant form (CampaignJoinForm). */
export const EMAIL_PATTERN = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

type Translate = TFunction;

/**
 * Translated message for a failed AuthContext call.
 * - 429 (rate limit) and 0 (network) always use the generic translated texts;
 * - `byStatus` maps the statuses the screen knows (401 login, 409 e-mail in use…) to i18n keys;
 * - a 400 with `erros` shows the validation messages of the API;
 * - otherwise the API `mensagem`, or the generic text.
 */
export const authErrorMessage = (
  t: Translate,
  result: AuthActionResult,
  byStatus: Partial<Record<number, string>> = {},
): string => {
  if (result.status === 429) return t('account.errors.tooManyRequests');
  const key = byStatus[result.status];
  if (key) return t(key);
  if (result.status === 0) return t('account.errors.generic');
  if (result.status === 400 && result.erros && result.erros.length > 0) return result.erros.join(' ');
  return result.mensagem || t('account.errors.generic');
};

/**
 * Safe post-login destination: only same-app paths ("/campaigns"), never "//host" or a full URL
 * (open redirect). Falls back to the panel dashboard.
 */
export const safeReturnUrl = (value: string | null, fallback: string = '/admin/dashboard'): string => {
  if (!value || !value.startsWith('/') || value.startsWith('//') || value.startsWith('/\\')) return fallback;
  if (value.startsWith('/account/login') || value === '/account') return fallback;
  return value;
};
