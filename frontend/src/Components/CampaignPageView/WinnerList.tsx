import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChevronDown, faChevronUp, faTrophy } from '@fortawesome/free-solid-svg-icons';
import type { PublicWinner } from '../../Services/publicService';
import { cn, textLinkClasses } from '../ui';

export interface WinnerListProps {
  winners: readonly PublicWinner[];
  /** Rows before "Ver todos os N ganhadores" (3 one column, 5 two columns). */
  limit: number;
  /** The participant's own row, marked "(você)". */
  currentClientId?: number | null;
  listId: string;
}

/**
 * Winners of an ended campaign, in place of the ranking (docs/design/campaign-page-layout.md §7):
 * same compact list as the ranking — trophy, display name and the prize won. Public-safe data only.
 */
const WinnerList = ({ winners, limit, currentClientId = null, listId }: WinnerListProps) => {
  const { t } = useTranslation();
  const [showAll, setShowAll] = useState(false);
  const cut = Math.max(1, limit);
  const hasMore = winners.length > cut;

  return (
    <>
      <ol id={listId} className="mt-2 flex flex-col gap-0.5">
        {winners.map((winner, index) => {
          const current = currentClientId !== null && currentClientId > 0 && winner.clientId === currentClientId;
          return (
            <li
              key={winner.winnerId}
              hidden={!showAll && index >= cut}
              className={cn('flex min-h-11 items-center gap-3 rounded-md px-2 py-1', current && 'bg-accent-subtle')}
            >
              <span
                aria-hidden="true"
                className="grid size-7 shrink-0 place-items-center rounded-full bg-accent text-xs text-accent-foreground"
              >
                <FontAwesomeIcon icon={faTrophy} />
              </span>
              <span className="flex min-w-0 flex-1 flex-col">
                <span className="flex min-w-0 items-baseline gap-1 text-sm font-semibold">
                  <span className="truncate" title={winner.name}>{winner.name}</span>
                  {current && <span className="shrink-0 font-normal text-muted-foreground">{t('leaderboard.you_suffix')}</span>}
                </span>
                {winner.prizeTitle && (
                  <span className="truncate text-xs text-muted-foreground" title={winner.prizeTitle}>{winner.prizeTitle}</span>
                )}
              </span>
            </li>
          );
        })}
      </ol>
      {hasMore && (
        <button
          type="button"
          aria-expanded={showAll}
          aria-controls={listId}
          onClick={() => setShowAll((open) => !open)}
          className={cn(textLinkClasses, 'mt-1 gap-2 text-sm')}
        >
          {showAll ? t('public.show_less') : t('public.winners_show_all', { count: winners.length })}
          <FontAwesomeIcon icon={showAll ? faChevronUp : faChevronDown} className="text-xs" aria-hidden="true" />
        </button>
      )}
    </>
  );
};

export default WinnerList;
