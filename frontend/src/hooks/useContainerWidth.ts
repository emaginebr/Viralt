import { useCallback, useEffect, useLayoutEffect, useState } from 'react';

/** Builder band, decided by the width of the `@container/builder` element (never the viewport). */
export type BuilderBand = 'narrow' | 'medium' | 'wide';

/**
 * Band limits in CSS px. Same values as `--container-builder-medium` (56rem) and
 * `--container-builder-wide` (80rem) in `src/styles/theme.css`, which generate the
 * `@builder-medium/builder:` and `@builder-wide/builder:` variants (docs/design/builder-layout.md §2).
 */
export const BUILDER_MEDIUM_MIN = 896;
export const BUILDER_WIDE_MIN = 1280;

/** `wide` ≥ 1280 px, `medium` 896–1279 px, `narrow` < 896 px. */
export const getBuilderBand = (width: number): BuilderBand => {
  if (width >= BUILDER_WIDE_MIN) return 'wide';
  if (width >= BUILDER_MEDIUM_MIN) return 'medium';
  return 'narrow';
};

/**
 * Band of the public campaign page, decided by the width of the `@container/page` element of
 * `CampaignPageView` (docs/design/campaign-page-layout.md §3), never by the viewport: the same
 * component lives in the 375 px builder preview.
 */
export type PageBand = 'compact' | 'split' | 'split-wide';

/** 56rem (`@4xl/page:`): two columns from here. */
export const PAGE_SPLIT_MIN = 896;
/** 64rem (`@5xl/page:`): wider side column. */
export const PAGE_SPLIT_WIDE_MIN = 1024;

/** `split-wide` ≥ 1024 px, `split` 896–1023 px, `compact` < 896 px (and before any measurement). */
export const getPageBand = (width: number): PageBand => {
  if (width >= PAGE_SPLIT_WIDE_MIN) return 'split-wide';
  if (width >= PAGE_SPLIT_MIN) return 'split';
  return 'compact';
};

export interface ContainerWidth {
  /** Callback ref: attach it to the element whose width is observed. */
  ref: (node: HTMLElement | null) => void;
  /** Content-box width in CSS px (0 before the first measurement). */
  width: number;
  band: BuilderBand;
}

// useLayoutEffect warns on the server; the first measurement only matters in the browser.
const useIsomorphicLayoutEffect = typeof window !== 'undefined' ? useLayoutEffect : useEffect;

/** Content-box width of an element (no padding/border), as the container queries see it. */
const contentWidth = (node: HTMLElement): number => {
  const rect = node.getBoundingClientRect().width;
  if (typeof window === 'undefined' || typeof window.getComputedStyle !== 'function') return rect;
  const style = window.getComputedStyle(node);
  const extra = ['padding-left', 'padding-right', 'border-left-width', 'border-right-width']
    .reduce((sum, property) => sum + (parseFloat(style.getPropertyValue(property)) || 0), 0);
  return Math.max(0, rect - extra);
};

/**
 * Observes the width of an element with `ResizeObserver` and returns the builder band
 * (docs/design/builder-layout.md §2.5). The first measurement runs before paint (layout effect),
 * so `aria-orientation` and the preview variant are right on the first frame. Without
 * `ResizeObserver` (old browsers, some test environments) it measures once and on window resize.
 * Before any measurement the band is `narrow`.
 */
export const useContainerWidth = (): ContainerWidth => {
  const [node, setNode] = useState<HTMLElement | null>(null);
  const [width, setWidth] = useState(0);

  const ref = useCallback((element: HTMLElement | null) => setNode(element), []);

  useIsomorphicLayoutEffect(() => {
    if (!node) return undefined;
    setWidth(contentWidth(node));

    if (typeof window.ResizeObserver === 'function') {
      const observer = new window.ResizeObserver((entries) => {
        const entry = entries[entries.length - 1];
        if (entry) setWidth(entry.contentRect.width);
      });
      observer.observe(node);
      return () => observer.disconnect();
    }

    const onResize = () => setWidth(contentWidth(node));
    window.addEventListener('resize', onResize);
    return () => window.removeEventListener('resize', onResize);
  }, [node]);

  return { ref, width, band: getBuilderBand(width) };
};

export default useContainerWidth;
