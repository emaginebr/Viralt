import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import type { TFunction } from 'i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleCheck, faCircleExclamation, faClock, faEnvelopeCircleCheck, faRotateRight,
} from '@fortawesome/free-solid-svg-icons';
import { Button, cn } from '../ui';
import { useAuth } from '../../hooks/useAuth';
import { RESEND_WAIT_SECONDS, formatWait, useResendCountdown } from '../../hooks/useResendCountdown';
import type { EmailSendOutcome } from '../../types/campaignEntry';

/** Texts of a notice (the panel and the public page say different things, §35.3 and §35.4). */
export interface EmailNoticeTexts {
  resend: string;
  resending: string;
  /** Success line after a re-send */
  resent: string;
  /** Visible countdown of a short wait (`{{count}}` seconds) */
  wait: (seconds: number) => string;
  /** Visible countdown of a long wait (rate limit), in words */
  availableIn: (time: string) => string;
  /** Countdown over */
  ready: string;
  /** Rate limit line (`{{time}}` in words) */
  limited: (time: string) => string;
  /** Network/500 line */
  failed: string;
  /** Polite announcements: after the send, at 30/10 s */
  announceSent: string;
  announceWait: (seconds: number) => string;
}

export interface EmailNoticeBannerProps {
  /** Prefix of the element ids */
  idPrefix: string;
  title: ReactNode;
  text: ReactNode;
  texts: EmailNoticeTexts;
  /** `panel`: `min-h-11` button; `public`: `min-h-12`, full width under `@sm/page` */
  variant: 'panel' | 'public';
  onResend?: () => Promise<EmailSendOutcome>;
  /** `EMAIL_ALREADY_CONFIRMED`: the owner refreshes its state (the notice goes away). */
  onAlreadyConfirmed?: () => void;
  className?: string;
}

/** Placeholder passed as an interpolation value, replaced by a `<b>` (one translation key per text). */
export const BOLD_MARK = '%%VALUE%%';

/** Puts `value` in bold where `BOLD_MARK` was interpolated; without the mark, the text as is. */
export const withBoldValue = (template: string, value: string): ReactNode => {
  const parts = template.split(BOLD_MARK);
  if (parts.length < 2) return template;
  return (
    <>
      {parts.map((part, index) => (
        <span key={index}>
          {index > 0 && <b className="break-all font-semibold">{value}</b>}
          {part}
        </span>
      ))}
    </>
  );
};

type ResultLine ={ tone: 'success' | 'limit' | 'error'; text: string } | null;

const RESULT_ICONS = {
  success: { icon: faCircleCheck, className: 'text-success' },
  limit: { icon: faClock, className: 'text-warning' },
  error: { icon: faCircleExclamation, className: 'text-danger' },
} as const;

/**
 * "Confirme seu e-mail" notice with "Reenviar" (components.md §35.3 and §35.4): warning box with a
 * left border, result line (icon + text), visible countdown that is not a live region and a polite
 * region for the marks. No "close": it goes away when the e-mail is confirmed.
 */
