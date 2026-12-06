import { useEffect, useRef, useState, type MouseEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowRight, faArrowUpRightFromSquare, faAsterisk, faCalendarPlus, faCheck, faChevronDown, faCircleCheck,
  faClock, faFileArrowDown, faFlagCheckered, faKey, faLink, faListCheck, faLock, faRotate, faUserPlus,
  type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { faGoogle } from '@fortawesome/free-brands-svg-icons';
import { Badge, DropdownMenu, Spinner, cn, focusRing } from '../ui';
import { DEFAULT_ENTRY_ACTION_ICON, entryActionTileStyle, getEntryAction } from '../../Services/entryActionCatalog';
import type { EntryMethodStateName } from '../../Services/entryMethodState';
import {
  downloadIcs, formatInstant, googleCalendarUrl, resolveCalendarEvent, type CalendarEvent,
} from '../../Services/calendarLinks';
import type { EntryCompletionOutcome, EntryMethodData } from '../../types/campaignEntry';
import AnswerForm, { type AnswerKind } from './AnswerForm';

export type { EntryMethodData } from '../../types/campaignEntry';

export type EntryMethodCardMode = 'live' | 'preview';

/** Campaign data used by the "Adicionar à agenda" card (default event and the link in it). */
export interface EntryMethodCardCampaign {
  title: string;
  /** UTC `timestamp without time zone` */
  endTime: string | null;
  timezone: string | null;
  /** Public page of the campaign (goes in the event description) */
  url: string | null;
}

export interface EntryMethodCardProps {
  entry: EntryMethodData;
  /** State computed by `getEntryMethodState` (data-model §6). */
  state: EntryMethodStateName;
  /** Points still missing to unlock (`state === 'locked'`). */
  pointsToUnlock?: number;
  /** Participant registered: false shows the "join first" hint instead of completing. */
  joined: boolean;
  /** `preview`: same look, inert (no window.open, no calls). */
  mode: EntryMethodCardMode;
  /** Credit request running (after the tab was opened). */
  loading?: boolean;
  /** Campaign of the page ("Adicionar à agenda": title, end and timezone). */
  campaign?: EntryMethodCardCampaign;
  /** Answer kept by the server for this task (recap of a done question/code/wallet card). */
  completionValue?: string | null;
  /**
   * Credits the action; called after the target URL was opened in the click itself. The answer
   * actions pass `entryValue` (as typed) and read the outcome to show the inline error.
   */
  onComplete?: (entryMethodId: number, entryValue?: string | null) => void | Promise<void | EntryCompletionOutcome>;
  /** Visitor not registered clicked the action: scroll/focus the registration form. */
  onJoinFirst?: () => void;
}

type Tone = 'active' | 'done' | 'blocked';

interface StateView {
  tone: Tone;
  icon: IconDefinition;
  /** Icon before (left) or after (right) the label. */
  iconSide: 'left' | 'right' | 'none';
  labelKey: string | null;
  support: { icon: IconDefinition; text: string; className: string } | null;
}

const BUTTON_TONES: Record<Tone, string> = {
  active: 'bg-accent text-accent-foreground shadow-pop-sm hover:bg-accent-hover cursor-pointer motion-safe:active:translate-y-px',
  done: 'bg-surface text-success border border-success/40 cursor-default',
  // No opacity: it would drop the text contrast (components.md §21).
  blocked: 'bg-surface-2 text-muted-foreground border border-border cursor-default',
};

const buttonBase = cn(
  'inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-md px-4 text-base font-semibold',
  'whitespace-normal text-balance text-center transition-colors duration-150 aria-disabled:shadow-none',
  focusRing,
);

/**
 * CTAs that do not name the platform: the accessible name adds it in parentheses
 * (docs/design/entry-methods.md §9.3, item 3).
 */
const CTA_WITHOUT_PLATFORM: ReadonlySet<string> = new Set([
  'youtube', 'reddit', 'etsy', 'ebay', 'eventbrite', 'rss', 'podcast', 'crowdfunding', 'blogComment',
  'downloadApp', 'leaveReview',
]);

const ANSWER_KINDS: ReadonlySet<string> = new Set<AnswerKind>(['question', 'secretCode', 'wallet']);

/** Host of a link without `www.` ("Abre {host} em nova aba"). */
const hostOf = (url: string | null): string | null => {
  if (!url) return null;
  try {
    return new URL(url).hostname.replace(/^www\./, '');
  } catch {
    return null;
  }
};

/** Participant's entry action card (docs/design/entry-methods.md §3 and §9.3, components.md §27). */
const EntryMethodCard = ({
  entry, state, pointsToUnlock = 0, joined, mode, loading = false, campaign, completionValue = null, onComplete, onJoinFirst,
}: EntryMethodCardProps) => {
  const { t, i18n } = useTranslation();
  const action = getEntryAction(entry.entryType);
  const kind = action?.kind ?? null;
  const icon = action?.icon ?? DEFAULT_ENTRY_ACTION_ICON;
  const actionLabel = action ? t(`entryActions.${action.key}.name`) : t('entryMethod.state.defaultAction');
  // The button says what it does ("Seguir no Instagram"); unknown/unavailable types keep the name.
  const ctaLabel = action?.ctaKey ? t(action.ctaKey) : actionLabel;
  const titleId = `em-${entry.entryMethodId}-title`;
  const statusId = `em-${entry.entryMethodId}-status`;
  const isPreview = mode === 'preview';
  const isDone = state === 'done' || state === 'doneToday';
  const isAvailable = state === 'available';
  const needsJoin = isAvailable && !joined;
  const isMandatoryStart = isAvailable && joined && entry.mandatory;
  const answerKind = kind && ANSWER_KINDS.has(kind) ? (kind as AnswerKind) : null;
  // The preview shows the form/event body "as if registered" (components.md §27.8), so the organizer
  // sees the question, the hint and the event; the link cards keep the "join first" look.
  const previewAsJoined = isPreview && (answerKind !== null || kind === 'calendar');
  // The form keeps its own "Enviando…" state (and its messages) while the page credits it.
  const showsBody = isAvailable && (joined || previewAsJoined) && (!loading || answerKind !== null);
  const showsForm = showsBody && answerKind !== null;
  const showsCalendar = showsBody && kind === 'calendar';
  const opensTab = isAvailable && joined && !!entry.url && kind !== 'calendar';
  const host = kind === 'custom' ? hostOf(entry.url) : null;

  const buttonRef = useRef<HTMLButtonElement>(null);
  /** Focus goes to the "Concluída" button once the card turns done after a form/menu choice. */
  const focusDoneRef = useRef(false);

  // "+N pontos" pops when the card turns done (not when it is first rendered done).
  const previousState = useRef(state);
  const [popped, setPopped] = useState(false);
  useEffect(() => {
    const wasDone = previousState.current === 'done' || previousState.current === 'doneToday';
    if (isDone && !wasDone) setPopped(true);
    if (isDone && focusDoneRef.current) {
      focusDoneRef.current = false;
      buttonRef.current?.focus();
    }
    previousState.current = state;
  }, [state, isDone]);

  const view = ((): StateView => {
    switch (state) {
      case 'done':
        return { tone: 'done', icon: faCircleCheck, iconSide: 'left', labelKey: 'entryMethod.state.done', support: null };
      case 'doneToday':
        return {
          tone: 'done', icon: faCircleCheck, iconSide: 'left', labelKey: 'entryMethod.state.doneToday',
          support: { icon: faClock, text: t('entryMethod.state.doneTodayHint'), className: 'text-muted-foreground' },
        };
      case 'locked':
        return {
          tone: 'blocked', icon: faLock, iconSide: 'left', labelKey: null,
          support: { icon: faLock, text: t('entryMethod.state.locked', { count: pointsToUnlock }), className: 'font-semibold text-foreground' },
        };
      case 'waitingMandatory':
        return {
          tone: 'blocked', icon: faLock, iconSide: 'left', labelKey: null,
          support: { icon: faListCheck, text: t('entryMethod.state.waitingMandatory'), className: 'text-muted-foreground' },
        };
      case 'closed':
        return {
          tone: 'blocked', icon: faFlagCheckered, iconSide: 'left', labelKey: null,
          support: { icon: faFlagCheckered, text: t('entryMethod.state.closed'), className: 'text-muted-foreground' },
        };
      default:
        if (needsJoin && !previewAsJoined) {
          return {
            // Same look as available, without the new-tab icon (the click does not open the URL).
            tone: 'active', icon: faUserPlus, iconSide: 'none', labelKey: null,
            support: { icon: faUserPlus, text: t('entryMethod.joinFirst'), className: 'text-muted-foreground' },
          };
        }
        if (kind === 'custom') {
          return {
            tone: 'active', icon: faCheck, iconSide: 'left', labelKey: null,
            support: host
              ? { icon: faLink, text: t('entryMethod.custom.opensHost', { host }), className: 'text-muted-foreground' }
              : null,
          };
        }
        return {
          tone: 'active', icon: faArrowUpRightFromSquare, iconSide: 'right', labelKey: null,
          support: isMandatoryStart
            ? { icon: faArrowRight, text: t('entryMethod.state.startHere'), className: 'font-semibold text-foreground' }
            : null,
        };
    }
  })();

  const interactive = mode === 'live' && isAvailable && !loading;
  const label = loading ? t('entryMethod.state.registering') : view.labelKey ? t(view.labelKey) : ctaLabel;
  const platformSuffix = kind === 'link' && action && CTA_WITHOUT_PLATFORM.has(action.key) ? ` (${actionLabel})` : '';

  const handleClick = (event: MouseEvent<HTMLButtonElement>) => {
    if (!interactive) {
      event.preventDefault();
      return;
    }
    if (!joined) {
      onJoinFirst?.();
      return;
    }
    // Opened synchronously in the click gesture (before any await), or it is blocked as a pop-up.
    if (entry.url) window.open(entry.url, '_blank', 'noopener');
    void onComplete?.(entry.entryMethodId);
  };

  /**
   * Answer form submit: the focus goes to "Concluída" when the card turns done, so the flag is set
   * before the request (the card may re-render before the promise resolves) and cleared on refusal.
   */
  const submitAnswer = async (value: string): Promise<void | EntryCompletionOutcome> => {
    focusDoneRef.current = true;
    try {
      const outcome = (await onComplete?.(entry.entryMethodId, value)) as EntryCompletionOutcome | undefined;
      if (outcome && !outcome.ok) focusDoneRef.current = false;
      return outcome;
    } catch (error) {
      focusDoneRef.current = false;
      throw error;
    }
  };

  // --- "Adicionar à agenda" (type 49) ---
  const calendarEvent = kind === 'calendar'
    ? resolveCalendarEvent(entry, { title: campaign?.title ?? entry.title, endTime: campaign?.endTime ?? null })
    : null;
  const timezone = campaign?.timezone ?? null;

  const toCalendarEvent = (): CalendarEvent | null => (calendarEvent ? {
    title: calendarEvent.title,
    start: calendarEvent.start,
    end: calendarEvent.end,
    description: entry.instructions ?? null,
    url: campaign?.url ?? null,
    uid: `campaign-entry-${entry.entryMethodId}`,
  } : null);

  const chooseCalendar = (option: 'ics' | 'google') => {
    if (!interactive) return;
    const event = toCalendarEvent();
    if (event) {
      if (option === 'google') {
        // In the gesture itself, before any await (pop-up blockers).
        window.open(googleCalendarUrl(event), '_blank', 'noopener');
      } else {
        try {
          downloadIcs(event);
        } catch {
          /* the download is best effort; the points are still credited (honor system) */
        }
      }
    }
    focusDoneRef.current = true;
    void onComplete?.(entry.entryMethodId);
  };

  const unlockAt = Math.max(0, entry.unlockAfterPoints || 0);
  const progress = state === 'locked' && unlockAt > 0
    ? Math.min(100, Math.max(0, ((unlockAt - pointsToUnlock) / unlockAt) * 100))
    : 0;

  const buttonIcon = loading
    ? <Spinner size="sm" decorative />
    : <FontAwesomeIcon icon={view.icon} aria-hidden="true" />;

  const tileStyle = !isDone && action?.available ? entryActionTileStyle(action) : undefined;
  // Text shown under the title: the organizer's instruction of a link task (the other kinds show
  // their own fields in the body).
  const showDescription = (kind === 'link' || kind === null)
    && !!entry.description && entry.description !== entry.title;

  const recap = (() => {
    if (!isDone || !answerKind || !completionValue) return null;
    if (answerKind === 'question') {
      return (
        <p className="break-words text-sm text-foreground">
          <span className="font-semibold">{t('entryMethod.answer.sentAnswerLabel')}</span> {completionValue}
        </p>
      );
    }
    if (answerKind === 'secretCode') {
      return (
        <p className="flex items-center gap-2 text-sm text-foreground">
          <FontAwesomeIcon icon={faKey} className="text-success" aria-hidden="true" />
          {t('entryMethod.answer.codeAccepted')}
        </p>
      );
    }
    return (
      <p className="text-sm text-foreground">
        <span className="font-semibold">{t('entryMethod.answer.walletSavedLabel')}</span>{' '}
        <span className="break-all font-mono">{completionValue}</span>
      </p>
    );
  })();

  const eventBlock = calendarEvent && (
    <div className="flex items-center gap-3 rounded-md bg-surface-2 p-3">
      <span aria-hidden="true" className="flex w-12 shrink-0 flex-col items-center rounded-md bg-surface py-1 shadow-sm">
        <span className="text-xs font-semibold uppercase text-muted-foreground">
          {formatInstant(calendarEvent.start, timezone, i18n.language, { month: 'short' }).replace('.', '')}
        </span>
        <span className="font-display text-xl font-bold leading-none tabular-nums text-foreground">
          {formatInstant(calendarEvent.start, timezone, i18n.language, { day: 'numeric' })}
        </span>
      </span>
      <div className="min-w-0">
        <p className="break-words font-semibold text-foreground">{calendarEvent.title}</p>
        <p className="text-sm text-muted-foreground">
          <time dateTime={calendarEvent.start.toISOString()}>
            {formatInstant(calendarEvent.start, timezone, i18n.language, {
              weekday: 'short', day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit',
            })}
          </time>
          {calendarEvent.hasEnd && (
            <>
              {'–'}
              <time dateTime={calendarEvent.end.toISOString()}>
                {formatInstant(calendarEvent.end, timezone, i18n.language, { hour: '2-digit', minute: '2-digit' })}
              </time>
            </>
          )}
        </p>
      </div>
    </div>
  );

  const calendarTrigger = (
    <button
      type="button"
      aria-haspopup="menu"
      className={cn(buttonBase, BUTTON_TONES.active)}
    >
      <FontAwesomeIcon icon={faCalendarPlus} aria-hidden="true" />
      <span>
        {ctaLabel}
        <span className="sr-only">
          {': '}
          {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
        </span>
      </span>
      <FontAwesomeIcon icon={faChevronDown} className="text-sm" aria-hidden="true" />
    </button>
  );

  const calendarItem = (title: string, hint: string) => (
    <span className="flex min-h-12 flex-col justify-center py-1">
      <span className="font-semibold">{title}</span>
      <span className="text-xs text-muted-foreground">{hint}</span>
    </span>
  );

  return (
    <article
      aria-labelledby={titleId}
      className={cn(
        'flex flex-col gap-3 rounded-lg p-4 shadow-sm',
        isDone ? 'border border-success/30 bg-success-subtle' : 'bg-surface',
        !isDone && (isMandatoryStart ? 'border-2 border-primary' : 'border border-border'),
      )}
    >
      <div className="flex items-start gap-3">
        <span
          aria-hidden="true"
          className={cn(
            'grid size-11 shrink-0 place-items-center rounded-md text-xl',
            isDone ? 'bg-surface text-success' : tileStyle ? 'ring-1 ring-inset ring-foreground/10' : 'bg-surface-2 text-accent',
          )}
          style={tileStyle}
        >
          <FontAwesomeIcon icon={isDone ? faCircleCheck : icon} />
        </span>
        <div className="flex min-w-0 flex-1 flex-col gap-1.5">
          <h3 id={titleId} className="break-words font-sans text-base font-semibold">{entry.title}</h3>
          {showDescription && (
            <p className="break-words text-sm text-muted-foreground">{entry.description}</p>
          )}
          {(entry.mandatory || entry.daily) && (
            <div className="flex flex-wrap gap-1.5">
              {entry.mandatory && (
                // Solid fill: the organizer color is never used as text (tokens.md §8.3).
                <Badge variant="primarySolid" icon={<FontAwesomeIcon icon={faAsterisk} />}>
                  {t('entryMethod.state.mandatory')}
                </Badge>
              )}
              {entry.daily && (
                <Badge variant="info" icon={<FontAwesomeIcon icon={faRotate} />}>{t('entryMethod.state.daily')}</Badge>
              )}
            </div>
          )}
        </div>
        <Badge variant="points" className={cn('shrink-0', popped && 'motion-safe:animate-pop-in')}>
          {t('entryMethod.points', { count: entry.points })}
        </Badge>
      </div>

      {/* Action personalizada: the instruction stays visible until done (§27.6), as plain text. */}
      {kind === 'custom' && !isDone && entry.instructions?.trim() && (
        <div className="flex flex-col gap-1 rounded-md bg-surface-2 px-3 py-2.5">
          <p className="text-xs font-semibold uppercase tracking-wide text-muted-foreground">{t('entryMethod.custom.howTo')}</p>
          <p className="whitespace-pre-line break-words text-sm text-foreground">{entry.instructions}</p>
        </div>
      )}

      {showsForm && answerKind ? (
        <AnswerForm
          kind={answerKind}
          entry={entry}
          preview={isPreview}
          onSubmit={submitAnswer}
        />
      ) : showsCalendar ? (
        <>
          {eventBlock}
          {isPreview ? calendarTrigger : (
            <DropdownMenu
              // Non-modal: the public page around keeps no aria-hidden on focusable links (axe aria-hidden-focus).
              modal={false}
              align="start"
              className="w-(--radix-dropdown-menu-trigger-width)"
              trigger={calendarTrigger}
              items={[
                {
                  icon: <FontAwesomeIcon icon={faFileArrowDown} className="size-5 text-muted-foreground" />,
                  label: calendarItem(t('entryMethod.calendar.ics'), t('entryMethod.calendar.icsHint')),
                  onSelect: () => chooseCalendar('ics'),
                },
                {
                  icon: <FontAwesomeIcon icon={faGoogle} className="size-5 text-muted-foreground" />,
                  label: calendarItem(t('entryMethod.calendar.google'), t('entryMethod.calendar.googleHint')),
                  onSelect: () => chooseCalendar('google'),
                },
              ]}
            />
          )}
        </>
      ) : (
        <button
          ref={buttonRef}
          type="button"
          // Preview: inert through its container (`inert`), so it keeps the live look.
          aria-disabled={mode === 'live' && !interactive ? true : undefined}
          aria-busy={loading || undefined}
          aria-describedby={view.support ? statusId : undefined}
          onClick={handleClick}
          className={cn(buttonBase, BUTTON_TONES[view.tone], loading && 'cursor-progress')}
        >
          {(view.iconSide === 'left' || loading) && buttonIcon}
          <span>
            {label}
            {isAvailable && !loading && (
              <span className="sr-only">
                {platformSuffix}
                {': '}
                {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
                {opensTab && ` ${t('shared.opensNewTab')}`}
              </span>
            )}
          </span>
          {view.iconSide === 'right' && !loading && buttonIcon}
          {kind === 'custom' && isAvailable && joined && !loading && entry.url && (
            <FontAwesomeIcon icon={faArrowUpRightFromSquare} aria-hidden="true" />
          )}
        </button>
      )}

      {recap}

      {view.support && (!(showsForm || showsCalendar) || isMandatoryStart) && (
        <div id={statusId} className="flex flex-col gap-1">
          <p className={cn('flex items-center gap-2 text-sm', view.support.className)}>
            <FontAwesomeIcon icon={view.support.icon} aria-hidden="true" />
            <span>{view.support.text}</span>
          </p>
          {state === 'locked' && unlockAt > 0 && (
            <div aria-hidden="true" className="mt-1 h-1.5 w-full overflow-hidden rounded-full bg-muted">
              <div className="h-full rounded-full bg-primary" style={{ width: `${progress}%` }} />
            </div>
          )}
        </div>
      )}
    </article>
  );
};

export default EntryMethodCard;
