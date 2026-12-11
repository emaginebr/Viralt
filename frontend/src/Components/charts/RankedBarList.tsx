import { useMemo } from 'react';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  DEFAULT_ENTRY_ACTION_ICON, entryActionTileStyle, getEntryAction,
} from '../../Services/entryActionCatalog';
import { Badge } from '../ui/Badge';
import { cn } from '../ui/cn';

/** Totals of one task (same shape as `EntryPerformance` of the API). */
export interface RankedEntry {
  entryId: number;
  title: string;
  entryType: number;
  completions: number;
  points: number;
  participants: number;
}

export interface RankedBarListLabels {
  /** Accessible name of the `<ol>` (the chart title). */
  list: string;
  /** "{n} conclusões". */
  completions: (count: number) => string;
  /** "Nenhuma conclusão". */
  none: string;
  /** "{points} pontos · {participants} participantes". */
  detail: (entry: RankedEntry) => string;
  /** "Mais retorno". */
  top: string;
  /** Full accessible name of the row ("1º Siga no Instagram: 64 conclusões, …"). */
  row: (rank: number, entry: RankedEntry) => string;
}

export interface RankedBarListProps {
  entries: readonly RankedEntry[];
  labels: RankedBarListLabels;
}

/**
 * Order of the list (campaign-detail.md §4.1): completions desc → points desc → title. Zeros end
 * up last. Returns a new array.
 */
export const rankEntries = <T extends RankedEntry>(entries: readonly T[]): T[] =>
  [...entries].sort((a, b) =>
    b.completions - a.completions
    || b.points - a.points
    || a.title.localeCompare(b.title, 'pt-BR'));

/** Whether the first entry is a clear winner: completions > 0 and no tie at the top. */
export const hasTopEntry = (ranked: readonly RankedEntry[]): boolean =>
  ranked.length > 0 && ranked[0].completions > 0
  && (ranked.length === 1 || ranked[1].completions < ranked[0].completions);

const MUTED_TILE = { background: 'var(--color-muted)', color: 'var(--color-muted-foreground)' };

/**
 * "Tarefas com mais retorno" (docs/design/campaign-detail.md §4): one row per task with the type
 * icon, title, a bar proportional to the largest `completions`, the value and the detail. The
 * leader is marked with text ("Mais retorno"), never only by color.
 */
export const RankedBarList = ({ entries, labels }: RankedBarListProps) => {
  const ranked = useMemo(() => rankEntries(entries), [entries]);
  const max = ranked.length > 0 ? ranked[0].completions : 0;
  const top = hasTopEntry(ranked);

  return (
    <ol aria-label={labels.list} className="flex flex-col">
      {ranked.map((entry, index) => {
        const rank = index + 1;
        const action = getEntryAction(entry.entryType);
        const tileStyle = action ? entryActionTileStyle(action) : MUTED_TILE;
        const isTop = top && index === 0;
        const zero = entry.completions <= 0;
        const percent = max > 0 ? (entry.completions / max) * 100 : 0;
        return (
          <li
            key={entry.entryId}
            aria-label={isTop ? `${labels.row(rank, entry)} (${labels.top})` : labels.row(rank, entry)}
            data-entry-id={entry.entryId}
            className="grid grid-cols-[1.5rem_2.25rem_minmax(0,1fr)] items-center gap-x-3 gap-y-1 border-b border-border py-3 last:border-0"
          >
            <span aria-hidden="true" className="text-sm font-semibold tabular-nums text-muted-foreground">{rank}</span>
            <span
              aria-hidden="true"
              className="inline-flex size-9 items-center justify-center rounded-md"
              style={tileStyle}
            >
              <FontAwesomeIcon icon={action?.icon ?? DEFAULT_ENTRY_ACTION_ICON} />
            </span>
            <div aria-hidden="true" className="flex min-w-0 flex-col gap-1.5">
              <div className="flex items-baseline justify-between gap-3">
                <span className="flex min-w-0 items-center gap-2">
                  <span className="truncate text-sm font-semibold text-foreground" title={entry.title}>{entry.title}</span>
                  {isTop && <Badge variant="neutral" className="shrink-0">{labels.top}</Badge>}
                </span>
                <span
                  data-testid="ranked-value"
                  className={cn(
                    'shrink-0 text-sm tabular-nums',
                    zero ? 'font-normal text-muted-foreground' : 'font-semibold text-foreground',
                  )}
                >
                  {zero ? labels.none : labels.completions(entry.completions)}
                </span>
              </div>
              <div className="h-2 w-full rounded-full bg-muted">
                {!zero && (
                  <div
                    data-testid="ranked-fill"
                    className={cn('h-full rounded-full', isTop ? 'bg-secondary' : 'bg-primary')}
                    style={{ width: `${percent}%`, minWidth: '4px' }}
                  />
                )}
              </div>
              {!zero && <span className="text-xs tabular-nums text-muted-foreground">{labels.detail(entry)}</span>}
            </div>
          </li>
        );
      })}
    </ol>
  );
};

export default RankedBarList;
