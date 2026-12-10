import { parseUtcDate } from '../../Services/apiHelpers';

/** Expiration presets of the creation modal (calendar days from today) plus the custom date. */
export type ExpiryOption = '7' | '30' | '90' | '365' | 'custom';

export const EXPIRY_OPTIONS: ExpiryOption[] = ['7', '30', '90', '365', 'custom'];
export const DEFAULT_EXPIRY: ExpiryOption = '90';
/** Farthest custom date: today + 365 days. */
export const MAX_EXPIRY_DAYS = 365;

/** BCP 47 locale for Intl from the i18next language (pt → pt-BR). */
export const toLocale = (language: string | undefined): string => {
  const code = (language || 'pt').split('-')[0];
  if (code === 'en') return 'en';
  if (code === 'es') return 'es';
  return 'pt-BR';
};

/** Local midnight of the given date. */
export const startOfDay = (date: Date): Date => new Date(date.getFullYear(), date.getMonth(), date.getDate());

/** Local date `days` calendar days after `date` (midnight). */
export const addDays = (date: Date, days: number): Date =>
  new Date(date.getFullYear(), date.getMonth(), date.getDate() + days);

/** `YYYY-MM-DD` of a local date (value of `<input type="date">`). */
export const toDateInputValue = (date: Date): string => {
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${date.getFullYear()}-${month}-${day}`;
};

/** Local midnight of a `YYYY-MM-DD` value, or null when invalid. */
export const fromDateInputValue = (value: string): Date | null => {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value);
  if (!match) return null;
  const date = new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
  return Number.isNaN(date.getTime()) ? null : date;
};

/**
 * Local day chosen in the modal: today + N for the presets, the custom date otherwise. Returns null
 * when the custom date is empty or outside tomorrow … today + 365.
 */
export const resolveExpiryDay = (option: ExpiryOption, customDate: string, today: Date = new Date()): Date | null => {
  const base = startOfDay(today);
  if (option !== 'custom') return addDays(base, Number(option));
  const chosen = fromDateInputValue(customDate);
  if (!chosen) return null;
  if (chosen.getTime() <= base.getTime()) return null;
  if (chosen.getTime() > addDays(base, MAX_EXPIRY_DAYS).getTime()) return null;
  return chosen;
};

/** End of the chosen day (23:59:59 in the browser time zone) as ISO UTC: the `expiresAt` sent to the API. */
export const endOfDayIso = (day: Date): string =>
  new Date(day.getFullYear(), day.getMonth(), day.getDate(), 23, 59, 59).toISOString();

/** Medium date in the active language; API dates without zone are UTC. */
export const formatDate = (value: string | Date, locale: string): string => {
  const time = typeof value === 'string' ? parseUtcDate(value) : value.getTime();
  if (Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, { dateStyle: 'medium' }).format(new Date(time));
};

/** Medium date + short time in the active language. */
export const formatDateTime = (value: string, locale: string): string => {
  const time = parseUtcDate(value);
  if (Number.isNaN(time)) return '';
  return new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(time));
};

/** ISO with zone for `<time dateTime>`. */
export const toIsoUtc = (value: string): string => {
  const time = parseUtcDate(value);
  return Number.isNaN(time) ? value : new Date(time).toISOString();
};

/** "em 5 dias" / "amanhã" / "hoje": calendar days between today and the expiration. */
export const formatRelativeDays = (value: string, locale: string, now: Date = new Date()): string => {
  const time = parseUtcDate(value);
  if (Number.isNaN(time)) return '';
  const days = Math.round((startOfDay(new Date(time)).getTime() - startOfDay(now).getTime()) / 86400000);
  if (typeof Intl.RelativeTimeFormat !== 'function') return '';
  return new Intl.RelativeTimeFormat(locale, { numeric: 'auto' }).format(days, 'day');
};
