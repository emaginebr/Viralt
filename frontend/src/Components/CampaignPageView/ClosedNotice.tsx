import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCirclePause, faFlagCheckered } from '@fortawesome/free-solid-svg-icons';

export interface ClosedNoticeProps {
  /** Prefixed element id. */
  id: (name: string) => string;
  /** Paused (status 4): "A participação está pausada no momento.". */
  paused: boolean;
  /** End date already formatted (null: the text without date). */
  endLabel: string | null;
  /** A registered participant also sees the final points. */
  registered: boolean;
  totalPoints: number;
}

/**
 * Ended or paused campaign, in place of the registration/progress card
 * (docs/design/campaign-page-layout.md §7): "Inscrições encerradas" with the end date and the
 * winners notice, or the paused message; the registered participant keeps the final points.
 */
const ClosedNotice = ({ id, paused, endLabel, registered, totalPoints }: ClosedNoticeProps) => {
  const { t } = useTranslation();
  const text = paused
    ? t('public.paused_text')
    : endLabel ? t('public.closed_text', { date: endLabel }) : t('public.closed_text_no_date');

  return (
    <section
      aria-labelledby={id('closed-title')}
      className="rounded-lg border border-border bg-surface p-4 text-surface-foreground shadow-sm @sm/page:p-5"
    >
      <div className="flex flex-wrap items-start justify-between gap-x-6 gap-y-3">
        <div className="flex min-w-0 flex-1 basis-56 items-start gap-3">
          <span aria-hidden="true" className="grid size-10 shrink-0 place-items-center rounded-full bg-info-subtle text-info">
            <FontAwesomeIcon icon={paused ? faCirclePause : faFlagCheckered} />
          </span>
          <div className="min-w-0">
            <h2 id={id('closed-title')} className="font-display text-xl font-bold">
              {paused ? t('public.paused_title') : t('public.closed_title')}
            </h2>
            <p className="mt-1 text-sm text-muted-foreground">{text}</p>
          </div>
        </div>
        {registered && (
          <div className="text-left @sm/page:text-right">
            <p className="text-xs text-muted-foreground">{t('public.final_points_label')}</p>
            <p className="font-display text-3xl font-bold tabular-nums text-gradient-brand">
              {t('public.points_value', { count: totalPoints })}
            </p>
          </div>
        )}
      </div>
    </section>
  );
};

export default ClosedNotice;
