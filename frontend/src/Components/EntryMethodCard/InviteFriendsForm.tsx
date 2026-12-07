import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faCircleCheck, faCircleExclamation, faCircleInfo, faCircleXmark, faClock, faFlagCheckered, faPaperPlane, faPlus,
  faTriangleExclamation, faUserCheck, faUsers, faXmark, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Button, Input, Spinner, cn } from '../ui';
import { parseUtcDate } from '../../Services/apiHelpers';
import { formatInstant } from '../../Services/calendarLinks';
import type { MyInviteInfo } from '../../Services/publicService';
import type { EmailInviteOutcome, EmailInviteResultItem, EntryMethodData } from '../../types/campaignEntry';
import { messageClasses, submitButtonClasses } from './cardStyles';

/** E-mails per send (server rule: 1 to 5). */
export const MAX_INVITES_PER_SEND = 5;

/** Invites shown in "Convites enviados" before "E mais {n}" (§34.3). */
const VISIBLE_INVITES = 5;

/** Same check as the server (`EmailInviteService`): something@something.tld, no spaces. */
const EMAIL_FORMAT = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

/** Statuses that go back to the fields to be fixed or retried (§34.3); the others leave the form. */
const RETURNING_STATUSES: ReadonlySet<string> = new Set(['INVALID_EMAIL', 'SEND_FAILED']);

/** Icon of each status in "Resultado do envio" (§36.2); the color is only on the icon. */
const STATUS_ICONS: Readonly<Record<string, { icon: IconDefinition; className: string }>> = {
  sent: { icon: faCircleCheck, className: 'text-success' },
  INVALID_EMAIL: { icon: faCircleXmark, className: 'text-danger' },
  SELF: { icon: faCircleXmark, className: 'text-danger' },
  DUPLICATE: { icon: faCircleXmark, className: 'text-danger' },
  ALREADY_INVITED: { icon: faCircleInfo, className: 'text-muted-foreground' },
  ALREADY_REGISTERED: { icon: faUserCheck, className: 'text-success' },
  LIMIT_REACHED: { icon: faFlagCheckered, className: 'text-muted-foreground' },
  SEND_FAILED: { icon: faTriangleExclamation, className: 'text-warning' },
};

interface InviteRow {
  /** Stable key/id suffix (survives removals) */
  key: number;
  value: string;
  /** Status of the field error (`INVALID_EMAIL`, `SELF`, `DUPLICATE`, `SEND_FAILED`) */
  error: string | null;
}

/**
 * Local check before calling the API (§34.3): format, own e-mail and repeated in the list. Empty
 * fields are ignored. Returns the status of each row (null = ok/empty).
 */
export const validateInviteEmails = (
  values: readonly string[],
  ownEmail: string | null | undefined,
): Array<string | null> => {
  const own = (ownEmail ?? '').trim().toLowerCase();
  const seen = new Set<string>();
  return values.map((raw) => {
    const value = raw.trim();
    if (!value) return null;
    const normalized = value.toLowerCase();
    if (!EMAIL_FORMAT.test(value) || value.length > 254) return 'INVALID_EMAIL';
    if (own && normalized === own) return 'SELF';
    if (seen.has(normalized)) return 'DUPLICATE';
    seen.add(normalized);
    return null;
  });
};

export interface InviteListProps {
  invites: readonly MyInviteInfo[];
  timezone?: string | null;
  idPrefix: string;
}

/** "Convites enviados ({n})": masked e-mails with "Inscreveu-se" or "Convidado em {d/M}" (§34.3). */
export const InviteList = ({ invites, timezone = null, idPrefix }: InviteListProps) => {
  const { t, i18n } = useTranslation();
  if (invites.length === 0) return null;
  const visible = invites.slice(0, VISIBLE_INVITES);
  const more = invites.length - visible.length;
  const titleId = `${idPrefix}-sent-title`;
  return (
    <section aria-labelledby={titleId} className="flex flex-col gap-2">
      <h4 id={titleId} className="font-sans text-sm font-semibold text-foreground">
        {t('entryMethod.emailInvite.sentListTitle', { count: invites.length })}
      </h4>
      <ul className="divide-y divide-border rounded-md border border-border bg-surface">
        {visible.map((invite, index) => {
          const instant = parseUtcDate(invite.createdAt);
          const date = Number.isNaN(instant)
            ? ''
            : formatInstant(instant, timezone, i18n.language, { day: 'numeric', month: 'numeric' });
          return (
            <li key={`${invite.maskedEmail}-${index}`} className="flex min-h-11 flex-wrap items-center justify-between gap-2 px-3 py-2">
              <span className="min-w-0 break-all font-mono text-sm text-foreground">{invite.maskedEmail}</span>
              {invite.registered ? (
                <span className="inline-flex items-center gap-1.5 rounded-full bg-success-subtle px-2.5 py-1 text-xs font-semibold text-foreground">
                  <FontAwesomeIcon icon={faUserCheck} className="text-success" aria-hidden="true" />
                  {t('entryMethod.emailInvite.registered')}
                </span>
              ) : (
                <span className="inline-flex items-center gap-1.5 rounded-full bg-muted px-2.5 py-1 text-xs font-semibold text-foreground">
                  <FontAwesomeIcon icon={faClock} className="text-muted-foreground" aria-hidden="true" />
                  {date ? t('entryMethod.emailInvite.invitedOn', { date }) : t('entryMethod.emailInvite.invited')}
                </span>
              )}
            </li>
          );
        })}
      </ul>
      {more > 0 && <p className="text-sm text-muted-foreground">{t('entryMethod.emailInvite.more', { count: more })}</p>}
    </section>
  );
};

