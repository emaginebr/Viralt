import {
  useCallback, useEffect, useLayoutEffect, useMemo, useRef, useState, type KeyboardEvent,
} from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faStar } from '@fortawesome/free-solid-svg-icons';
import { useContainerWidth } from '../../hooks/useContainerWidth';
import { cn, focusRing } from '../ui/cn';

/** One calendar day of the campaign timezone (`date` = `yyyy-MM-dd`). */
export interface DailyBarDatum {
  date: string;
  registrations: number;
}

export interface DailyBarChartLabels {
  /** Accessible name of the bar list (the chart title). */
  list: string;
  /** "{date}: {count} cadastros": tooltip and start of the accessible name of a bar. */
  bar: (longDate: string, count: number) => string;
  /** ", melhor dia": end of the accessible name of the best day. */
  bestSuffix: string;
}

export interface DailyBarChartProps {
  /** Every day of the period, zeros included, in chronological order. */
  data: readonly DailyBarDatum[];
  /** `i18n.language`, for `Intl.DateTimeFormat` / `Intl.NumberFormat`. */
  locale: string;
  idPrefix: string;
  labels: DailyBarChartLabels;
}

/** Height of the bar area (`h-48`). */
export const PLOT_HEIGHT_PX = 192;
/** Above this number of days the plot scrolls (fixed 10 px columns). */
export const SCROLL_AFTER_DAYS = 60;
/** Column width while scrolling: 6 px bar + 4 px gap. */
export const SCROLL_COLUMN_PX = 10;
/** Minimum distance between two X labels. */
const X_LABEL_MIN_PX = 48;
/** Minimum column width for the number above the best day (else a star). */
const BEST_NUMBER_MIN_PX = 14;
/** Half of the usual tooltip width: keeps it inside the card. */
const TOOLTIP_HALF_PX = 72;

/**
 * `yyyy-MM-dd` (already in the campaign timezone) → Date at 00:00 UTC. Formatted with
 * `timeZone: 'UTC'`, so the day never "walks" one back in the browser timezone.
 */
export const isoDayToUtcDate = (iso: string): Date => {
  const [year, month, day] = iso.split('-').map(Number);
  return new Date(Date.UTC(year, (month || 1) - 1, day || 1));
};

/** Short X label: `dd/MM` in pt/es, `MM/dd` in en. */
export const formatDayShort = (iso: string, locale: string): string =>
  new Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit', timeZone: 'UTC' }).format(isoDayToUtcDate(iso));

