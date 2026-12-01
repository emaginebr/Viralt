import { clsx, type ClassValue } from 'clsx';

/** Composes class names (clsx). Conditional classes, arrays and objects are accepted. */
export const cn = (...inputs: ClassValue[]): string => clsx(inputs);

/** Focus ring shared by every interactive element (docs/design/components.md §0). */
export const focusRing =
  'focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring';

/** Text link used inside tables and paragraphs: underlined (not color only) and 44 px tall. */
export const textLinkClasses = cn(
  'inline-flex min-h-11 items-center rounded-sm font-semibold text-link underline underline-offset-2',
  'hover:text-link-hover',
  focusRing,
);

/**
 * Prose styles over the tokens for organizer rich content (description, terms) shown on `surface`
 * (components.md §19, research R8): links `text-link` underlined, bold in `foreground`, list markers
 * muted. Inline colors of the organizer are kept; the fixed `surface` keeps the default text legible.
 */
export const richContentClasses = cn(
  'break-words text-foreground',
  '[&_a]:text-link [&_a]:underline [&_a]:underline-offset-2 [&_a:hover]:text-link-hover',
  '[&_strong]:font-semibold [&_strong]:text-foreground [&_b]:font-semibold',
  '[&_ul]:list-disc [&_ul]:pl-5 [&_ol]:list-decimal [&_ol]:pl-5 [&_li::marker]:text-muted-foreground',
  '[&_p+p]:mt-3 [&_h2]:font-display [&_h2]:text-lg [&_h2]:font-semibold [&_h3]:font-display [&_h3]:font-semibold',
);

/** Joins ids for aria-describedby, ignoring empty values. */
export const describedBy = (...ids: Array<string | false | null | undefined>): string | undefined => {
  const value = ids.filter(Boolean).join(' ');
  return value.length > 0 ? value : undefined;
};
