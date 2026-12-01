import { useCallback, useEffect, useRef, useState, type ReactNode } from 'react';
import * as TabsPrimitive from '@radix-ui/react-tabs';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCheck, faCircleExclamation } from '@fortawesome/free-solid-svg-icons';
import { cn, focusRing } from './cn';

export type TabsOrientation = 'horizontal' | 'vertical';
export type TabStatus = 'complete' | 'error';

export interface TabItem {
  id: string;
  label: ReactNode;
  icon?: ReactNode;
  /** Small counter/badge after the label (e.g. errors count). */
  badge?: ReactNode;
  status?: TabStatus;
  disabled?: boolean;
  content: ReactNode;
}

export interface TabsProps {
  items: TabItem[];
  /** Required accessible name of the tablist. */
  label: string;
  value?: string;
  defaultValue?: string;
  onValueChange?: (value: string) => void;
  orientation?: TabsOrientation;
  /**
   * Campaign builder stepper (docs/design/components.md §14): numbered steps, compact horizontal
   * strip with internal scroll, edge fade and the active step kept visible.
   */
  steps?: boolean;
  statusLabels?: Partial<Record<TabStatus, string>>;
  className?: string;
  listClassName?: string;
  /** Stepper only: wrapper of the list (the element that is a grid item of the builder). */
  listWrapperClassName?: string;
  contentClassName?: string;
}

const tabClasses: Record<TabsOrientation, string> = {
  horizontal: cn(
    'relative inline-flex min-h-11 items-center gap-2 whitespace-nowrap border-b-2 border-transparent px-4 text-sm font-medium',
    'text-muted-foreground transition-colors duration-150 hover:text-foreground',
    'aria-selected:border-primary aria-selected:font-semibold aria-selected:text-foreground',
  ),
  vertical: cn(
    'relative flex min-h-11 items-center gap-3 rounded-md border-l-4 border-transparent px-3 text-left text-sm font-medium',
    'text-muted-foreground transition-colors duration-150 hover:bg-surface-2',
    'aria-selected:border-primary aria-selected:bg-primary-subtle aria-selected:font-semibold aria-selected:text-foreground',
  ),
};

const listClasses: Record<TabsOrientation, string> = {
  // `relative` on the list and on each trigger keeps absolutely positioned descendants (e.g. the
  // sr-only status text) inside the scroll container, so they cannot widen the page on mobile.
  horizontal: 'relative flex gap-1 overflow-x-auto border-b border-border',
  vertical: 'relative flex flex-col gap-1',
};

/** Stepper (components.md §14.2): one-line pill, ≥ 44 px, no per-step icon. */
const stepTabClasses: Record<TabsOrientation, string> = {
  horizontal: 'inline-flex shrink-0 whitespace-nowrap py-1.5',
  vertical: 'flex w-full whitespace-normal py-2',
};

const stepTabBase = cn(
  'group relative min-h-11 items-center gap-2 rounded-md px-3 text-left text-sm font-medium',
  'text-muted-foreground transition-colors duration-150 hover:bg-surface-2 hover:text-foreground',
  'aria-selected:bg-primary-subtle aria-selected:font-semibold aria-selected:text-foreground',
);

const stepListClasses: Record<TabsOrientation, string> = {
  // Internal scroll: the page never scrolls sideways (builder-layout.md §3).
  horizontal:
    'relative flex gap-1 overflow-x-auto overscroll-x-contain rounded-lg border border-border bg-surface p-1.5 [scrollbar-width:thin]',
  vertical: 'relative flex flex-col gap-1',
};

const defaultStatusLabels: Record<TabStatus, string> = {
  complete: 'concluída',
  error: 'com erros',
};

const prefersReducedMotion = (): boolean =>
  typeof window !== 'undefined'
  && typeof window.matchMedia === 'function'
  && window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** Whether the horizontal list hides content before (start) or after (end) its visible area. */
interface OverflowState {
  start: boolean;
  end: boolean;
}

/**
 * Tabs over Radix Tabs (docs/design/components.md §9 and §14): WAI-ARIA tabs with automatic
 * activation, arrow keys (← → or ↑ ↓ when vertical), Home/End and roving tabindex.
 */
