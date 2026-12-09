import { useEffect, useLayoutEffect, useState, type RefObject } from 'react';

// useLayoutEffect warns on the server; the measurement only matters in the browser.
const useIsomorphicLayoutEffect = typeof window !== 'undefined' ? useLayoutEffect : useEffect;

/** True when the element shows less text than it has (`line-clamp-*` cut it). */
const isClamped = (node: HTMLElement): boolean => node.scrollHeight > node.clientHeight + 1;

/**
 * Whether the text of a `line-clamp-*` element is cut (docs/design/campaign-page-layout.md §9.1):
 * `scrollHeight > clientHeight`, measured before paint and again on every resize
 * (`ResizeObserver`). `content` re-measures when the text changes; `observe: false` measures once
 * per change without an observer (builder preview).
 *
 * Measure while the clamp is applied: once the text is expanded it is not cut anymore, so the
 * caller keeps its "Ver menos" button by its own expanded state.
 */
export const useLineClamp = (
  ref: RefObject<HTMLElement>,
  content?: unknown,
  observe: boolean = true,
): boolean => {
  const [clamped, setClamped] = useState(false);

  useIsomorphicLayoutEffect(() => {
    const node = ref.current;
    if (!node) {
      setClamped(false);
      return undefined;
    }
    setClamped(isClamped(node));
    if (!observe || typeof window.ResizeObserver !== 'function') return undefined;
    const observer = new window.ResizeObserver(() => setClamped(isClamped(node)));
    observer.observe(node);
    return () => observer.disconnect();
  }, [ref, content, observe]);

  return clamped;
};

export default useLineClamp;
