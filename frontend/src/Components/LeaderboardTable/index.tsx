import { useState, type ReactElement } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChevronDown, faChevronUp, faCrown } from '@fortawesome/free-solid-svg-icons';
import { Badge, Table, cn, textLinkClasses, type TableColumn } from '../ui';

export interface LeaderboardRow {
  clientId: number;
  name: string;
  totalEntries: number;
  position: number;
}

export type LeaderboardVariant = 'table' | 'compact';

interface LeaderboardTableProps {
  entries: LeaderboardRow[];
  currentUserPosition?: number | null;
  /** `compact`: short list of the public page (docs/design/campaign-page-layout.md §6.6). */
  variant?: LeaderboardVariant;
  /** `compact`: rows shown before "Ver os N primeiros" (3 one column, 5 two columns). */
  limit?: number;
  /** `compact`: the participant's own row, marked "(você)". */
  currentClientId?: number | null;
  /** `compact`: id of the list (target of the "Ver …" button). */
  listId?: string;
}

const truncateName = (name: string, max: number = 20): string => {
  if (name.length <= max) return name;
  return `${name.substring(0, max)}...`;
};

interface CompactLeaderboardProps {
  entries: LeaderboardRow[];
  limit: number;
  isCurrent: (row: LeaderboardRow) => boolean;
  listId: string;
}

/**
 * Short ranking list (§6.6, §9.5): the first `limit` rows and "Ver os N primeiros". The current
 * participant beyond the cut shows in one extra row after a decorative "…".
 */
const CompactLeaderboard = ({ entries, limit, isCurrent, listId }: CompactLeaderboardProps) => {
  const { t } = useTranslation();
  const [showAll, setShowAll] = useState(false);
  const hasMore = entries.length > limit;

  const items = entries.flatMap((row, index): ReactElement[] => {
    const beyond = !showAll && index >= limit;
    const current = isCurrent(row);
    // Out of the cut: hidden, except the participant's own row (after the "…").
    if (beyond && !current) return [];
    const nodes: ReactElement[] = [];
    if (beyond && current) {
      nodes.push(
        <li key="gap" aria-hidden="true" className="px-2 text-sm leading-none text-muted-foreground">…</li>,
      );
    }
    nodes.push(
      <li
        key={row.clientId}
        className={cn('flex min-h-11 items-center gap-3 rounded-md px-2', current && 'bg-accent-subtle')}
      >
        <span
          className={cn(
            'grid size-7 shrink-0 place-items-center rounded-full text-xs font-bold tabular-nums',
            row.position === 1 ? 'bg-accent text-accent-foreground' : 'bg-muted text-foreground',
          )}
        >
          {row.position}
        </span>
        <span className="flex min-w-0 flex-1 items-baseline gap-1 text-sm">
          <span className="truncate" title={row.name}>{row.name}</span>
          {current && <span className="shrink-0 text-muted-foreground">{t('leaderboard.you_suffix')}</span>}
        </span>
        <span className="text-sm font-semibold tabular-nums">
          {row.totalEntries}
          <span className="sr-only"> {t('leaderboard.points')}</span>
        </span>
      </li>,
    );
    return nodes;
  });

  return (
    <>
      <ol id={listId} className="mt-2 flex flex-col gap-0.5">{items}</ol>
      {hasMore && (
        <button
          type="button"
          aria-expanded={showAll}
          aria-controls={listId}
          onClick={() => setShowAll((open) => !open)}
          className={cn(textLinkClasses, 'mt-1 gap-2 text-sm')}
        >
          {showAll ? t('public.show_less') : t('leaderboard.show_more', { count: entries.length })}
          <FontAwesomeIcon icon={showAll ? faChevronUp : faChevronDown} className="text-xs" aria-hidden="true" />
        </button>
      )}
    </>
  );
};

/** Ranking table (docs/design/mockups/public-campaign.html, "Quem mais pontuou"). */
const LeaderboardTable = ({
  entries, currentUserPosition, variant = 'table', limit = 3, currentClientId = null, listId = 'leaderboard-list',
}: LeaderboardTableProps) => {
  const { t } = useTranslation();

  if (!entries || entries.length === 0) {
    return <p className="text-center text-muted-foreground">{t('leaderboard.empty')}</p>;
  }

  const isCurrent = (row: LeaderboardRow): boolean =>
    (currentClientId !== null && currentClientId > 0 && row.clientId === currentClientId)
    || (currentUserPosition != null && currentUserPosition === row.position);

  if (variant === 'compact') {
    return <CompactLeaderboard entries={entries} limit={Math.max(1, limit)} isCurrent={isCurrent} listId={listId} />;
  }

  const columns: TableColumn<LeaderboardRow>[] = [
    {
      key: 'position',
      header: t('leaderboard.position'),
      className: 'w-16',
      accessor: (row) => (
        <span
          className={cn(
            'inline-flex h-7 min-w-7 items-center justify-center gap-1 rounded-full px-1.5 font-display text-xs font-bold',
            row.position === 1 ? 'bg-accent text-accent-foreground' : 'bg-surface-2',
          )}
        >
          {row.position === 1 && <FontAwesomeIcon icon={faCrown} aria-hidden="true" />}
          {row.position}
        </span>
      ),
    },
    {
      key: 'name',
      header: t('leaderboard.name'),
      rowHeader: true,
      accessor: (row) => (
        <span className="inline-flex flex-wrap items-center gap-2">
          {truncateName(row.name)}
          {currentUserPosition === row.position && <Badge variant="primarySolid">{t('leaderboard.you')}</Badge>}
        </span>
      ),
    },
    {
      key: 'totalEntries',
      header: t('leaderboard.entries'),
      numeric: true,
      className: 'font-semibold',
    },
  ];

  return (
    <Table
      columns={columns}
      rows={entries}
      rowKey={(row) => row.clientId}
      caption={t('leaderboard.caption', { count: entries.length })}
    />
  );
};

export default LeaderboardTable;
