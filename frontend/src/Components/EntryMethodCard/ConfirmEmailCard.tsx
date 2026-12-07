import { useEffect, useRef, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleCheck, faCircleExclamation, faEnvelopeCircleCheck, faGift, faPaperPlane, faRotateRight,
} from '@fortawesome/free-solid-svg-icons';
import { Spinner, cn } from '../ui';
import { RESEND_WAIT_SECONDS, formatWait, useResendCountdown } from '../../hooks/useResendCountdown';
import type { EmailSendOutcome, EntryCompletionOutcome, EntryMethodData } from '../../types/campaignEntry';
import { BUTTON_TONES, buttonBase, messageClasses, submitButtonClasses } from './cardStyles';

export interface ConfirmEmailCardProps {
  entry: EntryMethodData;
  /** Builder preview: "Disponível" without the e-mail, inert (§34.5). */
  preview: boolean;
  /** Participant e-mail, when the page knows it (registered in this session). */
  email?: string | null;
  /** `myParticipant.emailVerified`: true shows "Seu e-mail já está confirmado" + "Receber os pontos". */
  emailVerified?: boolean | null;
  /** The campaign requires a confirmed e-mail: the sign-up already sent a link (§34.2). */
  sentOnSignup?: boolean;
  /** `POST send-confirmation`. */
  onSend?: () => Promise<EmailSendOutcome>;
  /** Already confirmed: credits the task through `complete-entry`. */
  onClaim?: () => void | Promise<void | EntryCompletionOutcome>;
  /** `EMAIL_REQUIRED`: the card turns into "Sem e-mail". */
  onEmailRequired?: () => void;
  /** `EMAIL_ALREADY_CONFIRMED`: the page reloads `myParticipant`/`myEntries` (no error toast). */
  onAlreadyConfirmed?: () => void;
}

type Phase = 'idle' | 'sending' | 'sent' | 'claiming';

/** Outline look of "Reenviar link" (no opacity while waiting: the text keeps its contrast). */
const OUTLINE_TONE = 'border border-input bg-transparent text-foreground hover:bg-surface-2';

/**
 * Body of the "Confirmar e-mail" card (type 50, components.md §34.2): send the link, "Enviamos um
 * link…" with "Reenviar link" after 60 s, or, when the e-mail is already confirmed, "Receber os
 * pontos". The points of the link come on the page `/c/:slug/confirm-email`, not here. The "sent"
 * state lives only in the component (a reload goes back to "Disponível").
 */
