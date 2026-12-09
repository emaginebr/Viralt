import type { Ref } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faArrowTrendUp, faCopy, faEnvelope, faTrophy } from '@fortawesome/free-solid-svg-icons';
import { faWhatsapp } from '@fortawesome/free-brands-svg-icons';
import { buttonClasses } from '../ui';

export interface ProgressCardProps {
  /** Prefixed element id. */
  id: (name: string) => string;
  sectionRef?: Ref<HTMLElement>;
  /** Focus target after the registration (`tabindex="-1"`), as before. */
  titleRef?: Ref<HTMLHeadingElement>;
  totalPoints: number;
  done: number;
  total: number;
  /** Every task done (state "Você concluiu todas as tarefas!"). */
  allDone: boolean;
  /** Some task is daily ("Volte amanhã…" line when all are done). */
  hasDaily: boolean;
  /** Participant's `?ref=` link (public code); null hides the share row. */
  referralLink: string | null;
  /** With a referral task its card owns the link: the share row shows only when all is done. */
  hasReferralTask: boolean;
  campaignTitle: string;
  onCopyLink?: (link: string) => void;
}

const shareButtonClasses = buttonClasses({ variant: 'outline', size: 'sm', className: 'flex-1' });

/**
 * Progress of a registered participant (docs/design/campaign-page-layout.md §6.3): points, "N de M
 * tarefas concluídas" with a decorative bar and the share buttons (Copiar link, WhatsApp, E-mail)
 * when there is no referral task. Replaces the old "Você está participando!" panel.
 */
const ProgressCard = ({
  id, sectionRef, titleRef, totalPoints, done, total, allDone, hasDaily, referralLink, hasReferralTask,
  campaignTitle, onCopyLink,
}: ProgressCardProps) => {
  const { t } = useTranslation();
  const percent = total > 0 ? Math.round((Math.min(done, total) / total) * 100) : 0;
  const showsShare = !!referralLink && (!hasReferralTask || allDone);
  const shareText = referralLink ? t('public.share_message', { link: referralLink }) : '';

  return (
    <section
      ref={sectionRef}
      aria-labelledby={id('success-title')}
      className="brand-edge scroll-mt-4 rounded-lg p-4 text-surface-foreground shadow-pop @sm/page:p-5"
    >
      <div className="flex flex-wrap items-center justify-between gap-x-6 gap-y-3">
        <div className="flex min-w-0 flex-1 basis-56 items-center gap-3">
          <span
            aria-hidden="true"
            className="grid size-11 shrink-0 place-items-center rounded-full bg-accent text-xl text-accent-foreground shadow-pop-sm motion-safe:animate-rise-in"
          >
            <FontAwesomeIcon icon={allDone ? faTrophy : faArrowTrendUp} />
          </span>
          <div className="min-w-0">
            <h2
              id={id('success-title')}
              ref={titleRef}
              tabIndex={-1}
              className="font-display text-xl font-bold focus:outline-none"
            >
              {allDone ? t('public.all_done_title') : t('public.success_title')}
            </h2>
            <p className="text-sm text-muted-foreground">
              {allDone ? (hasDaily ? t('public.all_done_daily') : t('public.points_hint')) : t('public.points_hint')}
            </p>
          </div>
        </div>
        <div className="text-left @sm/page:text-right">
          <p className="text-xs text-muted-foreground">{t('public.points_label')}</p>
          <p className="font-display text-3xl font-bold tabular-nums text-gradient-brand">
            {t('public.points_value', { count: totalPoints })}
          </p>
        </div>
      </div>

      {total > 0 && (
        <div className="mt-3 flex flex-col gap-1.5 border-t border-border pt-3">
          <p className="text-sm">
            <b className="font-semibold tabular-nums">{t('public.progress_tasks', { done, total })}</b>
          </p>
          {/* Decorative: the sentence above carries the information. */}
          <div aria-hidden="true" className="h-2 w-full overflow-hidden rounded-full bg-muted">
            <div className="h-full rounded-full bg-brand-gradient" style={{ width: `${percent}%` }} />
          </div>
        </div>
      )}

      {showsShare && referralLink && (
        <div className="mt-3 flex flex-col gap-2">
          <h3 className="font-sans text-sm font-semibold">{t('public.refer_title')}</h3>
          <div className="flex flex-wrap gap-2">
            <button type="button" className={shareButtonClasses} onClick={() => onCopyLink?.(referralLink)}>
              <FontAwesomeIcon icon={faCopy} aria-hidden="true" />
              {t('public.copy_referral_link')}
            </button>
            <a
              href={`https://wa.me/?text=${encodeURIComponent(shareText)}`}
              target="_blank"
              rel="noopener noreferrer"
              className={shareButtonClasses}
            >
              <FontAwesomeIcon icon={faWhatsapp} aria-hidden="true" />
              {t('public.share_whatsapp')}
              <span className="sr-only"> {t('shared.opensNewTab')}</span>
            </a>
            <a
              href={`mailto:?subject=${encodeURIComponent(campaignTitle)}&body=${encodeURIComponent(shareText)}`}
              className={shareButtonClasses}
            >
              <FontAwesomeIcon icon={faEnvelope} aria-hidden="true" />
              {t('public.share_email')}
            </a>
          </div>
        </div>
      )}
    </section>
  );
};

export default ProgressCard;
