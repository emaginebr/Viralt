import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCopy, faMinus } from '@fortawesome/free-solid-svg-icons';
import { Button, Modal, ModalClose } from '../../Components/ui';
import {
  DEFAULT_ENTRY_ACTION_ICON, ENTRY_ACTION_TYPE, entryActionTileStyle, getEntryAction,
} from '../../Services/entryActionCatalog';
import { parseUtcDate } from '../../Services/apiHelpers';
import type { EntryAnswerInfo, EntrySurveyAnswerItem } from '../../types/client';

/** An answer task of the campaign (question 7, secret code 8, wallet 22 or survey 46), in task order. */
export interface AnswerTask {
  entryId: number;
  entryType: number;
  title: string;
  /** Survey (46): current number of questions (subtitle "Pesquisa · N perguntas") */
  questionCount?: number;
}

export interface AnswersModalProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** Participant: name (title) and e-mail (description) */
  participant: { name: string; email: string | null } | null;
  /** Every answer task of the campaign, in task order (a task without answer shows "Sem resposta"). */
  tasks: AnswerTask[];
  /** Answers of this participant */
  answers: EntryAnswerInfo[];
}

const MOBILE_QUERY = '(max-width: 639.98px)';

/** Below `sm` the modal is a full-screen sheet (components.md §29.2). */
const useIsMobile = (): boolean => {
  const [isMobile, setIsMobile] = useState<boolean>(() =>
    typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(MOBILE_QUERY).matches : false);
  useEffect(() => {
    if (typeof window.matchMedia !== 'function') return undefined;
    const media = window.matchMedia(MOBILE_QUERY);
    const update = () => setIsMobile(media.matches);
    media.addEventListener('change', update);
    return () => media.removeEventListener('change', update);
  }, []);
  return isMobile;
};

/** Answers of a task, most recent first. */
const byNewest = (a: EntryAnswerInfo, b: EntryAnswerInfo): number => {
  const at = parseUtcDate(a.completedAt);
  const bt = parseUtcDate(b.completedAt);
  return (Number.isNaN(bt) ? 0 : bt) - (Number.isNaN(at) ? 0 : at);
};

/**
 * Survey snapshot (components.md §32.7): question text of the time → answer; a list for multiple
 * choice; "Sem resposta" for an optional question left empty. Always text nodes (never HTML).
 */
const SurveyAnswers = ({ items }: { items: EntrySurveyAnswerItem[] }) => {
  const { t } = useTranslation();
  return (
    <dl className="flex flex-col gap-3">
      {items.map((item, index) => {
        const answer = item.answer;
        const empty = answer === null || answer === undefined
          || (Array.isArray(answer) ? answer.length === 0 : String(answer).trim() === '');
        return (
          <div key={`${item.questionId}-${index}`} className="flex flex-col gap-0.5">
            <dt className="break-words text-sm font-semibold text-foreground [overflow-wrap:anywhere]">
              <span className="tabular-nums">{index + 1}.</span> {item.question}
            </dt>
            <dd className="text-sm text-foreground">
              {empty ? (
                <span className="flex items-center gap-2 text-muted-foreground">
                  <FontAwesomeIcon icon={faMinus} aria-hidden="true" />
                  {t('participantList.answers.noAnswer')}
                </span>
              ) : Array.isArray(answer) ? (
                answer.length === 1 ? (
                  <span className="break-words [overflow-wrap:anywhere]">{answer[0]}</span>
                ) : (
                  <ul className="ml-5 list-disc">
                    {answer.map((option, optionIndex) => (
                      <li key={`${optionIndex}-${option}`} className="break-words [overflow-wrap:anywhere]">{option}</li>
                    ))}
                  </ul>
                )
              ) : (
                <span className="whitespace-pre-wrap break-words [overflow-wrap:anywhere]">{answer}</span>
              )}
            </dd>
          </div>
        );
      })}
    </dl>
  );
};

/**
 * "Respostas" modal of the participant list (components.md §29.2): the participant's answers
 * grouped by answer task, in task order. Values are plain text nodes (never HTML).
 */
