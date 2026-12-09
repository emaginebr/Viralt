import { cn, focusRing } from '../ui';

/** Visual tone of the card's main button (docs/design/entry-methods.md §3.2). */
export type CardTone = 'active' | 'done' | 'blocked';

export const BUTTON_TONES: Record<CardTone, string> = {
  active: 'bg-accent text-accent-foreground shadow-pop-sm hover:bg-accent-hover cursor-pointer motion-safe:active:translate-y-px',
  done: 'bg-surface text-success border border-success/40 cursor-default',
  // No opacity: it would drop the text contrast (components.md §21).
  blocked: 'bg-surface-2 text-muted-foreground border border-border cursor-default',
};

export const buttonBase = cn(
  'inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-md px-4 text-base font-semibold',
  'whitespace-normal text-balance text-center transition-colors duration-150 aria-disabled:shadow-none',
  focusRing,
);

/** Submit button of the card forms (accent, full width, 48 px), components.md §27.1. */
export const submitButtonClasses = (busy: boolean, blocked = false): string => cn(
  'inline-flex min-h-12 w-full shrink-0 items-center justify-center gap-2 rounded-md bg-accent px-5 text-base font-semibold text-accent-foreground shadow-pop-sm',
  'transition-colors duration-150 hover:bg-accent-hover aria-disabled:shadow-none',
  focusRing,
  busy ? 'cursor-progress' : blocked ? 'cursor-default' : 'cursor-pointer',
);

/** State of a compact task row, which picks its border (docs/design/campaign-page-layout.md §6.4). */
export type CompactRowTone = 'available' | 'mandatory' | 'done';

/** Article of a compact row: available, pending mandatory (organizer color as a fill border) or done. */
export const compactRowClasses = (tone: CompactRowTone): string => cn(
  'rounded-lg shadow-sm',
  tone === 'done' && 'border border-success/30 bg-success-subtle',
  tone === 'mandatory' && 'border-2 border-primary bg-surface',
  tone === 'available' && 'border border-border bg-surface',
);

/** Link action on the row itself ("Visitar", "Curtir", "Seguir"…), 44 px tall. */
export const inlineActionClasses = (busy: boolean, blocked: boolean): string => cn(
  'mr-3 inline-flex min-h-11 shrink-0 items-center gap-2 rounded-md bg-accent px-3 text-sm font-semibold text-accent-foreground shadow-pop-sm',
  'transition-colors duration-150 hover:bg-accent-hover aria-disabled:shadow-none',
  focusRing,
  busy ? 'cursor-progress' : blocked ? 'cursor-default' : 'cursor-pointer',
);

/** Inline error/notice region of a card form (`{id}-msg`), emptied before each request. */
export const messageClasses = (tone: 'error' | 'info'): string => cn(
  'empty:hidden',
  tone === 'info'
    ? 'flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground'
    : 'flex items-start gap-1.5 text-sm font-medium text-danger',
);
