// T012 (feature 006, US1): campaign area theme (contracts/frontend-ui.md, tokens.md §8, data-model §3).
import {
  brandLogoToneFor,
  campaignThemeAttributes,
  campaignThemeStyle,
  campaignTone,
  checkBackgroundColor,
  checkPrimaryColor,
  contrastRatio,
  isBrandDefaultBg,
} from '../Components/campaignTheme';

const INK = '#120b1f';
const WHITE = '#ffffff';

/** Reads a custom property of the style object returned by campaignThemeStyle. */
const prop = (style: ReturnType<typeof campaignThemeStyle>, name: string): string | undefined =>
  style ? (style as unknown as Record<string, string>)[name] : undefined;

describe('isBrandDefaultBg', () => {
  it.each([null, undefined, '', '   ', '#ffffff', '#FFFFFF', '#FfFfFf'])('treats %s as the brand default', (bg) => {
    expect(isBrandDefaultBg(bg)).toBe(true);
  });

  it.each(['#f5f0e6', '#0b3d2e', '#000000'])('treats %s as an organizer background', (bg) => {
    expect(isBrandDefaultBg(bg)).toBe(false);
  });
});

describe('contrastRatio', () => {
  it('matches the WCAG reference values of the design tokens', () => {
    expect(contrastRatio('#000000', WHITE)).toBeCloseTo(21, 1);
    // tokens.md §5.4: primary-foreground (ink) on primary.
    expect(contrastRatio(INK, '#ff4f9a')).toBeCloseTo(6.25, 1);
  });
});

describe('campaignThemeStyle: organizer primary color', () => {
  it('uses ink over a light primary (ink contrasts more than white)', () => {
    const style = campaignThemeStyle('#ff4f9a', null);
    expect(prop(style, '--color-primary')).toBe('#ff4f9a');
    expect(prop(style, '--color-primary-foreground')).toBe(INK);
    // The hover moves away from the ink, towards white.
    expect(prop(style, '--color-primary-hover')).toContain('white');
  });

  it('uses white over a dark primary (white contrasts more than ink)', () => {
    // tokens.md §8.3: #0A7B83 with white gives 5,03:1 and is accepted.
    const style = campaignThemeStyle('#0a7b83', null);
    expect(prop(style, '--color-primary')).toBe('#0a7b83');
    expect(prop(style, '--color-primary-foreground')).toBe(WHITE);
    expect(prop(style, '--color-primary-hover')).toContain('black');
  });

  it('ignores a color that does not reach 4.5:1 with white nor with ink', () => {
    const check = checkPrimaryColor('#777777');
    expect(check?.accepted).toBe(false);
    expect(check?.ratio).toBeLessThan(4.5);
    expect(campaignThemeStyle('#777777', null)).toBeUndefined();
  });

  it('ignores empty or invalid colors', () => {
    expect(campaignThemeStyle(null, null)).toBeUndefined();
    expect(campaignThemeStyle('', '')).toBeUndefined();
    expect(campaignThemeStyle('blue', 'red')).toBeUndefined();
  });

  it('never overrides primary-subtle (only fill tokens come from the organizer)', () => {
    const style = campaignThemeStyle('#0a7b83', null);
    expect(prop(style, '--color-primary-subtle')).toBeUndefined();
  });
});

describe('campaignThemeStyle: organizer background', () => {
  it('a light background gets the light neutral set (data-tone="light")', () => {
    expect(checkBackgroundColor('#f5f0e6')).toMatchObject({ tone: 'light', accepted: true });
    expect(campaignTone('#f5f0e6')).toBe('light');
    const style = campaignThemeStyle(null, '#f5f0e6');
    expect(prop(style, '--color-background')).toBe('#f5f0e6');
    expect(brandLogoToneFor('#f5f0e6')).toBe('light-bg');
  });

  it('a dark background gets the dark neutral set (data-tone="dark")', () => {
    expect(campaignTone('#0b3d2e')).toBe('dark');
    expect(prop(campaignThemeStyle(null, '#0b3d2e'), '--color-background')).toBe('#0b3d2e');
    expect(brandLogoToneFor('#0b3d2e')).toBe('dark-bg');
  });

  it('picks the tone by the highest contrast, not by a fixed luminance limit (tokens.md §8.1)', () => {
    // L ≈ 0.36: dark text wins (7:1) although L < 0.4.
    expect(campaignTone('#94a3b8')).toBe('light');
  });

  it('ignores a background below 4.5:1 with both inks and keeps the brand default', () => {
    expect(checkBackgroundColor('#777777')).toMatchObject({ accepted: false });
    expect(campaignTone('#777777')).toBeNull();
    expect(campaignThemeStyle(null, '#777777')).toBeUndefined();
    expect(brandLogoToneFor('#777777')).toBe('light-bg');
  });

  it('the brand default (null, empty, legacy white) applies nothing', () => {
    for (const bg of [null, '', '#ffffff', '#FFFFFF']) {
      expect(campaignTone(bg)).toBeNull();
      expect(campaignThemeStyle(null, bg)).toBeUndefined();
      expect(campaignThemeAttributes(null, bg)).toEqual({ style: undefined, 'data-tone': undefined });
    }
  });

  it('replaces muted-foreground by foreground when it would not pass on the background', () => {
    // Light set muted-foreground (#554a6b) on a mid-light background does not reach 4.5:1.
    const style = campaignThemeStyle(null, '#a3b1c2');
    expect(campaignTone('#a3b1c2')).toBe('light');
    expect(prop(style, '--color-muted-foreground')).toBe('#1a1030');
    // On a very light background it passes, so the set's own token stays.
    expect(prop(campaignThemeStyle(null, '#f5f0e6'), '--color-muted-foreground')).toBeUndefined();
  });

  it('campaignThemeAttributes pairs the style with data-tone', () => {
    const attributes = campaignThemeAttributes('#0a7b83', '#f5f0e6');
    expect(attributes['data-tone']).toBe('light');
    expect(prop(attributes.style, '--color-primary')).toBe('#0a7b83');
    expect(prop(attributes.style, '--color-background')).toBe('#f5f0e6');
  });
});