const AnswersModal = ({ open, onOpenChange, participant, tasks, answers }: AnswersModalProps) => {
  const { t, i18n } = useTranslation();
  const isMobile = useIsMobile();
  const titleRef = useRef<HTMLSpanElement>(null);

  const name = participant?.name?.trim() || participant?.email || '—';
  const answeredTasks = tasks.filter((task) => answers.some((answer) => answer.entryId === task.entryId)).length;

  const formatDate = (value: string | null): { iso: string; text: string } | null => {
    const instant = parseUtcDate(value);
    if (Number.isNaN(instant)) return null;
    const date = new Date(instant);
    let text: string;
    try {
      text = new Intl.DateTimeFormat(i18n.language, { dateStyle: 'medium', timeStyle: 'short' }).format(date);
    } catch {
      text = date.toLocaleString();
    }
    return { iso: date.toISOString(), text };
  };

  const copyWallet = async (value: string) => {
    try {
      await navigator.clipboard.writeText(value);
      toast.success(t('participantList.answers.walletCopied'));
    } catch {
      toast.error(t('participantList.answers.copyFailed'));
    }
  };

  return (
    <Modal
      open={open}
      onOpenChange={onOpenChange}
      size={isMobile ? 'full' : 'md'}
      // Initial focus on the title, so the screen reader starts with the participant's name.
      title={(
        <span ref={titleRef} tabIndex={-1} className="break-words focus:outline-none">
          {t('participantList.answers.title', { name })}
        </span>
      )}
      description={(
        <>
          {participant?.email && <span className="break-all">{participant.email}</span>}
          {participant?.email && ' · '}
          {t('participantList.answers.summary', { answered: answeredTasks, total: tasks.length })}
        </>
      )}
      closeLabel={t('participantList.answers.close')}
      initialFocus={titleRef}
      footer={(
        <ModalClose asChild>
          <Button variant="outline">{t('participantList.answers.close')}</Button>
        </ModalClose>
      )}
    >
      <div className={isMobile ? 'flex flex-1 flex-col gap-4' : 'flex max-h-[min(70dvh,36rem)] flex-col gap-4 overflow-y-auto'}>
        {tasks.map((task) => {
          const action = getEntryAction(task.entryType);
          const taskAnswers = answers.filter((answer) => answer.entryId === task.entryId).sort(byNewest);
          const headingId = `ans-${task.entryId}-title`;
          return (
            <section
              key={task.entryId}
              aria-labelledby={headingId}
              className="flex flex-col gap-2 rounded-lg border border-border bg-surface-2 p-4"
            >
              <div className="flex items-start gap-3">
                <span
                  aria-hidden="true"
                  className="grid size-9 shrink-0 place-items-center rounded-md ring-1 ring-inset ring-foreground/10"
                  style={action ? entryActionTileStyle(action) : undefined}
                >
                  <FontAwesomeIcon icon={action?.icon ?? DEFAULT_ENTRY_ACTION_ICON} />
                </span>
                <div className="min-w-0">
                  <h3 id={headingId} className="break-words font-sans text-base font-semibold">{task.title}</h3>
                  <p className="text-xs text-muted-foreground">
                    {task.entryType === ENTRY_ACTION_TYPE.SURVEY
                      ? t('participantList.answers.surveyKind', {
                        count: task.questionCount ?? taskAnswers[0]?.answers?.length ?? 0,
                      })
                      : action ? t(`entryActions.${action.key}.name`) : t('campaignBuilder.entries.unknownAction')}
                  </p>
                </div>
              </div>

              {taskAnswers.length === 0 ? (
                <p className="flex items-center gap-2 text-sm text-muted-foreground">
                  <FontAwesomeIcon icon={faMinus} aria-hidden="true" />
                  {t('participantList.answers.noAnswer')}
                </p>
              ) : taskAnswers.map((answer, index) => {
                const date = formatDate(answer.completedAt);
                return (
                  <figure
                    key={`${answer.entryId}-${answer.completedAt ?? index}-${index}`}
                    className="flex flex-col gap-1 rounded-md bg-surface px-3 py-2"
                  >
                    {task.entryType === ENTRY_ACTION_TYPE.SURVEY ? (
                      <SurveyAnswers items={answer.answers ?? []} />
                    ) : task.entryType === ENTRY_ACTION_TYPE.CRYPTO_WALLET ? (
                      <div className="flex items-start gap-2">
                        <blockquote className="min-w-0 flex-1 break-all font-mono text-sm text-foreground">{answer.value}</blockquote>
                        <Button
                          variant="ghost"
                          size="icon"
                          aria-label={t('participantList.answers.copyWallet')}
                          onClick={() => { void copyWallet(answer.value ?? ''); }}
                        >
                          <FontAwesomeIcon icon={faCopy} aria-hidden="true" />
                        </Button>
                      </div>
                    ) : task.entryType === ENTRY_ACTION_TYPE.SECRET_CODE ? (
                      <blockquote className="break-words text-sm text-foreground [overflow-wrap:anywhere]">
                        {t('participantList.answers.codeAccepted')}{' '}
                        <span className="font-mono">{answer.value}</span>
                      </blockquote>
                    ) : (
                      <blockquote className="whitespace-pre-wrap break-words text-sm text-foreground [overflow-wrap:anywhere]">
                        {answer.value}
                      </blockquote>
                    )}
                    {date && (
                      <figcaption className="text-xs text-muted-foreground">
                        <time dateTime={date.iso}>{date.text}</time>
                      </figcaption>
                    )}
                  </figure>
                );
              })}
            </section>
          );
        })}
      </div>
    </Modal>
  );
};

export default AnswersModal;