export interface InviteCounterProps {
  count: number;
  limit: number;
}

/** "{n} de {limite} convites" + bar (the text already says it: the bar is decorative). */
export const InviteCounter = ({ count, limit }: InviteCounterProps) => {
  const { t } = useTranslation();
  const progress = limit > 0 ? Math.min(100, Math.max(0, (count / limit) * 100)) : 0;
  return (
    <div className="flex flex-col gap-1.5">
      <p className="flex items-center gap-2 text-sm font-semibold text-foreground">
        <FontAwesomeIcon icon={faUsers} aria-hidden="true" />
        <span className="tabular-nums">{t('entryMethod.emailInvite.count', { count, limit })}</span>
      </p>
      <div aria-hidden="true" className="h-1.5 w-full overflow-hidden rounded-full bg-muted">
        <div className="h-full rounded-full bg-primary" style={{ width: `${progress}%` }} />
      </div>
    </div>
  );
};

export interface InviteFriendsFormProps {
  entry: EntryMethodData;
  /** Builder preview: one empty field, "0 de {limite}", inert, no list (§34.5). */
  preview: boolean;
  /** Invites that earned points (rows of the task) */
  sentCount: number;
  /** "Convites que pontuam" (`referralLimit`, empty = 20) */
  limit: number;
  /** The limit was reached: no form, the list stays (`inviteCapped`). */
  capped: boolean;
  /** Total points earned with the task (capped text). */
  pointsEarned: number;
  /** `myInvites` (masked) */
  invites: readonly MyInviteInfo[];
  /** Participant e-mail, when known (local `SELF` check only) */
  ownEmail?: string | null;
  timezone?: string | null;
  /** `POST invite-friends` with the non-empty e-mails, as typed (trimmed). */
  onInvite?: (emails: string[]) => Promise<EmailInviteOutcome>;
}

let rowKeyCounter = 0;
const newRow = (value = ''): InviteRow => {
  rowKeyCounter += 1;
  return { key: rowKeyCounter, value, error: null };
};

/**
 * "Convidar amigos por e-mail" card body (type 51, components.md §34.3): up to 5 fields (never more
 * than the invites left), result per e-mail as text, the "Convites enviados" list, points and limit.
 * Only `INVALID_EMAIL` and `SEND_FAILED` go back to the fields; the focus goes to "Resultado do envio".
 */
