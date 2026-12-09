import type { MutableRefObject, Ref } from 'react';

/** The user asked for less motion: scrolls jump instead of gliding (WCAG 2.3.3, §11). */
export const prefersReducedMotion = (): boolean =>
  typeof window !== 'undefined'
  && typeof window.matchMedia === 'function'
  && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** Scrolls an element to the top of the view, instantly when reduced motion is on. */
export const scrollToElement = (element: Element | null): void => {
  element?.scrollIntoView?.({ behavior: prefersReducedMotion() ? 'auto' : 'smooth', block: 'start' });
};

/** Scrolls to an element and moves the focus to it (or to `focusTarget`) without a second scroll. */
export const scrollAndFocus = (element: HTMLElement | null, focusTarget: HTMLElement | null = element): void => {
  if (!element) return;
  scrollToElement(element);
  focusTarget?.focus({ preventScroll: true });
};

/** First field of the registration card ("Participar agora" of the bar, "inscreva-se para liberar"). */
export const focusFirstField = (section: HTMLElement | null): void => {
  const field = section?.querySelector<HTMLElement>('input, select, textarea') ?? null;
  scrollAndFocus(section, field ?? section);
};

/** Writes a value to an object or callback ref (the page keeps refs to the join section). */
export const assignRef = <T>(ref: Ref<T> | undefined, value: T | null): void => {
  if (typeof ref === 'function') ref(value);
  else if (ref) (ref as MutableRefObject<T | null>).current = value;
};