/** Full date `dd/MM/yyyy` (subtitle). */
export const formatDayDate = (iso: string, locale: string): string =>
  new Intl.DateTimeFormat(locale, { day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC' })
    .format(isoDayToUtcDate(iso));

/** Long date with the short weekday ("seg., 08/12/2026"): tooltip, bar name and table. */
export const formatDayLong = (iso: string, locale: string): string =>
  new Intl.DateTimeFormat(locale, {
    weekday: 'short', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC',
  }).format(isoDayToUtcDate(iso));

/** Count with the thousands separator of the language; compact above 9 999. */
export const formatCount = (value: number, locale: string): string =>
  new Intl.NumberFormat(locale, value > 9999 ? { notation: 'compact' } : undefined).format(value);

export interface ValueAxis {
  step: number;
  top: number;
  /** `0, step, …, top` (3 to 5 marks). */
  ticks: number[];
}

/** Smallest step in {1, 2, 5} × 10^k with at most 4 steps up to `max`. */
const axisStep = (max: number): number => {
  for (let power = 1; power <= 1e15; power *= 10) {
    for (const factor of [1, 2, 5]) {
      const step = factor * power;
      if (Math.ceil(max / step) <= 4) return step;
    }
  }
  return 1e15;
};

/** Y axis with 3–5 integer marks (campaign-detail.md §3.4); at least `0, 1, 2`. */
export const valueAxis = (max: number): ValueAxis => {
  const safeMax = Math.max(0, max);
  const step = axisStep(safeMax);
  const steps = Math.max(2, Math.ceil(safeMax / step));
  return { step, top: steps * step, ticks: Array.from({ length: steps + 1 }, (_, index) => index * step) };
};

/** Day with the most registrations (tie → the most recent); -1 when every day is zero. */
export const bestDayIndex = (data: readonly DailyBarDatum[]): number => {
  let best = -1;
  let bestValue = 0;
  data.forEach((day, index) => {
    if (day.registrations > 0 && day.registrations >= bestValue) {
      best = index;
      bestValue = day.registrations;
    }
  });
  return best;
};

/**
 * Indexes of the days with an X label, anchored on the last day (§3.5). `every` days apart; the
 * first day gets a label only when it stays ≥ 48 px away from its labeled neighbour.
 */
export const xLabelIndexes = (count: number, every: number, columnWidth: number): Set<number> => {
  const indexes = new Set<number>();
  if (count <= 0) return indexes;
  const gap = Math.max(1, every);
  for (let index = count - 1; index >= 0; index -= gap) indexes.add(index);
  if (!indexes.has(0) && columnWidth > 0) {
    const nearest = Math.min(...indexes);
    if (nearest * columnWidth >= X_LABEL_MIN_PX) indexes.add(0);
  }
  return indexes;
};

interface TooltipState {
  index: number;
  left: number;
  top: number;
}

/**
 * "Cadastros por dia" (docs/design/campaign-detail.md §3): one vertical bar per day in plain HTML +
 * Tailwind tokens. Bars are a roving-tabindex list (←/→, Home/End, PageUp/PageDown), the tooltip
 * opens on focus, hover and tap. Above 60 days (or columns under 10 px) the plot scrolls inside
 * the card with the Y axis fixed and opens on the most recent days.
 */
export const DailyBarChart = ({ data, locale, idPrefix, labels }: DailyBarChartProps) => {
  const count = data.length;
  const { ref: measureRef, width } = useContainerWidth();
  const scrollRef = useRef<HTMLDivElement | null>(null);
  const frameRef = useRef<HTMLDivElement | null>(null);
  const columnRefs = useRef<Array<HTMLDivElement | null>>([]);
  const [active, setActive] = useState(Math.max(0, count - 1));
  const [tooltip, setTooltip] = useState<TooltipState | null>(null);
  const [scrolled, setScrolled] = useState(false);

  const setScrollNode = useCallback((node: HTMLDivElement | null) => {
    scrollRef.current = node;
    measureRef(node);
  }, [measureRef]);

  const scrolling = count > SCROLL_AFTER_DAYS || (width > 0 && count > 0 && width / count < SCROLL_COLUMN_PX);
  // 0 = not measured yet (first frame, tests).
  const columnWidth = scrolling ? SCROLL_COLUMN_PX : (width > 0 && count > 0 ? width / count : 0);

  const max = useMemo(() => data.reduce((highest, day) => Math.max(highest, day.registrations), 0), [data]);
  const axis = useMemo(() => valueAxis(max), [max]);
  const best = useMemo(() => bestDayIndex(data), [data]);
  const longDates = useMemo(() => data.map((day) => formatDayLong(day.date, locale)), [data, locale]);
  const labelIndexes = useMemo(() => {
    // Scrolling: one label every 7 days from the last one (no extra label on the first day).
    if (scrolling) return xLabelIndexes(count, 7, 0);
    const maxLabels = width > 0 ? Math.max(1, Math.floor(width / X_LABEL_MIN_PX)) : 7;
    return xLabelIndexes(count, Math.ceil(count / maxLabels), columnWidth);
  }, [scrolling, count, width, columnWidth]);

  // New data: the active bar is the last day again (where the chart opens).
  useEffect(() => {
    setActive(Math.max(0, count - 1));
    setTooltip(null);
  }, [data, count]);

  // Opens on the most recent days, without animation.
  useLayoutEffect(() => {
    const node = scrollRef.current;
    if (!node) return;
    node.scrollLeft = node.scrollWidth;
    setScrolled(node.scrollLeft > 0);
  }, [data, scrolling]);

  const percentOf = (value: number): number => (axis.top > 0 ? (value / axis.top) * 100 : 0);

  const showTooltip = (index: number) => {
    const frame = frameRef.current;
    const column = columnRefs.current[index];
    let left = 0;
    let top = 0;
    if (frame && column) {
      const frameRect = frame.getBoundingClientRect();
      const columnRect = column.getBoundingClientRect();
      const center = columnRect.left + columnRect.width / 2 - frameRect.left;
      left = Math.min(Math.max(center, TOOLTIP_HALF_PX), Math.max(TOOLTIP_HALF_PX, frameRect.width - TOOLTIP_HALF_PX));
      top = columnRect.bottom - frameRect.top - (percentOf(data[index].registrations) / 100) * columnRect.height;
    }
    setTooltip({ index, left, top });
  };

  const hideTooltip = () => setTooltip(null);

  const moveTo = (index: number) => {
    const next = Math.min(Math.max(index, 0), count - 1);
    setActive(next);
    const node = columnRefs.current[next];
    if (!node) return;
    node.focus();
    if (typeof node.scrollIntoView === 'function') node.scrollIntoView({ block: 'nearest', inline: 'nearest' });
  };

  const handleKeyDown = (event: KeyboardEvent<HTMLDivElement>, index: number) => {
    let next: number;
    switch (event.key) {
      case 'ArrowLeft': next = index - 1; break;
      case 'ArrowRight': next = index + 1; break;
      case 'Home': next = 0; break;
      case 'End': next = count - 1; break;
      case 'PageUp': next = index - 7; break;
      case 'PageDown': next = index + 7; break;
      case 'Escape':
        hideTooltip();
        return;
      default:
        return;
    }
    event.preventDefault();
    moveTo(next);
  };

  if (count === 0) return null;

  const columnClass = scrolling ? 'w-[10px] shrink-0' : 'min-w-0 flex-1';

  return (
    <div ref={frameRef} className="relative flex" data-scrolling={scrolling || undefined}>
      {/* Y axis: fixed, outside the scroll. */}
      <div aria-hidden="true" className="w-10 shrink-0 pt-5">
        <div className="relative h-48">
          {axis.ticks.map((tick) => (
            <span
              key={tick}
              data-testid={`${idPrefix}y-tick`}
              className="absolute right-2 translate-y-1/2 text-xs tabular-nums text-muted-foreground"
              style={{ bottom: `${percentOf(tick)}%` }}
            >
              {formatCount(tick, locale)}
            </span>
          ))}
        </div>
      </div>

      <div
        ref={setScrollNode}
        onScroll={(event) => setScrolled(event.currentTarget.scrollLeft > 0)}
        className={cn(
          'min-w-0 flex-1 overflow-x-auto overflow-y-hidden overscroll-x-contain [scrollbar-width:thin]',
          // Decorative fade on the left edge while there is scrolled content.
          scrolled && '[mask-image:linear-gradient(to_right,transparent,black_16px)]',
        )}
      >
        <div className="relative pt-5" style={scrolling ? { width: `${count * SCROLL_COLUMN_PX}px` } : undefined}>
          <div className="relative h-48">
            {axis.ticks.map((tick) => (
              <div
                key={tick}
                aria-hidden="true"
                className={cn('absolute inset-x-0 h-px', tick === 0 ? 'bg-input' : 'bg-border')}
                style={{ bottom: `${percentOf(tick)}%` }}
              />
            ))}
            <div role="list" aria-label={labels.list} className="absolute inset-0 flex items-end">
              {data.map((day, index) => {
                const value = day.registrations;
                const isBest = index === best;
                const percent = percentOf(value);
                const showNumber = columnWidth === 0 || columnWidth >= BEST_NUMBER_MIN_PX;
                return (
                  <div
                    key={day.date}
                    ref={(node) => { columnRefs.current[index] = node; }}
                    role="listitem"
                    tabIndex={index === active ? 0 : -1}
                    aria-label={`${labels.bar(longDates[index], value)}${isBest ? labels.bestSuffix : ''}`}
                    data-date={day.date}
                    data-value={value}
                    data-best={isBest || undefined}
                    onFocus={() => { setActive(index); showTooltip(index); }}
                    onBlur={hideTooltip}
                    onMouseEnter={() => showTooltip(index)}
                    onMouseLeave={hideTooltip}
                    onClick={() => showTooltip(index)}
                    onKeyDown={(event) => handleKeyDown(event, index)}
                    className={cn('group relative h-full cursor-default rounded-sm', columnClass, focusRing)}
                  >
                    {isBest && (
                      <span
                        aria-hidden="true"
                        data-testid={`${idPrefix}best-marker`}
                        className="absolute left-1/2 -translate-x-1/2 whitespace-nowrap text-xs font-semibold leading-none tabular-nums text-secondary"
                        style={{ bottom: `calc(${percent}% + 4px)` }}
                      >
                        {showNumber ? formatCount(value, locale) : <FontAwesomeIcon icon={faStar} className="text-[10px]" />}
                      </span>
                    )}
                    <span
                      aria-hidden="true"
                      data-testid={`${idPrefix}bar`}
                      className={cn(
                        'absolute bottom-0 left-1/2 -translate-x-1/2',
                        scrolling ? 'w-1.5' : 'w-[70%] max-w-8',
                        value === 0
                          // A zero day keeps a 2 px dash: the day exists and is focusable.
                          ? 'h-0.5 bg-input'
                          : cn(
                            'rounded-t-sm',
                            isBest
                              ? 'bg-secondary group-hover:bg-secondary-hover group-focus-visible:bg-secondary-hover'
                              : 'bg-primary group-hover:bg-primary-hover group-focus-visible:bg-primary-hover',
                          ),
                      )}
                      style={value === 0 ? undefined : { height: `${percent}%` }}
                    />
                  </div>
                );
              })}
            </div>
          </div>
          <div aria-hidden="true" className="flex h-6">
            {data.map((day, index) => (
              <div key={day.date} className={cn('relative', columnClass)}>
                {labelIndexes.has(index) && (
                  <span
                    data-testid={`${idPrefix}x-label`}
                    className="absolute left-1/2 top-1 -translate-x-1/2 whitespace-nowrap text-xs tabular-nums text-muted-foreground"
                  >
                    {formatDayShort(day.date, locale)}
                  </span>
                )}
              </div>
            ))}
          </div>
        </div>
      </div>

      {tooltip && data[tooltip.index] && (
        <div
          aria-hidden="true"
          data-testid={`${idPrefix}tooltip`}
          className="pointer-events-none absolute z-20 whitespace-nowrap rounded-md bg-foreground px-2 py-1 text-xs text-background shadow-md"
          style={{ left: `${tooltip.left}px`, top: `${tooltip.top}px`, transform: 'translate(-50%, calc(-100% - 8px))' }}
        >
          {labels.bar(longDates[tooltip.index], data[tooltip.index].registrations)}
        </div>
      )}
    </div>
  );
};

export default DailyBarChart;
