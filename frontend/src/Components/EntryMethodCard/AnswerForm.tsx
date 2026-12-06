import { useEffect, useRef, useState, type FormEvent, type KeyboardEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleExclamation, faHourglassHalf, faLightbulb, faPaperPlane,
} from '@fortawesome/free-solid-svg-icons';
import { Spinner, cn, controlClasses, describedBy, focusRing } from '../ui';
import { DEFAULT_RETRY_AFTER_SECONDS } from '../../Services/entryMethodState';
import { ApiError } from '../../Services/apiHelpers';
import type { EntryCompletionOutcome, EntryMethodData } from '../../types/campaignEntry';

/** Kinds whose card shows a form (components.md §27.1). */
export type AnswerKind = 'question' | 'secretCode' | 'wallet';

/** Native limits of the fields (the server validates again). */
export const ANSWER_MAX_LENGTH: Record<AnswerKind, number> = { question: 300, secretCode: 100, wallet: 128 };

/** Wallet format checked by the server (`INVALID_WALLET`), anticipated on submit (§27.5). */
export const WALLET_PATTERN = /^[A-Za-z0-9:_-]{26,128}$/;

/** Networks whose addresses start with `0x` (placeholder "0x…", §27.5). */
const EVM_NETWORK = /ethereum|\beth\b|evm|polygon|arbitrum|optimism|\bbase\b|\bbnb\b|\bbsc\b|avalanche/i;

const EMPTY_KEYS: Record<AnswerKind, string> = {
  question: 'entryMethod.answer.answerEmpty',
  secretCode: 'entryMethod.answer.codeEmpty',
  wallet: 'entryMethod.answer.walletEmpty',
};

export interface AnswerFormProps {
  kind: AnswerKind;
  entry: EntryMethodData;
  /** Builder preview: fields disabled, nothing is sent (§27.8). */
  preview: boolean;
  /** Sends the value as typed (`complete-entry`); resolves with the outcome. */
  onSubmit: (value: string) => void | Promise<void | EntryCompletionOutcome>;
}

type Message = { tone: 'error' | 'wait'; text: string } | null;

/**
 * Answer form of the question (7), secret code (8) and wallet (22) cards (components.md §27.1–27.5).
 * The submit button is never disabled for an empty field; the message region is always present
 * (`aria-live="assertive"`), emptied before each request so a repeated error is announced again.
 */