const ConfirmEmailCard = ({
  entry, preview, email = null, emailVerified = null, sentOnSignup = false,
  onSend, onClaim, onEmailRequired, onAlreadyConfirmed,
}: ConfirmEmailCardProps) => {
  const { t } = useTranslation();
  const base = `em-${entry.entryMethodId}`;
  const introId = `${base}-intro`;
  const msgId = `${base}-msg`;
  const waitId = `${base}-wait`;

  const [phase, setPhase] = useState<Phase>('idle');
  /** A link was sent in this session: the card stays in "Enviado" (also while re-sending). */
  const [sentOnce, setSentOnce] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [notice, setNotice] = useState('');
  const resendRef = useRef<HTMLButtonElement>(null);
  const focusResendRef = useRef(false);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  /** Polite announcement of the card (a repeated text is still announced). */
  const announce = (text: string) => setNotice((prev) => (prev === text ? `${text} ` : text));

  const countdown = useResendCountdown({
    onWait: (seconds) => announce(t('entryMethod.confirmEmail.announceWait', { count: seconds })),
    onReady: () => announce(t('entryMethod.confirmEmail.ready')),
  });

  // Focus goes to "Reenviar link" when the card enters "Enviado" (it stays focusable while waiting).
  useEffect(() => {
    if (sentOnce && focusResendRef.current) {
      focusResendRef.current = false;
      resendRef.current?.focus();
    }
  }, [sentOnce, phase]);

  const target = email ?? t('entryMethod.confirmEmail.yourEmail');

  const send = async () => {
    if (preview || !onSend || phase === 'sending' || countdown.waiting) return;
    setMessage(null);
    setPhase('sending');
    let outcome: EmailSendOutcome;
    try {
      outcome = await onSend();
    } catch {
      outcome = { ok: false, network: true };
    }
    if (!mountedRef.current) return;
    if (outcome.ok) {
      if (!sentOnce) focusResendRef.current = true;
      announce(t(sentOnce ? 'entryMethod.confirmEmail.announceResent' : 'entryMethod.confirmEmail.announceSent', { email: target }));
      setSentOnce(true);
      setPhase('sent');
      countdown.start(RESEND_WAIT_SECONDS);
      return;
    }
    if (outcome.code === 'EMAIL_ALREADY_CONFIRMED') {
      setPhase('idle');
      onAlreadyConfirmed?.();
      return;
    }
    if (outcome.code === 'EMAIL_REQUIRED') {
      setPhase('idle');
      onEmailRequired?.();
      return;
    }
    if (outcome.code === 'CONFIRMATION_RATE_LIMITED' || outcome.rateLimited) {
      // A link went out a moment ago: the card waits as after a send (retryAfterSeconds when given).
      const seconds = outcome.retryAfterSeconds && outcome.retryAfterSeconds > 0 ? outcome.retryAfterSeconds : RESEND_WAIT_SECONDS;
      if (!sentOnce) focusResendRef.current = true;
      setSentOnce(true);
      setPhase('sent');
      countdown.start(seconds);
      setMessage(t('entryMethod.errors.CONFIRMATION_RATE_LIMITED', { time: formatWait(t, seconds) }));
      return;
    }
    setPhase(sentOnce ? 'sent' : 'idle');
    setMessage(outcome.network || !outcome.code
      ? t('entryMethod.errors.network')
      : t(`entryMethod.errors.${outcome.code}`, { defaultValue: t('entryMethod.errors.network') }));
  };

  const claim = async () => {
    if (preview || !onClaim || phase === 'claiming') return;
    setMessage(null);
    setPhase('claiming');
    let outcome: EntryCompletionOutcome | undefined;
    try {
      outcome = (await onClaim()) as EntryCompletionOutcome | undefined;
    } catch {
      outcome = { ok: false, network: true };
    }
    if (!mountedRef.current) return;
    setPhase('idle');
    if (!outcome || outcome.ok) return;
    if (outcome.code === 'EMAIL_REQUIRED') onEmailRequired?.();
    else if (outcome.rateLimited) setMessage(t('entryMethod.errors.rateLimited'));
    else if (outcome.network) setMessage(t('entryMethod.errors.network'));
    else if (outcome.code) setMessage(t(`entryMethod.errors.${outcome.code}`, { defaultValue: t('entryMethod.errors.unknown') }));
  };

  const srDetails = (
    <span className="sr-only">
      {': '}
      {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
    </span>
  );

  const sending = phase === 'sending';
  let body: ReactNode;

  if (emailVerified && !preview) {
    // --- Já confirmado (task created after the confirmation): credit directly (R7) ---
    const claiming = phase === 'claiming';
    body = (
      <>
        <p id={introId} className="flex items-start gap-2 text-sm text-foreground">
          <FontAwesomeIcon icon={faCircleCheck} className="mt-0.5 text-success" aria-hidden="true" />
          <span>{t('entryMethod.confirmEmail.alreadyVerified')}</span>
        </p>
        <button
          type="button"
          aria-disabled={claiming || undefined}
          aria-busy={claiming || undefined}
          aria-describedby={`${introId} ${msgId}`}
          onClick={() => { void claim(); }}
          className={submitButtonClasses(claiming)}
        >
          {claiming ? <Spinner size="sm" decorative /> : <FontAwesomeIcon icon={faGift} aria-hidden="true" />}
          <span>
            {claiming ? t('entryMethod.state.registering') : t('entryMethod.confirmEmail.claim')}
            {!claiming && srDetails}
          </span>
        </button>
      </>
    );
  } else if (sentOnce && !preview) {
    // --- Enviado (only in this session) ---
    const blocked = countdown.waiting || sending;
    body = (
      <>
        <div className="flex items-start gap-2 rounded-md bg-success-subtle px-3 py-2.5 text-sm text-foreground">
          <FontAwesomeIcon icon={faEnvelopeCircleCheck} className="mt-0.5 text-success" aria-hidden="true" />
          <p id={introId} className="min-w-0 break-words">
            <b className="font-semibold">{t('entryMethod.confirmEmail.sentLead', { email: target })}</b>{' '}
            {t('entryMethod.confirmEmail.sentRest')}
          </p>
        </div>
        <p className="text-sm text-muted-foreground">{t('entryMethod.confirmEmail.notArrived')}</p>
        <button
          ref={resendRef}
          type="button"
          aria-disabled={blocked || undefined}
          aria-busy={sending || undefined}
          aria-describedby={`${introId} ${waitId} ${msgId}`}
          onClick={() => { void send(); }}
          className={cn(buttonBase, OUTLINE_TONE, sending ? 'cursor-progress' : blocked ? 'cursor-default' : 'cursor-pointer')}
        >
          {sending ? <Spinner size="sm" decorative /> : <FontAwesomeIcon icon={faRotateRight} aria-hidden="true" />}
          <span>{sending ? t('entryMethod.confirmEmail.sending') : t('entryMethod.confirmEmail.resend')}</span>
        </button>
        {/* The visible number is not live: only the marks are announced (polite region below). */}
        <p id={waitId} className="text-sm tabular-nums text-muted-foreground">
          {countdown.waiting
            ? countdown.remaining > RESEND_WAIT_SECONDS
              ? t('entryMethod.confirmEmail.waitLong', { time: formatWait(t, countdown.remaining) })
              : t('entryMethod.confirmEmail.wait', { count: countdown.remaining })
            : t('entryMethod.confirmEmail.ready')}
        </p>
      </>
    );
  } else {
    // --- Disponível / Enviando ---
    const intro = sentOnSignup && !preview
      ? t('entryMethod.confirmEmail.sentOnSignup')
      : email && !preview
        ? t('entryMethod.confirmEmail.intro', { email })
        : t('entryMethod.confirmEmail.introNoValue');
    const label = sentOnSignup && !preview ? t('entryMethod.confirmEmail.resendAfterSignup') : t('entryMethod.confirmEmail.send');
    body = (
      <>
        <p id={introId} className="break-words text-sm text-foreground">{intro}</p>
        <button
          type="button"
          aria-disabled={sending || undefined}
          aria-busy={sending || undefined}
          aria-describedby={`${introId} ${msgId}`}
          onClick={() => { void send(); }}
          className={cn(buttonBase, BUTTON_TONES.active, sending && 'cursor-progress')}
        >
          {sending ? <Spinner size="sm" decorative /> : <FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />}
          <span>
            {sending ? t('entryMethod.confirmEmail.sending') : label}
            {!sending && srDetails}
          </span>
        </button>
      </>
    );
  }

  return (
    <>
      {body}
      {/* Both regions keep their place across the states, so the announcements are not lost. */}
      <p id={msgId} aria-live="assertive" aria-atomic="true" className={messageClasses('error')}>
        {message && (
          <>
            <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
            <span>{message}</span>
          </>
        )}
      </p>
      <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
    </>
  );
};

export default ConfirmEmailCard;
