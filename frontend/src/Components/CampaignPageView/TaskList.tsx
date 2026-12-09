import { forwardRef, useImperativeHandle, useState, type MouseEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faChevronDown, faChevronUp, faCircleCheck, faListCheck } from '@fortawesome/free-solid-svg-icons';
import EntryMethodCard, {
  isCompactExpandable, type EntryMethodCardMode, type EntryMethodCardProps,
} from '../EntryMethodCard';
import type { EntryMethodData } from '../../types/campaignEntry';
import {
  DONE_STATES, type EntryMethodStateName, type EntryMethodStateResult,
} from '../../Services/entryMethodState';
import { cn, textLinkClasses } from '../ui';
import { scrollAndFocus } from './pageFocus';

/** Card props the page builds for each task (the list adds the compact density and the accordion). */
export type TaskCardProps = Omit<EntryMethodCardProps, 'density' | 'expanded' | 'onToggle' | 'onRequestOpen'>;

/** Imperative handle used by the mobile bar ("Próxima tarefa"). */
export interface TaskListHandle {
  openNext: () => void;
}

export interface TaskListProps {
  /** Prefixed element id (the preview lives inside the builder page). */
  id: (name: string) => string;
  /** Tasks in display order (already filtered by the page). */
  entries: readonly EntryMethodData[];
  entryStates: ReadonlyMap<number, EntryMethodStateResult>;
  registered: boolean;
  mode: EntryMethodCardMode;
  /** Campaign ended or paused: a registered participant's list stays behind "Ver tarefas (N)". */
  closed: boolean;
  /** Every task done: the whole list stays behind "Ver tarefas concluídas (N)". */
  allDone: boolean;
  completedCount: number;
  /** Solid panel over a background image (`BG_PANEL_CLASSES`). */
  className?: string;
  /** E-mail notice and "Comece pelas tarefas obrigatórias", between the header and the list. */
  notices?: ReactNode;
  /** "inscreva-se para liberar": moves to the first field of the registration form. */
  onJoinLink?: () => void;
  getCardProps: (entry: EntryMethodData) => TaskCardProps;
}

/** A visitor sees this many tasks before "Ver todas as N tarefas" (decision D7). */
export const VISITOR_TASK_LIMIT = 4;
/** From this many done (not daily) tasks they move to the closed "Concluídas (N)" group (D2). */
export const DONE_GROUP_MIN = 3;

const isOpenState = (state: EntryMethodStateName): boolean => state === 'available' || state === 'rejected';

const moreButtonClasses = cn(textLinkClasses, 'mt-2 gap-2 text-sm');

/**
 * Tasks of the public page as compact rows (docs/design/campaign-page-layout.md §6.4, §9.3):
 * one panel open at a time (`openEntryId`), nothing open on load; a visitor sees 4 rows and "Ver
 * todas"; done tasks (≥ 3, not daily) go to a closed group at the end; everything done (or a
 * closed campaign) keeps the list behind one button. `openNext()` serves "Próxima tarefa".
 */