const AnswerForm = ({ kind, entry, preview, onSubmit }: AnswerFormProps) => {
  const { t, i18n } = useTranslation();
  const base = `em-${entry.entryMethodId}`;
  const inputId = `${base}-input`;
  const hintId = `${base}-hint`;
  const msgId = `${base}-msg`;
  const tipId = `${base}-tip`;
  const maxLength = ANSWER_MAX_LENGTH[kind];

  const [value, setValue] = useState('');
  const [sending, setSending] = useState(false);
  const [invalid, setInvalid] = useState(false);
  const [message, setMessage] = useState<Message>(null);
  /** End of the `TOO_MANY_ATTEMPTS` wait (epoch ms), or null. */
  const [waitUntil, setWaitUntil] = useState<number | null>(null);
  const [retryNotice, setRetryNotice] = useState('');
  const inputRef = useRef<HTMLInputElement>(null);
  const textareaRef = useRef<HTMLTextAreaElement>(null);
  const mountedRef = useRef(true);
  const field = (): HTMLInputElement | HTMLTextAreaElement | null => textareaRef.current ?? inputRef.current;

  // Set again on mount: StrictMode runs the cleanup once in development.
  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  // When the wait is over, the field comes back and a polite notice is announced once (§27.2).
  useEffect(() => {
    if (waitUntil === null) return undefined;
    const timer = window.setTimeout(() => {
      setWaitUntil(null);
      setMessage(null);
      setRetryNotice(t('entryMethod.answer.retryReady'));
    }, Math.max(0, waitUntil - Date.now()));
    return () => window.clearTimeout(timer);
  }, [waitUntil, t]);

  const waiting = waitUntil !== null;
  const tip = kind === 'secretCode' ? entry.instructions?.trim() || null : null;
  const network = kind === 'wallet' ? entry.entryLabel?.trim() || null : null;

  const label = kind === 'question'
    ? (entry.entryLabel?.trim() || entry.title)
    : kind === 'secretCode'
      ? t('entryMethod.answer.codeLabel')
      : network
        ? t('entryMethod.answer.walletLabelNetwork', { network })
        : t('entryMethod.answer.walletLabel');

  const hint = kind === 'question'
    ? t('entryMethod.answer.questionHint')
    : kind === 'secretCode'
      ? t('entryMethod.answer.codeHint')
      : t('entryMethod.answer.walletHint');

  const placeholder = kind === 'question'
    ? t('entryMethod.answer.questionPlaceholder')
    : kind === 'secretCode'
      ? t('entryMethod.answer.codePlaceholder')
      : network && EVM_NETWORK.test(network) ? '0x…' : undefined;

  const showError = (text: string, select = false) => {
    setInvalid(true);
    setMessage({ tone: 'error', text });
    const control = field();
    if (control) {
      control.focus();
      if (select) control.select();
    }
  };

  const submit = async () => {
    if (preview || sending || waiting) return;
    setRetryNotice('');
    const trimmed = value.trim();
    if (!trimmed) {
      showError(t(EMPTY_KEYS[kind]));
      return;
    }
    if (kind === 'wallet' && !WALLET_PATTERN.test(trimmed)) {
      showError(t('entryMethod.errors.INVALID_WALLET'));
      return;
    }

    // Emptied before the call and filled after: the same error is announced at every attempt.
    setMessage(null);
    setInvalid(false);
    setSending(true);
    let outcome: EntryCompletionOutcome | undefined;
    try {
      outcome = (await onSubmit(value)) as EntryCompletionOutcome | undefined;
    } catch (err) {
      outcome = err instanceof ApiError && err.status === 429
        ? { ok: false, rateLimited: true }
        : { ok: false, network: true };
    }
    // Accepted: the card turns "Concluída" (this form is usually gone already).
    if (!mountedRef.current) return;
    setSending(false);
    if (!outcome || outcome.ok) return;

    if (outcome.rateLimited) {
      showError(t('entryMethod.errors.rateLimited'));
      return;
    }
    if (outcome.network) {
      showError(t('entryMethod.errors.network'));
      return;
    }
    switch (outcome.code) {
      case 'WRONG_CODE':
        showError(t('entryMethod.errors.WRONG_CODE'), true);
        break;
      case 'INVALID_ANSWER':
        showError(t('entryMethod.errors.INVALID_ANSWER'));
        break;
      case 'INVALID_WALLET':
        showError(t('entryMethod.errors.INVALID_WALLET'));
        break;
      case 'TOO_MANY_ATTEMPTS': {
        const seconds = outcome.retryAfterSeconds && outcome.retryAfterSeconds > 0
          ? outcome.retryAfterSeconds
          : DEFAULT_RETRY_AFTER_SECONDS;
        const until = Date.now() + seconds * 1000;
        let time: string;
        try {
          time = new Intl.DateTimeFormat(i18n.language, { hour: '2-digit', minute: '2-digit' }).format(new Date(until));
        } catch {
          time = new Date(until).toLocaleTimeString();
        }
        // Static text (no countdown inside a live region): minutes and the absolute time.
        setInvalid(false);
        setWaitUntil(until);
        setMessage({ tone: 'wait', text: t('entryMethod.errors.TOO_MANY_ATTEMPTS', { count: Math.ceil(seconds / 60), time }) });
        field()?.focus();
        break;
      }
      default:
        // Other codes (mandatory_pending, already_completed…) are shown by the page as a toast.
        break;
    }
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submit();
  };

  // Textarea: Enter breaks the line; Ctrl/⌘+Enter sends (§27.3).
  const handleTextareaKeyDown = (event: KeyboardEvent<HTMLTextAreaElement>) => {
    if (event.key === 'Enter' && (event.ctrlKey || event.metaKey)) {
      event.preventDefault();
      void submit();
    }
  };

  const fieldClasses = cn(
    controlClasses,
    'min-h-12',
    kind !== 'question' && 'font-mono',
    kind === 'question' && 'resize-y',
  );
  const blocked = sending || waiting;
  const describedIds = describedBy(tip ? tipId : null, hintId, msgId);
  const nearLimit = kind === 'question' && value.length > 270;

  const submitButton = (
    <button
      type="submit"
      aria-disabled={blocked || undefined}
      aria-busy={sending || undefined}
      disabled={preview}
      className={cn(
        'inline-flex min-h-12 w-full shrink-0 items-center justify-center gap-2 rounded-md bg-accent px-5 text-base font-semibold text-accent-foreground shadow-pop-sm',
        'transition-colors duration-150 hover:bg-accent-hover aria-disabled:shadow-none',
        focusRing,
        kind !== 'question' && '@sm/page:w-auto @sm/page:min-w-32',
        sending ? 'cursor-progress' : blocked ? 'cursor-default' : 'cursor-pointer',
      )}
    >
      {sending ? (
        <>
          <Spinner size="sm" decorative />
          {t('entryMethod.answer.submitting')}
        </>
      ) : (
        <>
          <span>
            {t('entryMethod.answer.submit')}
            <span className="sr-only">: {entry.title}</span>
          </span>
          <FontAwesomeIcon icon={waiting ? faHourglassHalf : faPaperPlane} aria-hidden="true" />
        </>
      )}
    </button>
  );

  return (
    <form
      noValidate
      onSubmit={handleSubmit}
      aria-label={t('entryMethod.answer.formLabel', { title: entry.title })}
      aria-busy={sending || undefined}
      className="flex flex-col gap-2"
    >
      {tip && (
        <p id={tipId} className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2 text-sm text-foreground">
          <FontAwesomeIcon icon={faLightbulb} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
          <span className="whitespace-pre-line break-words">{tip}</span>
        </p>
      )}
      <label
        htmlFor={inputId}
        className={cn(
          'break-words text-foreground',
          kind === 'question' ? 'text-base font-semibold' : 'text-sm font-semibold',
        )}
      >
        {label}
      </label>

      {kind === 'question' ? (
        <>
          <textarea
            ref={textareaRef}
            id={inputId}
            rows={2}
            maxLength={maxLength}
            autoComplete="off"
            enterKeyHint="send"
            placeholder={placeholder}
            value={value}
            readOnly={blocked}
            disabled={preview}
            aria-invalid={invalid || undefined}
            aria-describedby={describedIds}
            onChange={(event) => setValue(event.target.value)}
            onKeyDown={handleTextareaKeyDown}
            className={fieldClasses}
          />
          <div className="flex items-start justify-between gap-3">
            <p id={hintId} className="text-sm text-muted-foreground">{hint}</p>
            <span
              aria-hidden="true"
              className={cn('shrink-0 text-sm tabular-nums', nearLimit ? 'font-semibold text-foreground' : 'text-muted-foreground')}
            >
              {t('entryMethod.answer.counter', { count: value.length, max: maxLength })}
            </span>
          </div>
          {submitButton}
        </>
      ) : (
        <>
          <div className="flex flex-col gap-2 @sm/page:flex-row">
            <input
              ref={inputRef}
              id={inputId}
              type="text"
              maxLength={maxLength}
              autoComplete="off"
              autoCapitalize={kind === 'secretCode' ? 'characters' : 'off'}
              autoCorrect="off"
              spellCheck={false}
              inputMode="text"
              enterKeyHint="send"
              placeholder={placeholder}
              value={value}
              readOnly={blocked}
              disabled={preview}
              aria-invalid={invalid || undefined}
              aria-describedby={describedIds}
              onChange={(event) => setValue(event.target.value)}
              className={fieldClasses}
            />
            {submitButton}
          </div>
          <p id={hintId} className="text-sm text-muted-foreground">{hint}</p>
        </>
      )}

      <p
        id={msgId}
        aria-live="assertive"
        aria-atomic="true"
        className={cn(
          'empty:hidden',
          message?.tone === 'wait'
            ? 'flex items-start gap-2 rounded-md bg-warning-subtle px-3 py-2 text-sm text-foreground'
            : 'flex items-start gap-1.5 text-sm font-medium text-danger',
        )}
      >
        {message && (
          <>
            <FontAwesomeIcon
              icon={message.tone === 'wait' ? faHourglassHalf : faCircleExclamation}
              className={cn('mt-0.5', message.tone === 'wait' && 'text-warning')}
              aria-hidden="true"
            />
            <span>{message.text}</span>
          </>
        )}
      </p>
      <p className="sr-only" aria-live="polite">{retryNotice}</p>
    </form>
  );
};

export default AnswerForm;
