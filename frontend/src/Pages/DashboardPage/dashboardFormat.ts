/** Formatting helpers of the dashboard (docs/design/dashboard.md §6.2). */

/** Above this value the tiles use the compact notation ("124 mil"). */
export const COMPACT_ABOVE = 99_999;

/** Full number in the UI language ("12.345"). */
export const formatFull = (value: number, locale: string): string => new Intl.NumberFormat(locale).format(value);

/** Tile number: full up to 99 999, compact above (the full value goes to `title`/`aria-label`). */
export const formatTile = (value: number, locale: string): string =>
  new Intl.NumberFormat(locale, value > COMPACT_ABOVE ? { notation: 'compact' } : undefined).format(value);

/** First word of the user name; empty without a name. */
export const firstName = (name: string | null | undefined): string => (name ?? '').trim().split(/\s+/)[0] ?? '';
