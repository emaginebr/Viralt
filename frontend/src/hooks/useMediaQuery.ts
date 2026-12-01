import { useEffect, useState } from 'react';

/** Tailwind `lg` (1024 px): vertical builder steps. */
export const LG_QUERY = '(min-width: 1024px)';
/** Tailwind `xl` (1280 px): builder preview column instead of the "Ver preview" button. */
export const XL_QUERY = '(min-width: 1280px)';

/**
 * Whether a media query matches, updated on change. Without `matchMedia` (old browsers, some test
 * environments) it returns `fallback`.
 */
export const useMediaQuery = (query: string, fallback: boolean = false): boolean => {
  const [matches, setMatches] = useState<boolean>(() =>
    typeof window !== 'undefined' && typeof window.matchMedia === 'function'
      ? window.matchMedia(query).matches
      : fallback,
  );

  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return undefined;
    const media = window.matchMedia(query);
    const update = () => setMatches(media.matches);
    update();
    media.addEventListener('change', update);
    return () => media.removeEventListener('change', update);
  }, [query]);

  return matches;
};

export default useMediaQuery;