export const EmailNoticeBanner = ({
  idPrefix, title, text, texts, variant, onResend, onAlreadyConfirmed, className,
}: EmailNoticeBannerProps) => {
  const headingId = `${idPrefix}-h`;
  const textId = `${idPrefix}-d`;
  const waitId = `${idPrefix}-w`;
  const [sending, setSending] = useState(false);
  const [result, setResult] = useState<ResultLine>(null);
  const [notice, setNotice] = useState('');
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  const announce = (message: string) => setNotice((prev) => (prev === message ? `${message} ` : message));

  const countdown = useResendCountdown({
    onWait: (seconds) => announce(texts.announceWait(seconds)),
    onReady: () => announce(texts.ready),
  });
  const { t } = useTranslation();

  const resend = async () => {
    if (!onResend || sending || countdown.waiting) return;
    setSending(true);
    setResult(null);
    let outcome: EmailSendOutcome;
    try {
      outcome = await onResend();
    } catch {
      outcome = { ok: false, network: true };
    }
    if (!mountedRef.current) return;
    setSending(false);
    if (outcome.ok) {
      setResult({ tone: 'success', text: texts.resent });
      countdown.start(RESEND_WAIT_SECONDS);
      announce(texts.announceSent);
      return;
    }
    if (outcome.code === 'EMAIL_ALREADY_CONFIRMED') {
      onAlreadyConfirmed?.();
      return;
    }
    if (outcome.code === 'CONFIRMATION_RATE_LIMITED' || outcome.rateLimited) {
      const seconds = outcome.retryAfterSeconds && outcome.retryAfterSeconds > 0 ? outcome.retryAfterSeconds : RESEND_WAIT_SECONDS;
      const line = texts.limited(formatWait(t, seconds));
      setResult({ tone: 'limit', text: line });
      countdown.start(seconds);
      announce(line);
      return;
    }
    setResult({ tone: 'error', text: texts.failed });
    announce(texts.failed);
  };

  const blocked = sending || countdown.waiting;
  const waitText = countdown.waiting
    ? countdown.remaining > RESEND_WAIT_SECONDS
      ? texts.availableIn(formatWait(t, countdown.remaining))
      : texts.wait(countdown.remaining)
    : result?.tone === 'success' || result?.tone === 'limit' ? texts.ready : '';

  return (
    <div
      role="region"
      aria-labelledby={headingId}
      className={cn(
        'flex flex-col gap-3 rounded-lg border border-l-4 border-warning/40 border-l-warning bg-warning-subtle p-4 text-foreground',
        variant === 'panel' ? '@container/banner' : '',
        className,
      )}
    >
      <div className={cn('flex flex-col gap-3', variant === 'panel' ? '@lg/banner:flex-row @lg/banner:items-center' : '')}>
        <div className="flex min-w-0 flex-1 items-start gap-3">
          <FontAwesomeIcon icon={faEnvelopeCircleCheck} className="mt-0.5 text-xl text-warning" aria-hidden="true" />
          <div className="flex min-w-0 flex-col gap-1">
            <p id={headingId} className="font-semibold">{title}</p>
            <p id={textId} className="break-words text-sm">{text}</p>
            {result && (
              <p className="flex items-start gap-2 text-sm font-semibold">
                <FontAwesomeIcon icon={RESULT_ICONS[result.tone].icon} className={cn('mt-0.5', RESULT_ICONS[result.tone].className)} aria-hidden="true" />
                <span>{result.text}</span>
              </p>
            )}
          </div>
        </div>
        <div className={cn('flex shrink-0 flex-col gap-1', variant === 'panel' ? '@lg/banner:items-end' : '@sm/page:items-start')}>
          <Button
            variant="outline"
            aria-describedby={`${textId} ${waitId}`}
            aria-disabled={blocked || undefined}
            aria-busy={sending || undefined}
            onClick={() => { void resend(); }}
            // `aria-disabled` keeps the focus; no opacity (the text keeps its contrast while waiting).
            className={cn(
              'aria-disabled:pointer-events-auto aria-disabled:cursor-default aria-disabled:opacity-100',
              variant === 'public' ? 'min-h-12 w-full @sm/page:w-auto' : 'min-h-11',
            )}
            leftIcon={<FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
          >
            {sending ? texts.resending : texts.resend}
          </Button>
          <p id={waitId} className="text-sm tabular-nums text-muted-foreground empty:hidden">{waitText}</p>
        </div>
      </div>
      <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
    </div>
  );
};

/** Texts of the organizer's re-send (`api/auth/resend-confirmation`), shared by every panel notice. */
export const accountEmailNoticeTexts = (t: TFunction): EmailNoticeTexts => ({
  resend: t('auth.confirmEmail.resend'),
  resending: t('auth.confirmEmail.resending'),
  resent: t('auth.confirmEmail.resent'),
  wait: (count) => t('auth.confirmEmail.wait', { count }),
  availableIn: (time) => t('auth.confirmEmail.availableIn', { time }),
  ready: t('auth.confirmEmail.ready'),
  limited: (time) => t('auth.errors.CONFIRMATION_RATE_LIMITED', { time }),
  failed: t('auth.confirmEmail.resendFailed'),
  announceSent: t('auth.confirmEmail.announceSent'),
  announceWait: (count) => t('auth.confirmEmail.announceWait', { count }),
});

/**
 * Panel notice "Confirme seu e-mail" (components.md §35.3): shown while the organizer's e-mail is not
 * confirmed (`AuthContext.emailConfirmed === false`), with "Reenviar e-mail de confirmação".
 */
const EmailConfirmationBanner = ({ className }: { className?: string }) => {
  const { t } = useTranslation();
  const { isAuthenticated, emailConfirmed, user, resendConfirmation, loadProfile } = useAuth();
  const userId = user?.userId ?? null;
  const unknown = isAuthenticated && !!user && user.emailConfirmed === undefined;

  // A session saved before feature 010 has no `emailConfirmed`: ask GET /me once.
  useEffect(() => {
    if (unknown) void loadProfile();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [unknown, userId]);

  if (!isAuthenticated || emailConfirmed !== false) return null;

  const texts = accountEmailNoticeTexts(t);

  return (
    <EmailNoticeBanner
      idPrefix="ec"
      variant="panel"
      className={className}
      title={t('auth.confirmEmail.bannerTitle')}
      text={withBoldValue(t('auth.confirmEmail.bannerText', { email: BOLD_MARK }), user?.email ?? '')}
      texts={texts}
      onResend={resendConfirmation}
      onAlreadyConfirmed={() => { void loadProfile(); }}
    />
  );
};

export default EmailConfirmationBanner;
