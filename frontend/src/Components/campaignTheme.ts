import type { CSSProperties } from 'react';

/**
 * Campaign area theme (docs/design/tokens.md §8, data-model §3, contracts/frontend-ui.md).
 *
 * The organizer colors are applied on the campaign container (public page, widget and builder
 * preview, all three alike):
 * - the primary color is only a FILL (button, progress bar, active border, solid badge). Its
 *   foreground is white or ink, whichever contrasts more; below 4.5:1 the color is ignored;
 * - the background color picks the light or dark neutral set (`data-tone`) by the ink with the
 *   highest contrast; below 4.5:1 it is ignored and the brand default (light) stays.
 *
 * This file and `ColorInput` are the only `.tsx`/`.ts` UI places allowed to hold hex colors.
 */

const HEX_PATTERN = /^#[0-9A-Fa-f]{6}$/;
export const MIN_CONTRAST = 4.5;

/** Inks of the design system (tokens.md §2.3 and §8). */
const WHITE = '#ffffff';
const INK = '#120b1f';
/** Foreground of each neutral set (theme.css `[data-tone]`). */
const LIGHT_SET_FOREGROUND = '#1a1030';
const DARK_SET_FOREGROUND = '#f5f0ff';
/** `muted-foreground` of each neutral set. */
const LIGHT_SET_MUTED = '#554a6b';
const DARK_SET_MUTED = '#b8aacf';
/** Legacy builder default, treated as "brand default". */
const LEGACY_DEFAULT_BG = '#ffffff';

export type CampaignTone = 'light' | 'dark';

export const isHexColor = (value: string | null | undefined): value is string =>
  typeof value === 'string' && HEX_PATTERN.test(value);

/** WCAG 2.1 relative luminance of a #RRGGBB color. */
export const relativeLuminance = (hex: string): number => {
  const channels = [1, 3, 5].map((start) => parseInt(hex.slice(start, start + 2), 16) / 255);
  const [r, g, b] = channels.map((c) => (c <= 0.03928 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4)));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
};

/** WCAG contrast ratio between two #RRGGBB colors. */
export const contrastRatio = (hexA: string, hexB: string): number => {
  const a = relativeLuminance(hexA);
  const b = relativeLuminance(hexB);
  return (Math.max(a, b) + 0.05) / (Math.min(a, b) + 0.05);
};

/** `null`, empty and the legacy `#ffffff` (any case) mean "brand default" (no organizer background). */
export const isBrandDefaultBg = (bg?: string | null): boolean => {
  if (bg === null || bg === undefined) return true;
  const value = bg.trim();
  return value === '' || value.toLowerCase() === LEGACY_DEFAULT_BG;
};

export interface PrimaryColorCheck {
  /** Text color placed over the fill: white or ink, whichever contrasts more. */
  foreground: string;
  /** Contrast between the color and `foreground`. */
  ratio: number;
  /** `ratio` ≥ 4.5: the color is used; otherwise the set's default primary stays. */
  accepted: boolean;
}

/** Evaluates the organizer primary color (tokens.md §8.3). `null` when it is not a #RRGGBB color. */
export const checkPrimaryColor = (primary?: string | null): PrimaryColorCheck | null => {
  if (!isHexColor(primary)) return null;
  const withWhite = contrastRatio(primary, WHITE);
  const withInk = contrastRatio(primary, INK);
  const foreground = withWhite >= withInk ? WHITE : INK;
  const ratio = Math.max(withWhite, withInk);
  return { foreground, ratio, accepted: ratio >= MIN_CONTRAST };
};

export interface BackgroundColorCheck {
  /** Neutral set the color would get: `light` (dark text) or `dark` (light text). */
  tone: CampaignTone;
  /** Contrast between the color and the winning set foreground. */
  ratio: number;
  /** `ratio` ≥ 4.5: the color is used; otherwise the brand default stays. */
  accepted: boolean;
}