export const Tabs = ({
  items,
  label,
  value,
  defaultValue,
  onValueChange,
  orientation = 'horizontal',
  steps = false,
  statusLabels,
  className,
  listClassName,
  listWrapperClassName,
  contentClassName,
}: TabsProps) => {
  const statusText = { ...defaultStatusLabels, ...statusLabels };
  const isVertical = orientation === 'vertical';
  const isStrip = steps && !isVertical;

  // Controlled internally, so the stepper knows the active step even when uncontrolled.
  const [internalValue, setInternalValue] = useState<string | undefined>(defaultValue ?? items[0]?.id);
  const activeValue = value ?? internalValue;
  const handleValueChange = useCallback((next: string) => {
    setInternalValue(next);
    onValueChange?.(next);
  }, [onValueChange]);

  const listRef = useRef<HTMLDivElement>(null);
  const [overflow, setOverflow] = useState<OverflowState>({ start: false, end: false });

  const syncOverflow = useCallback(() => {
    const list = listRef.current;
    if (!list || !isStrip) {
      setOverflow((prev) => (prev.start || prev.end ? { start: false, end: false } : prev));
      return;
    }
    const start = list.scrollLeft > 1;
    const end = list.scrollLeft + list.clientWidth < list.scrollWidth - 1;
    setOverflow((prev) => (prev.start === start && prev.end === end ? prev : { start, end }));
  }, [isStrip]);

  // Edge fade: follows the list scroll and size.
  useEffect(() => {
    syncOverflow();
    const list = listRef.current;
    if (!list || !isStrip) return undefined;
    list.addEventListener('scroll', syncOverflow, { passive: true });
    let observer: ResizeObserver | undefined;
    if (typeof window.ResizeObserver === 'function') {
      observer = new window.ResizeObserver(syncOverflow);
      observer.observe(list);
    } else {
      window.addEventListener('resize', syncOverflow);
    }
    return () => {
      list.removeEventListener('scroll', syncOverflow);
      observer?.disconnect();
      window.removeEventListener('resize', syncOverflow);
    };
  }, [isStrip, syncOverflow, items.length]);

  // Active step always visible in the strip. On mount / orientation change the list is scrolled
  // directly (no page scroll); on step change the active tab is brought into view.
  const previousValueRef = useRef<string | undefined>(undefined);
  useEffect(() => {
    const list = listRef.current;
    const previous = previousValueRef.current;
    previousValueRef.current = activeValue;
    if (!list || !isStrip) return;
    const active = list.querySelector<HTMLElement>('[role="tab"][data-state="active"]');
    if (!active) return;
    if (previous !== undefined && previous !== activeValue) {
      active.scrollIntoView?.({ block: 'nearest', inline: 'nearest', behavior: prefersReducedMotion() ? 'auto' : 'smooth' });
    } else if (list.scrollWidth > list.clientWidth) {
      // The list is `relative`, so it is the tab's offsetParent.
      const left = active.offsetLeft;
      if (left < list.scrollLeft || left + active.offsetWidth > list.scrollLeft + list.clientWidth) {
        list.scrollLeft = left - (list.clientWidth - active.offsetWidth) / 2;
      }
    }
    syncOverflow();
  }, [activeValue, isStrip, syncOverflow]);

  const renderNumber = (item: TabItem, index: number) => {
    const done = item.status === 'complete' && item.id !== activeValue;
    return (
      <span
        aria-hidden="true"
        className={cn(
          'grid size-7 shrink-0 place-items-center rounded-full text-xs font-semibold tabular-nums',
          done
            ? 'bg-success text-success-foreground'
            : 'border border-input group-aria-selected:border-primary group-aria-selected:bg-primary group-aria-selected:text-primary-foreground',
        )}
      >
        {done ? <FontAwesomeIcon icon={faCheck} /> : index + 1}
      </span>
    );
  };

  const list = (
    <TabsPrimitive.List
      ref={listRef}
      aria-label={label}
      className={cn(
        steps ? stepListClasses[orientation] : listClasses[orientation],
        !steps && isVertical && 'self-start lg:sticky lg:top-24',
        listClassName,
      )}
    >
      {items.map((item, index) => (
        <TabsPrimitive.Trigger
          key={item.id}
          value={item.id}
          disabled={item.disabled}
          className={cn(
            steps ? cn(stepTabBase, stepTabClasses[orientation]) : tabClasses[orientation],
            focusRing,
            'cursor-pointer disabled:opacity-50 disabled:pointer-events-none',
          )}
        >
          {steps && renderNumber(item, index)}
          {!steps && item.icon && <span aria-hidden="true">{item.icon}</span>}
          <span
            className={steps
              ? cn('flex min-w-0 items-center gap-1.5', isVertical && 'flex-col items-start gap-1')
              : undefined}
          >
            {item.label}
          </span>
          {item.status === 'error' && (
            <FontAwesomeIcon icon={faCircleExclamation} aria-hidden="true" className="shrink-0 text-danger" />
          )}
          {item.status && <span className="sr-only">({statusText[item.status]})</span>}
          {item.badge}
        </TabsPrimitive.Trigger>
      ))}
    </TabsPrimitive.List>
  );

  return (
    <TabsPrimitive.Root
      value={activeValue}
      onValueChange={handleValueChange}
      orientation={orientation}
      activationMode="automatic"
      className={cn(!steps && isVertical && 'grid gap-8 lg:grid-cols-[16rem_1fr]', className)}
    >
      {steps ? (
        // `relative` keeps the fades (and any sr-only text) inside the wrapper.
        <div className={cn('relative min-w-0', listWrapperClassName)}>
          {list}
          {isStrip && overflow.start && (
            <span
              aria-hidden="true"
              data-testid="stepper-fade-start"
              className="pointer-events-none absolute inset-y-px left-px w-12 rounded-l-lg bg-linear-to-r from-surface to-transparent"
            />
          )}
          {isStrip && overflow.end && (
            <span
              aria-hidden="true"
              data-testid="stepper-fade-end"
              className="pointer-events-none absolute inset-y-px right-px w-12 rounded-r-lg bg-linear-to-l from-surface to-transparent"
            />
          )}
        </div>
      ) : list}

      {items.map((item) => (
        <TabsPrimitive.Content
          key={item.id}
          value={item.id}
          className={cn(steps || isVertical ? 'min-w-0' : 'pt-6', focusRing, contentClassName)}
        >
          {item.content}
        </TabsPrimitive.Content>
      ))}
    </TabsPrimitive.Root>
  );
};

export default Tabs;
