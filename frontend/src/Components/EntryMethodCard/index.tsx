import { useEffect, useRef, useState, type MouseEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowRight, faArrowUpRightFromSquare, faAsterisk, faCircleCheck, faClock, faFlagCheckered, faListCheck,
  faLock, faRotate, faUserPlus, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { Badge, Spinner, cn, focusRing } from '../ui';
import { DEFAULT_ENTRY_ACTION_ICON, getEntryAction } from '../../Services/entryActionCatalog';
import type { EntryMethodStateName } from '../../Services/entryMethodState';
import type { EntryMethodData } from '../../types/campaignEntry';

export type { EntryMethodData } from '../../types/campaignEntry';

export type EntryMethodCardMode = 'live' | 'preview';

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
  /** Credits the action; called after the target URL was opened in the click itself. */
  onComplete?: (entryMethodId: number) => void | Promise<void>;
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

/** Participant's entry action card (docs/design/entry-methods.md §3). */
const EntryMethodCard = ({
  entry, state, pointsToUnlock = 0, joined, mode, loading = false, onComplete, onJoinFirst,
}: EntryMethodCardProps) => {
  const { t } = useTranslation();
  const action = getEntryAction(entry.entryType);
  const icon = action?.icon ?? DEFAULT_ENTRY_ACTION_ICON;
  const actionLabel = action ? t(`entryActions.${action.key}.name`) : t('entryMethod.state.defaultAction');
  const titleId = `em-${entry.entryMethodId}-title`;
  const statusId = `em-${entry.entryMethodId}-status`;
  const isDone = state === 'done' || state === 'doneToday';
  const isAvailable = state === 'available';
  const needsJoin = isAvailable && !joined;
  const isMandatoryStart = isAvailable && joined && entry.mandatory;
  const opensTab = isAvailable && joined && !!entry.url;

  // "+N pontos" pops when the card turns done (not when it is first rendered done).
  const previousState = useRef(state);
  const [popped, setPopped] = useState(false);
  useEffect(() => {
    const wasDone = previousState.current === 'done' || previousState.current === 'doneToday';
    if (isDone && !wasDone) setPopped(true);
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
        if (needsJoin) {
          return {
            // Same look as available, without the new-tab icon (the click does not open the URL).
            tone: 'active', icon: faUserPlus, iconSide: 'none', labelKey: null,
            support: { icon: faUserPlus, text: t('entryMethod.joinFirst'), className: 'text-muted-foreground' },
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
  const label = loading ? t('entryMethod.state.registering') : view.labelKey ? t(view.labelKey) : actionLabel;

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

  const unlockAt = Math.max(0, entry.unlockAfterPoints || 0);
  const progress = state === 'locked' && unlockAt > 0
    ? Math.min(100, Math.max(0, ((unlockAt - pointsToUnlock) / unlockAt) * 100))
    : 0;

  const buttonIcon = loading
    ? <Spinner size="sm" decorative />
    : <FontAwesomeIcon icon={view.icon} aria-hidden="true" />;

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
          className={cn('grid size-11 shrink-0 place-items-center rounded-md text-xl', isDone ? 'bg-surface text-success' : 'bg-surface-2 text-accent')}
        >
          <FontAwesomeIcon icon={icon} />
        </span>
        <div className="flex min-w-0 flex-1 flex-col gap-1.5">
          <h3 id={titleId} className="break-words font-sans text-base font-semibold">{entry.title}</h3>
          {entry.description && entry.description !== entry.title && (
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

      <button
        type="button"
        // Preview: inert through its container (`inert`), so it keeps the live look.
        aria-disabled={mode === 'live' && !interactive ? true : undefined}
        aria-busy={loading || undefined}
        aria-describedby={view.support ? statusId : undefined}
        onClick={handleClick}
        className={cn(
          'inline-flex min-h-12 w-full items-center justify-center gap-2 rounded-md px-4 text-base font-semibold',
          'transition-colors duration-150 aria-disabled:shadow-none',
          focusRing,
          BUTTON_TONES[view.tone],
          loading && 'cursor-progress',
        )}
      >
        {(view.iconSide === 'left' || loading) && buttonIcon}
        <span>
          {label}
          {isAvailable && !loading && (
            <span className="sr-only">
              {': '}
              {t('entryMethod.state.actionDetails', { title: entry.title, count: entry.points })}
              {opensTab && ` ${t('shared.opensNewTab')}`}
            </span>
          )}
        </span>
        {view.iconSide === 'right' && !loading && buttonIcon}
      </button>

      {view.support && (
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
