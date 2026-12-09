import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faFlagCheckered, faHourglassHalf } from '@fortawesome/free-solid-svg-icons';
import { Alert } from '../ui';

/**
 * `blocks` = 4 big blocks; `inline` = one line (widget header); `compact` = the solid card of the
 * public page hero (docs/design/campaign-page-layout.md §6.2).
 */
export type CountdownVariant = 'blocks' | 'inline' | 'compact';

interface CountdownTimerProps {
  /** End of the campaign (UTC `timestamp without time zone` or ISO). */
  endDate?: string | null;
  variant?: CountdownVariant;
  /** `compact`: start in the future (scheduled campaign) → "Começa em", counting to it. */
  startDate?: string | null;
  /** `compact`: show the "Encerrada em" line even before the end (ended or paused by status). */
  ended?: boolean;
  /** `compact`: participants shown next to the heading (hidden when 0). */
  participants?: number;
  /** `compact`: id of the `h2` ("Termina em" / "Começa em"). */
  headingId?: string;
}

interface TimeLeft {
  days: number;
  hours: number;
  minutes: number;
  seconds: number;
  totalMs: number;
}

const DAY_MS = 1000 * 60 * 60 * 24;

const calculateTimeLeft = (target: string | null | undefined): TimeLeft | null => {
  if (!target) return null;
  const diff = new Date(target).getTime() - Date.now();
  if (Number.isNaN(diff) || diff <= 0) return null;
  return {
    days: Math.floor(diff / DAY_MS),
    hours: Math.floor((diff / (1000 * 60 * 60)) % 24),
    minutes: Math.floor((diff / (1000 * 60)) % 60),
    seconds: Math.floor((diff / 1000) % 60),
    totalMs: diff,
  };
};

const pad = (n: number): string => String(n).padStart(2, '0');

const formatDate = (value: string | null | undefined, language: string, options: Intl.DateTimeFormatOptions): string => {
  if (!value) return '';
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return '';
  try {
    return new Intl.DateTimeFormat(language, options).format(date);
  } catch {
    return date.toLocaleString();
  }
};

const LONG_DATE: Intl.DateTimeFormatOptions = {
  year: 'numeric', month: 'long', day: 'numeric', hour: '2-digit', minute: '2-digit',
};
const SHORT_DATE: Intl.DateTimeFormatOptions = { year: 'numeric', month: '2-digit', day: '2-digit' };

/**
 * Countdown (docs/design/components.md §18.1). The live digits are aria-hidden; screen readers
 * get a static sentence with the end date, so nothing is announced every second.
 */