const InviteFriendsForm = ({
  entry, preview, sentCount, limit, capped, pointsEarned, invites, ownEmail = null, timezone = null, onInvite,
}: InviteFriendsFormProps) => {
  const { t } = useTranslation();
  const base = `em-${entry.entryMethodId}`;
  const msgId = `${base}-msg`;
  const hintId = `${base}-inv-hint`;
  const resultTitleId = `${base}-inv-result`;
  const remaining = Math.max(0, limit - sentCount);
  const maxRows = Math.min(MAX_INVITES_PER_SEND, remaining);

  const [rows, setRows] = useState<InviteRow[]>(() => [newRow()]);
  const [sending, setSending] = useState(false);
  const [message, setMessage] = useState<string | null>(null);
  const [notice, setNotice] = useState('');
  const [result, setResult] = useState<{ items: EmailInviteResultItem[]; earned: number; noneSent: boolean } | null>(null);
  const inputRefs = useRef(new Map<number, HTMLInputElement>());
  const resultTitleRef = useRef<HTMLHeadingElement>(null);
  /** Field (row key) or the result title to focus after the next render. */
  const focusRef = useRef<number | 'result' | null>(null);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  useEffect(() => {
    const target = focusRef.current;
    if (target === null) return;
    focusRef.current = null;
    if (target === 'result') resultTitleRef.current?.focus();
    else inputRefs.current.get(target)?.focus();
  });

  // Fewer invites left than fields (after a send): the extra empty fields go away.
  useEffect(() => {
    if (maxRows <= 0) return;
    setRows((prev) => (prev.length > maxRows ? prev.slice(0, maxRows) : prev));
  }, [maxRows]);

  /** Polite announcement (a repeated text is still announced). */
  const announce = (text: string) => setNotice((prev) => (prev === text ? `${text} ` : text));

  const addRow = () => {
    if (preview || sending || rows.length >= maxRows) return;
    const row = newRow();
    focusRef.current = row.key;
    setRows((prev) => [...prev, row]);
    announce(t('entryMethod.emailInvite.announceAdded', { n: rows.length + 1 }));
  };

  const removeRow = (index: number) => {
    if (preview || sending || rows.length <= 1) return;
    const next = rows.filter((_, i) => i !== index);
    // Focus: the following field, or the previous one when the last was removed.
    focusRef.current = (next[index] ?? next[index - 1]).key;
    setRows(next);
    announce(t('entryMethod.emailInvite.announceRemoved'));
  };

  const updateRow = (key: number, value: string) => {
    setRows((prev) => prev.map((row) => (row.key === key ? { ...row, value, error: null } : row)));
  };

  const submit = async () => {
    if (preview || sending || !onInvite) return;
    setMessage(null);
    const statuses = validateInviteEmails(rows.map((row) => row.value), ownEmail);
    const checked = rows.map((row, i) => ({ ...row, error: statuses[i] }));
    const firstInvalid = checked.find((row) => row.error);
    if (firstInvalid) {
      setRows(checked);
      focusRef.current = firstInvalid.key;
      return;
    }
    const emails = checked.map((row) => row.value.trim()).filter(Boolean);
    if (emails.length === 0) {
      setRows(checked);
      setMessage(t('entryMethod.emailInvite.empty'));
      focusRef.current = checked[0].key;
      return;
    }

    setSending(true);
    let outcome: EmailInviteOutcome;
    try {
      outcome = await onInvite(emails);
    } catch {
      outcome = { ok: false, network: true, results: [], entriesEarned: 0 };
    }
    if (!mountedRef.current) return;
    setSending(false);

    if (outcome.results.length === 0) {
      // Refusal of the completion rules, network or rate limit: the fields stay as typed.
      if (outcome.rateLimited) setMessage(t('entryMethod.errors.rateLimited'));
      else if (outcome.network || outcome.invalidRequest || !outcome.code) setMessage(t('entryMethod.errors.network'));
      else setMessage(t(`entryMethod.errors.${outcome.code}`, { count: 0, defaultValue: t('entryMethod.errors.unknown') }));
      return;
    }

    const items = outcome.results;
    const back = items.filter((item) => RETURNING_STATUSES.has(item.status));
    const nextRows = back.length > 0
      ? back.map((item) => ({ ...newRow(item.email), error: item.status }))
      : [newRow()];
    setRows(nextRows);
    const noneSent = !items.some((item) => item.status === 'sent');
    setResult({ items, earned: outcome.entriesEarned, noneSent });
    focusRef.current = 'result';
    const summary = summaryText(items, outcome.entriesEarned, noneSent);
    // `assertive` when nothing was sent ({id}-msg), `polite` otherwise.
    if (noneSent) setMessage(summary);
    else announce(summary);
  };

  const summaryText = (items: readonly EmailInviteResultItem[], earned: number, noneSent: boolean): string => {
    if (noneSent) return t('entryMethod.errors.NO_INVITE_SENT');
    const sent = items.filter((item) => item.status === 'sent').length;
    const failed = items.length - sent;
    const first = t('entryMethod.emailInvite.summarySent', { count: sent, points: earned });
    return failed > 0 ? `${first} ${t('entryMethod.emailInvite.summaryFailed', { count: failed })}` : first;
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submit();
  };

  const resultBlock = result && (
    <section aria-labelledby={resultTitleId} className="flex flex-col gap-2 rounded-md bg-surface-2 p-3">
      <h4 id={resultTitleId} ref={resultTitleRef} tabIndex={-1} className="font-sans text-sm font-semibold text-foreground focus:outline-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-ring">
        {t('entryMethod.emailInvite.resultTitle')}
      </h4>
      <p className="text-sm text-foreground">{summaryText(result.items, result.earned, result.noneSent)}</p>
      <ul className="flex flex-col gap-1.5">
        {result.items.map((item, index) => {
          const look = STATUS_ICONS[item.status] ?? STATUS_ICONS.SEND_FAILED;
          return (
            <li key={`${item.email}-${index}`} className="flex items-start gap-2 text-sm text-foreground">
              <FontAwesomeIcon icon={look.icon} className={cn('mt-0.5', look.className)} aria-hidden="true" />
              <span className="min-w-0">
                <span className="break-all font-semibold">{item.email}</span>{' '}
                <span>
                  {t(`entryMethod.emailInvite.status.${item.status}`, {
                    count: entry.points,
                    defaultValue: t('entryMethod.emailInvite.status.SEND_FAILED'),
                  })}
                </span>
              </span>
            </li>
          );
        })}
      </ul>
    </section>
  );

  const list = !preview && <InviteList invites={invites} timezone={timezone} idPrefix={base} />;

  if (capped || maxRows <= 0) {
    return (
      <div className="flex flex-col gap-3">
        <span className="inline-flex items-center gap-1.5 self-start whitespace-nowrap rounded-full bg-surface px-2.5 py-1 text-xs font-semibold text-success">
          <FontAwesomeIcon icon={faFlagCheckered} aria-hidden="true" />
          {t('entryMethod.emailInvite.capped')}
        </span>
        <InviteCounter count={Math.min(sentCount, limit)} limit={limit} />
        <p className="text-sm text-foreground">{t('entryMethod.emailInvite.cappedText', { count: pointsEarned })}</p>
        {resultBlock}
        {list}
        <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
      </div>
    );
  }

  const shownRows = preview ? rows.slice(0, 1) : rows;

  return (
    <div className="flex flex-col gap-3">
      <p className="text-sm text-foreground">
        {t('entryMethod.emailInvite.intro', { count: entry.points, limit })}
      </p>
      <InviteCounter count={sentCount} limit={limit} />

      <form
        noValidate
        onSubmit={handleSubmit}
        aria-label={t('entryMethod.emailInvite.formLabel', { title: entry.title })}
        aria-busy={sending || undefined}
        className="flex flex-col gap-3"
      >
        <fieldset className="flex min-w-0 flex-col gap-2">
          <legend className="mb-1 text-sm font-semibold text-foreground">{t('entryMethod.emailInvite.legend')}</legend>
          <ol className="flex flex-col gap-3">
            {shownRows.map((row, index) => {
              const fieldId = `${base}-inv-${row.key}`;
              const n = index + 1;
              return (
                <li key={row.key}>
                  <Input
                    ref={(element) => {
                      if (element) inputRefs.current.set(row.key, element);
                      else inputRefs.current.delete(row.key);
                    }}
                    id={fieldId}
                    type="email"
                    inputMode="email"
                    autoComplete="off"
                    autoCapitalize="none"
                    spellCheck={false}
                    readOnly={sending}
                    disabled={preview}
                    label={t('entryMethod.emailInvite.fieldLabel', { n })}
                    placeholder={t('entryMethod.emailInvite.placeholder')}
                    value={row.value}
                    error={row.error ? t(`entryMethod.emailInvite.fieldError.${row.error}`) : undefined}
                    aria-describedby={hintId}
                    wrapperClassName="min-w-0"
                    onChange={(event) => updateRow(row.key, event.target.value)}
                    // "Remover" joined to its field (hidden while there is only one field).
                    rightAddon={shownRows.length > 1 ? (
                      <Button
                        variant="outline"
                        size="icon"
                        aria-label={t('entryMethod.emailInvite.remove', { n })}
                        onClick={() => removeRow(index)}
                      >
                        <FontAwesomeIcon icon={faXmark} aria-hidden="true" />
                      </Button>
                    ) : undefined}
                  />
                </li>
              );
            })}
          </ol>
        </fieldset>

        {!preview && rows.length < maxRows && (
          <Button
            variant="outline"
            className="min-h-12 self-start"
            leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
            onClick={addRow}
            aria-disabled={sending || undefined}
          >
            {t('entryMethod.emailInvite.add')}
          </Button>
        )}

        <p id={hintId} className="text-sm text-muted-foreground">
          {t('entryMethod.emailInvite.hint', { count: remaining, max: maxRows })}
        </p>
        <p className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground">
          <FontAwesomeIcon icon={faCircleInfo} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
          <span>{t('entryMethod.emailInvite.note')}</span>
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
              {t('entryMethod.emailInvite.sending')}
            </>
          ) : (
            <>
              <FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />
              <span>
                {t('entryMethod.emailInvite.submit')}
                <span className="sr-only">: {entry.title}</span>
              </span>
            </>
          )}
        </button>
      </form>

      {resultBlock}
      {list}
      <p className="sr-only" aria-live="polite" aria-atomic="true">{notice}</p>
    </div>
  );
};

export default InviteFriendsForm;
