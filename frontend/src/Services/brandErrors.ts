import type { TFunction } from 'i18next';
import { ApiError } from './apiHelpers';

/** Codes with a translated text in `brands.errors.<CODE>` (docs/design/brands.md §11). */
const TRANSLATED_CODES = new Set<string>([
  'BRAND_REQUIRED',
  'BRAND_NOT_FOUND',
  'BRAND_LIMIT_REACHED',
  'BRAND_HAS_CAMPAIGNS',
  'BRAND_CHANGE_NOT_ALLOWED',
  'BRAND_PROFILE_MISSING',
  'BRAND_PROFILE_IN_USE',
  'URL_NOT_FROM_BRAND',
  'INVALID_BRAND_PROFILE',
]);

/** `code` of an API refusal, or null. */
export const brandErrorCode = (err: unknown): string | null => (err instanceof ApiError ? err.code : null);

/**
 * Message of a brand refusal: `brands.errors.<CODE>` when the code is known, else the server
 * `mensagem`, else the generic "Algo deu errado".
 */
export const brandErrorMessage = (t: TFunction, err: unknown, params: Record<string, unknown> = {}): string => {
  const code = brandErrorCode(err);
  if (code && TRANSLATED_CODES.has(code)) return t(`brands.errors.${code}`, params);
  if (err instanceof ApiError && err.message && err.status !== 0) return err.message;
  return t('brands.errors.generic');
};
