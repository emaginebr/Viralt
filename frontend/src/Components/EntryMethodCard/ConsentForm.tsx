import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleExclamation, faEnvelopeOpenText } from '@fortawesome/free-solid-svg-icons';
import { Spinner, cn } from '../ui';
import { ApiError } from '../../Services/apiHelpers';
import type { EntryCompletionOutcome, EntryMethodData } from '../../types/campaignEntry';
import { messageClasses, submitButtonClasses } from './cardStyles';

export interface ConsentFormProps {
  entry: EntryMethodData;
  /** Participant e-mail (from the registration), when the page knows it */
  email?: string | null;
  /** Builder preview: box unchecked, nothing is sent (§31.8). */
  preview: boolean;
  /** Sends `consent: true` (`complete-entry`); resolves with the outcome. */
  onSubmit: () => void | Promise<void | EntryCompletionOutcome>;
  /** `EMAIL_REQUIRED`: the card switches to the "no e-mail" state. */
  onEmailRequired?: () => void;
}

/**
 * Newsletter card form (type 4, components.md §31.5): a checkbox whose label is the organizer's
 * text (plain text), never checked by default; submitting unchecked is refused locally.
 */
const ConsentForm = ({ entry, email = null, preview, onSubmit, onEmailRequired }: ConsentFormProps) => {
  const { t } = useTranslation();
  const base = `em-${entry.entryMethodId}`;
  const checkboxId = `${base}-c`;
  const emailId = `${base}-email`;
  const msgId = `${base}-msg`;
  const consentText = entry.entryLabel?.trim() || entry.title;

  const [checked, setChecked] = useState(false);
  const [invalid, setInvalid] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const checkboxRef = useRef<HTMLInputElement>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  const showError = (text: string) => {
    setMessage(text);
    checkboxRef.current?.focus();
  };

  const submit = async () => {
    if (preview || sending) return;
    setMessage(null);
    if (!checked) {
      setInvalid(true);
      showError(t('entryMethod.errors.CONSENT_REQUIRED'));
      return;
    }
    setSending(true);
    let outcome: EntryCompletionOutcome | undefined;
    try {
      outcome = (await onSubmit()) as EntryCompletionOutcome | undefined;
    } catch (err) {
      outcome = err instanceof ApiError && err.status === 429
        ? { ok: false, rateLimited: true }
        : { ok: false, network: true };
    }
    if (!mountedRef.current) return;
    setSending(false);
    if (!outcome || outcome.ok) return;
    if (outcome.rateLimited) showError(t('entryMethod.errors.rateLimited'));
    else if (outcome.network) showError(t('entryMethod.errors.network'));
    else if (outcome.code === 'CONSENT_REQUIRED') {
      setInvalid(true);
      showError(t('entryMethod.errors.CONSENT_REQUIRED'));
    } else if (outcome.code === 'EMAIL_REQUIRED') onEmailRequired?.();
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submit();
  };

  return (
    <form
      noValidate
      onSubmit={handleSubmit}
      aria-label={t('entryMethod.newsletter.formLabel', { title: entry.title })}
      aria-busy={sending || undefined}
      className="flex flex-col gap-2"
    >
      <label
        htmlFor={checkboxId}
        className={cn(
          'flex min-h-11 cursor-pointer items-start gap-3 rounded-md bg-background p-3',
          'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
          invalid ? 'border-2 border-danger' : 'border border-input',
        )}
      >
        <input
          ref={checkboxRef}
          id={checkboxId}
          type="checkbox"
          checked={checked}
          disabled={preview}
          aria-invalid={invalid || undefined}
          aria-describedby={`${emailId} ${msgId}`}
          onChange={(event) => {
            if (sending) return;
            setChecked(event.target.checked);
            if (event.target.checked) {
              setInvalid(false);
              setMessage(null);
            }
          }}
          className="mt-0.5 size-5 shrink-0 accent-primary"
        />
        {/* The organizer text is the label, as plain text. */}
        <span className="min-w-0 whitespace-pre-line break-words text-base text-foreground">{consentText}</span>
      </label>
      <p id={emailId} className="break-words text-sm text-muted-foreground">
        {email ? t('entryMethod.newsletter.emailNote', { email }) : t('entryMethod.newsletter.emailNoteNoValue')}
      </p>
      <p id={msgId} aria-live="assertive" aria-atomic="true" className={messageClasses('error')}>
        {message && (
          <>
            <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
            <span>{message}</span>
          </>
        )}
      </p>
      <button
        type="submit"
        aria-disabled={sending || undefined}
        aria-busy={sending || undefined}
        disabled={preview}
        className={submitButtonClasses(sending)}
      >
        {sending ? (
          <>
            <Spinner size="sm" decorative />
            {t('entryMethod.answer.submitting')}
          </>
        ) : (
          <>
            <FontAwesomeIcon icon={faEnvelopeOpenText} aria-hidden="true" />
            <span>
              {t('entryMethod.newsletter.submit')}
              <span className="sr-only">: {entry.title}</span>
            </span>
          </>
        )}
      </button>
    </form>
  );
};

export default ConsentForm;
