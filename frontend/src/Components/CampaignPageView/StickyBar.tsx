import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowDown, faTicket } from '@fortawesome/free-solid-svg-icons';
import { buttonClasses } from '../ui';

export interface StickyBarProps {
  /** Registration or progress card: the bar shows only once it left the screen by the top. */
  anchor: HTMLElement | null;
  registered: boolean;
  totalPoints: number;
  done: number;
  total: number;
  /** Visitor: "Participar agora" → first field of the registration form. */
  onJoin: () => void;
  /** Registered: "Próxima tarefa" → `TaskList.openNext()`. */
  onNext: () => void;
}

/**
 * Bar at the bottom of the one-column page (docs/design/campaign-page-layout.md §6.8): `sticky`,
 * never `fixed` (it works inside the preview's scroll box too), hidden from two columns on
 * (`@4xl/page:hidden`). It stays `hidden` (no space, no tab stop) while the registration/progress
 * card is on screen or below it. The page renders it only in `live` mode, with the campaign open
 * and some task left.
 */
const StickyBar = ({ anchor, registered, totalPoints, done, total, onJoin, onNext }: StickyBarProps) => {
  const { t } = useTranslation();
  const [visible, setVisible] = useState(false);

  useEffect(() => {
    if (!anchor || typeof window.IntersectionObserver !== 'function') {
      setVisible(false);
      return undefined;
    }
    const observer = new window.IntersectionObserver((records) => {
      const record = records[records.length - 1];
      if (record) setVisible(!record.isIntersecting && record.boundingClientRect.top < 0);
    });
    observer.observe(anchor);
    return () => observer.disconnect();
  }, [anchor]);

  const percent = total > 0 ? Math.round((Math.min(done, total) / total) * 100) : 0;

  return (
    <div data-testid="sticky-bar" hidden={!visible} className="sticky bottom-0 z-10 min-w-0 @4xl/page:hidden">
      {registered ? (
        <div
          role="region"
          aria-label={t('public.sticky_progress_label')}
          className="mt-2 flex items-center gap-3 rounded-t-xl border border-b-0 border-border bg-surface px-4 py-2 text-surface-foreground shadow-lg"
        >
          <div className="min-w-0 flex-1">
            <p className="text-sm">
              <b className="font-display text-lg tabular-nums">{t('public.points_value', { count: totalPoints })}</b>
              {' · '}
              <span className="tabular-nums">{t('public.sticky_tasks', { done, total })}</span>
            </p>
            <div aria-hidden="true" className="mt-1 h-1.5 w-full overflow-hidden rounded-full bg-muted">
              <div className="h-full rounded-full bg-brand-gradient" style={{ width: `${percent}%` }} />
            </div>
          </div>
          <button type="button" onClick={onNext} className={buttonClasses({ variant: 'accent', size: 'sm', className: 'shrink-0' })}>
            {t('public.next_task')}
            <FontAwesomeIcon icon={faArrowDown} className="text-xs" aria-hidden="true" />
          </button>
        </div>
      ) : (
        <div className="mt-2 rounded-t-xl border border-b-0 border-border bg-surface px-4 py-2 shadow-lg">
          <button
            type="button"
            onClick={onJoin}
            className={buttonClasses({ variant: 'primary', size: 'md', fullWidth: true, className: 'min-h-12' })}
          >
            <FontAwesomeIcon icon={faTicket} aria-hidden="true" />
            {t('public.sticky_join')}
          </button>
        </div>
      )}
    </div>
  );
};

export default StickyBar;