/** Evaluates the organizer background color (tokens.md §8.1). `null` for brand default or invalid. */
export const checkBackgroundColor = (bg?: string | null): BackgroundColorCheck | null => {
  if (isBrandDefaultBg(bg) || !isHexColor(bg)) return null;
  const withDarkText = contrastRatio(bg, LIGHT_SET_FOREGROUND);
  const withLightText = contrastRatio(bg, DARK_SET_FOREGROUND);
  const tone: CampaignTone = withDarkText > withLightText ? 'light' : 'dark';
  const ratio = Math.max(withDarkText, withLightText);
  return { tone, ratio, accepted: ratio >= MIN_CONTRAST };
};

/**
 * Neutral set of the campaign area: `light`/`dark` when the organizer background is applied,
 * `null` for the brand default (the `:root` dark tokens). Goes to `data-tone` and decides the
 * "made with" logo tone.
 */
export const campaignTone = (bg?: string | null): CampaignTone | null => {
  const check = checkBackgroundColor(bg);
  return check && check.accepted ? check.tone : null;
};

/**
 * Logo tone for a campaign background: the light-lettering logo (`dark-bg`) only on the dark set;
 * the brand default and the light set use the dark-lettering logo (`light-bg`).
 */
export const brandLogoToneFor = (bg?: string | null): 'dark-bg' | 'light-bg' =>
  campaignTone(bg) === 'dark' ? 'dark-bg' : 'light-bg';

/**
 * CSS custom properties of the campaign container. Only `--color-primary`, `-hover` and
 * `-foreground` come from the primary color; `--color-background` (and, when needed,
 * `--color-muted-foreground`) from the background color. Pair it with `data-tone={campaignTone(bg)}`.
 */
export const campaignThemeStyle = (primary?: string | null, bg?: string | null): CSSProperties | undefined => {
  const style: Record<string, string> = {};

  const primaryCheck = checkPrimaryColor(primary);
  if (primaryCheck?.accepted && isHexColor(primary)) {
    // The hover moves away from the text, so its contrast is never lower than the base color's.
    const towards = primaryCheck.foreground === WHITE ? 'black' : 'white';
    style['--color-primary'] = primary;
    style['--color-primary-hover'] = `color-mix(in oklab, ${primary} 85%, ${towards})`;
    style['--color-primary-foreground'] = primaryCheck.foreground;
  }

  const tone = campaignTone(bg);
  if (tone && isHexColor(bg)) {
    style['--color-background'] = bg;
    // Secondary text straight on the organizer background must also pass; otherwise it uses foreground.
    const muted = tone === 'light' ? LIGHT_SET_MUTED : DARK_SET_MUTED;
    if (contrastRatio(bg, muted) < MIN_CONTRAST) {
      style['--color-muted-foreground'] = tone === 'light' ? LIGHT_SET_FOREGROUND : DARK_SET_FOREGROUND;
    }
  }

  return Object.keys(style).length > 0 ? (style as unknown as CSSProperties) : undefined;
};

export interface CampaignThemeAttributes {
  style: CSSProperties | undefined;
  'data-tone': CampaignTone | undefined;
}

/** Spread on the campaign container: `<div {...campaignThemeAttributes(primary, bg)}>`. */
export const campaignThemeAttributes = (primary?: string | null, bg?: string | null): CampaignThemeAttributes => ({
  style: campaignThemeStyle(primary, bg),
  'data-tone': campaignTone(bg) ?? undefined,
});

/** Extracts the YouTube embed URL from the usual YouTube URL formats. */
export const getYoutubeEmbedUrl = (url: string | null | undefined): string | null => {
  if (!url) return null;
  const match = url.match(/(?:youtube\.com\/(?:watch\?v=|embed\/)|youtu\.be\/)([a-zA-Z0-9_-]{11})/);
  return match ? `https://www.youtube.com/embed/${match[1]}` : null;
};