const TaskList = forwardRef<TaskListHandle, TaskListProps>(({
  id, entries, entryStates, registered, mode, closed, allDone, completedCount, className, notices, onJoinLink,
  getCardProps,
}, ref) => {
  const { t } = useTranslation();
  const isPreview = mode === 'preview';
  const [openEntryId, setOpenEntryId] = useState<number | null>(null);
  const [showAll, setShowAll] = useState(false);
  const [groupOpen, setGroupOpen] = useState(false);

  const stateOf = (entry: EntryMethodData): EntryMethodStateName =>
    entryStates.get(entry.entryMethodId)?.state ?? 'available';

  const collapsedAll = registered && (allDone || closed);
  const doneGroup = registered && !collapsedAll
    ? entries.filter((entry) => !entry.daily && DONE_STATES.has(stateOf(entry)))
    : [];
  const groupsDone = doneGroup.length >= DONE_GROUP_MIN;
  const mainEntries = groupsDone ? entries.filter((entry) => !doneGroup.includes(entry)) : entries;

  useImperativeHandle(ref, (): TaskListHandle => ({
    openNext: (): void => {
      // Mandatory first, then the first available one in the organizer's order.
      const candidates = mainEntries.filter((entry) => isOpenState(stateOf(entry)));
      const target = candidates.find((entry) => entry.mandatory) ?? candidates[0];
      if (!target) return;
      const targetId = target.entryMethodId;
      if (isCompactExpandable(target, registered)) setOpenEntryId(targetId);
      const item = document.getElementById(id(`task-${targetId}`));
      const header = document.getElementById(`em-${targetId}-toggle`) ?? document.getElementById(`em-${targetId}-action`);
      scrollAndFocus(item, header);
    },
  }));

  const renderItem = (entry: EntryMethodData, hidden: boolean = false) => {
    const entryId = entry.entryMethodId;
    return (
      <li key={entryId} id={id(`task-${entryId}`)} className="scroll-mt-4" hidden={hidden}>
        <EntryMethodCard
          {...getCardProps(entry)}
          density="compact"
          expanded={openEntryId === entryId}
          onToggle={() => setOpenEntryId((current) => (current === entryId ? null : entryId))}
          onRequestOpen={() => setOpenEntryId(entryId)}
        />
      </li>
    );
  };

  const handleJoinLink = (event: MouseEvent<HTMLAnchorElement>): void => {
    event.preventDefault();
    if (!isPreview) onJoinLink?.();
  };

  const summary = (() => {
    if (entries.length === 0) return null;
    if (registered) {
      return closed
        ? t('entryMethod.state.closed')
        : t('public.actions_progress', { done: completedCount, total: entries.length });
    }
    return (
      <>
        {t('public.tasks_count', { count: entries.length })}
        {' · '}
        <a
          href={`#${id('join')}`}
          onClick={handleJoinLink}
          className="rounded-sm font-semibold text-link underline underline-offset-2 hover:text-link-hover focus-ring"
        >
          {t('public.tasks_join_link')}
        </a>
      </>
    );
  })();

  const listId = id('task-list');
  const list = (() => {
    if (entries.length === 0) {
      return isPreview ? (
        <p className="mt-3 rounded-lg border-2 border-dashed border-input px-4 py-6 text-center text-sm text-muted-foreground">
          {t('campaignBuilder.preview.emptyTasks')}
        </p>
      ) : (
        <p className="mt-3 text-muted-foreground">{t('public.actions_empty')}</p>
      );
    }

    if (collapsedAll) {
      const done = allDone && !closed;
      return (
        <>
          <button
            type="button"
            aria-expanded={groupOpen}
            aria-controls={listId}
            onClick={() => setGroupOpen((open) => !open)}
            className={cn(
              'mt-3 flex min-h-11 w-full items-center justify-between gap-2 rounded-lg border px-4 text-left text-sm font-semibold focus-ring',
              done ? 'border-success/30 bg-success-subtle' : 'border-border bg-surface',
            )}
          >
            <span className="flex items-center gap-2">
              <FontAwesomeIcon
                icon={done ? faCircleCheck : faListCheck}
                className={done ? 'text-success' : 'text-muted-foreground'}
                aria-hidden="true"
              />
              {done
                ? t('public.tasks_done_group', { count: entries.length })
                : t('public.tasks_view_closed', { count: entries.length })}
            </span>
            <FontAwesomeIcon icon={groupOpen ? faChevronUp : faChevronDown} className="text-xs" aria-hidden="true" />
          </button>
          <ul id={listId} hidden={!groupOpen} className="mt-2 flex flex-col gap-2">
            {entries.map((entry) => renderItem(entry))}
          </ul>
        </>
      );
    }

    if (!registered) {
      const hasMore = entries.length > VISITOR_TASK_LIMIT;
      return (
        <>
          <ul id={listId} className="mt-3 flex flex-col gap-2">
            {entries.map((entry, index) => renderItem(entry, !showAll && index >= VISITOR_TASK_LIMIT))}
          </ul>
          {hasMore && (
            <button
              type="button"
              aria-expanded={showAll}
              aria-controls={listId}
              onClick={() => setShowAll((open) => !open)}
              className={moreButtonClasses}
            >
              {showAll ? t('public.show_less') : t('public.tasks_show_all', { count: entries.length })}
              <FontAwesomeIcon icon={showAll ? faChevronUp : faChevronDown} className="text-xs" aria-hidden="true" />
            </button>
          )}
        </>
      );
    }

    const doneListId = id('task-done-list');
    return (
      <>
        <ul id={listId} className="mt-3 flex flex-col gap-2">
          {mainEntries.map((entry) => renderItem(entry))}
        </ul>
        {groupsDone && (
          <div className="mt-2">
            <button
              type="button"
              aria-expanded={groupOpen}
              aria-controls={doneListId}
              onClick={() => setGroupOpen((open) => !open)}
              className="flex min-h-11 w-full items-center justify-between gap-2 rounded-lg border border-success/30 bg-success-subtle px-4 text-left text-sm font-semibold focus-ring"
            >
              <span className="flex items-center gap-2">
                <FontAwesomeIcon icon={faCircleCheck} className="text-success" aria-hidden="true" />
                {t('public.tasks_done_collapsed', { count: doneGroup.length })}
              </span>
              <FontAwesomeIcon icon={groupOpen ? faChevronUp : faChevronDown} className="text-xs" aria-hidden="true" />
            </button>
            <ul id={doneListId} hidden={!groupOpen} className="mt-2 flex flex-col gap-2">
              {doneGroup.map((entry) => renderItem(entry))}
            </ul>
          </div>
        )}
      </>
    );
  })();

  return (
    <section aria-labelledby={id('actions-title')} className={cn('min-w-0', className)}>
      <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
        <h2 id={id('actions-title')} className="font-display text-xl font-bold @sm/page:text-2xl">{t('public.actions_title')}</h2>
        {summary && <p className="text-sm text-muted-foreground">{summary}</p>}
      </div>
      {notices}
      {list}
    </section>
  );
});

TaskList.displayName = 'TaskList';

export default TaskList;