const CountdownTimer = ({
  endDate = null, variant = 'blocks', startDate = null, ended = false, participants = 0, headingId,
}: CountdownTimerProps) => {
  const { t, i18n } = useTranslation();
  // `compact` of a scheduled campaign counts to the start.
  const startsLater = variant === 'compact' && !ended && calculateTimeLeft(startDate) !== null;
  const target = startsLater ? startDate : endDate;
  const [timeLeft, setTimeLeft] = useState<TimeLeft | null>(() => calculateTimeLeft(target));

  useEffect(() => {
    setTimeLeft(calculateTimeLeft(target));
    const timer = setInterval(() => {
      setTimeLeft(calculateTimeLeft(target));
    }, 1000);
    return () => clearInterval(timer);
  }, [target]);

  const targetLabel = useMemo((): string => formatDate(target, i18n.language, LONG_DATE), [target, i18n.language]);

  if (variant === 'compact') {
    const participantsLine = participants > 0 && (
      <p className="text-xs text-muted-foreground">
        <b className="font-semibold text-foreground tabular-nums">{participants.toLocaleString()}</b>{' '}
        {t('public.participants_suffix')}
      </p>
    );

    if (ended || !timeLeft) {
      const endShort = formatDate(endDate, i18n.language, SHORT_DATE);
      return (
        <div className="rounded-lg bg-surface p-3 text-surface-foreground">
          <h2 id={headingId} className="flex items-center gap-2 font-sans text-sm font-semibold">
            <FontAwesomeIcon icon={faFlagCheckered} className="text-muted-foreground" aria-hidden="true" />
            {endShort ? t('public.ended_on', { date: endShort }) : t('countdown.ended')}
          </h2>
          {participantsLine && <div className="mt-1">{participantsLine}</div>}
        </div>
      );
    }

    const blocks: Array<{ key: string; value: string; label: string }> = [
      { key: 'd', value: String(timeLeft.days), label: t('countdown.days') },
      { key: 'h', value: pad(timeLeft.hours), label: t('countdown.hours') },
      { key: 'm', value: pad(timeLeft.minutes), label: t('countdown.minutes') },
      { key: 's', value: pad(timeLeft.seconds), label: t('countdown.seconds') },
    ];

    return (
      <div className="rounded-lg bg-surface p-2.5 text-surface-foreground @sm/page:p-3">
        <div className="mb-1.5 flex flex-wrap items-baseline justify-between gap-x-3 @sm/page:mb-2">
          <h2 id={headingId} className="flex items-center gap-2 font-sans text-sm font-semibold">
            <FontAwesomeIcon icon={faHourglassHalf} className="text-link" aria-hidden="true" />
            {startsLater ? t('public.starts_in') : t('public.ends_in')}
          </h2>
          {participantsLine}
        </div>
        <p className="sr-only">
          {startsLater ? t('countdown.starts_at', { date: targetLabel }) : t('countdown.ends_at', { date: targetLabel })}
        </p>
        <div className="grid grid-cols-4 gap-1.5" aria-hidden="true">
          {blocks.map((block) => (
            // Number and unit on one line ("19 dias"); they wrap back to two lines when the block is narrow.
            <div
              key={block.key}
              className="flex flex-wrap items-baseline justify-center gap-x-0.5 rounded-md bg-surface-2 px-0.5 py-1 text-center text-foreground"
            >
              <span className="font-display text-xl font-bold leading-tight tabular-nums @4xl/page:text-2xl">{block.value}</span>
              <span className="text-[0.6875rem] uppercase text-muted-foreground">{block.label}</span>
            </div>
          ))}
        </div>
      </div>
    );
  }

  if (!timeLeft) {
    return (
      <p className="flex items-center gap-2 text-sm font-semibold">
        <FontAwesomeIcon icon={faFlagCheckered} aria-hidden="true" />
        {t('countdown.ended')}
      </p>
    );
  }

  const srText = t('countdown.ends_at', { date: targetLabel });

  if (variant === 'inline') {
    return (
      <span>
        <span aria-hidden="true" className="font-semibold tabular-nums">
          {t('countdown.compact', {
            days: timeLeft.days,
            hours: pad(timeLeft.hours),
            minutes: pad(timeLeft.minutes),
          })}
        </span>
        <span className="sr-only">{srText}</span>
      </span>
    );
  }

  const blocks: Array<{ key: string; value: string; label: string }> = [
    { key: 'd', value: String(timeLeft.days), label: t('countdown.days') },
    { key: 'h', value: pad(timeLeft.hours), label: t('countdown.hours') },
    { key: 'm', value: pad(timeLeft.minutes), label: t('countdown.minutes') },
    { key: 's', value: pad(timeLeft.seconds), label: t('countdown.seconds') },
  ];

  return (
    <div className="flex flex-col gap-3">
      <p className="sr-only">{srText}</p>
      <div className="grid grid-cols-4 gap-2" aria-hidden="true">
        {blocks.map((block) => (
          <div key={block.key} className="rounded-md bg-surface-2 px-1 py-2 text-center text-foreground">
            <span className="block font-display text-3xl font-bold tabular-nums">{block.value}</span>
            <span className="text-xs uppercase tracking-wide text-muted-foreground">{block.label}</span>
          </div>
        ))}
      </div>
      {timeLeft.totalMs < DAY_MS && <Alert variant="warning" title={t('countdown.last_hours')} />}
    </div>
  );
};

export default CountdownTimer;
