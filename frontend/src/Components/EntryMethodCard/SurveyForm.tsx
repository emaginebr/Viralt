import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import { faCircleExclamation, faPaperPlane } from '@fortawesome/free-solid-svg-icons';
import { Spinner, cn, controlClasses, describedBy, focusRing } from '../ui';
import { ApiError } from '../../Services/apiHelpers';
import { SURVEY_ANSWER_MAX_LENGTH } from '../../Services/entrySurvey';
import { splitSurveyErrors } from '../../Services/entryMethodState';
import type {
  EntryCompletionOutcome, EntryMethodData, EntrySurveyAnswerInput, EntrySurveyQuestion,
} from '../../types/campaignEntry';
import { submitButtonClasses } from './cardStyles';

type AnswerValue = string | string[];

export interface SurveyFormProps {
  entry: EntryMethodData;
  /** Builder preview: every question empty, nothing is sent (§31.8). */
  preview: boolean;
  /** Sends the answers (`complete-entry` with `surveyAnswers`); resolves with the outcome. */
  onSubmit: (answers: EntrySurveyAnswerInput[]) => void | Promise<void | EntryCompletionOutcome>;
}

const isEmpty = (value: AnswerValue | undefined): boolean =>
  value === undefined || (Array.isArray(value) ? value.length === 0 : value.trim() === '');

/**
 * Body sent to the server (§31.4): `text` for text questions, `optionIds` for choices; optional
 * questions left empty are omitted.
 */
export const buildSurveyAnswers = (
  questions: readonly EntrySurveyQuestion[],
  values: Readonly<Record<string, AnswerValue>>,
): EntrySurveyAnswerInput[] =>
  questions.flatMap((question): EntrySurveyAnswerInput[] => {
    const value = values[question.id];
    if (isEmpty(value)) return [];
    if (question.kind === 'text') return [{ questionId: question.id, text: (value as string).trim() }];
    const optionIds = Array.isArray(value) ? value : [value as string];
    return [{ questionId: question.id, optionIds: [...optionIds] }];
  });

/**
 * Survey card form (type 46, components.md §31.4): one `fieldset`/`legend` per question, errors per
 * question linked by `aria-describedby`, and an `assertive` summary next to the button with links
 * to the questions. The focus stays on the button after an error.
 */
const SurveyForm = ({ entry, preview, onSubmit }: SurveyFormProps) => {
  const { t } = useTranslation();
  const base = `em-${entry.entryMethodId}`;
  const summaryId = `${base}-summary`;
  const questions = entry.survey?.questions ?? [];
  const intro = entry.instructions?.trim() || null;

  const [values, setValues] = useState<Record<string, AnswerValue>>({});
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [summary, setSummary] = useState<{ text: string; questions: number[] } | null>(null);
  const [sending, setSending] = useState(false);
  const mountedRef = useRef(true);

  useEffect(() => {
    mountedRef.current = true;
    return () => { mountedRef.current = false; };
  }, []);

  const qid = (question: EntrySurveyQuestion): string => `${base}-${question.id}`;

  /** Local error of an answer (mirror of the server, R8), or null. */
  const localError = (question: EntrySurveyQuestion, value: AnswerValue | undefined): string | null => {
    if (isEmpty(value)) {
      if (!question.required) return null;
      if (question.kind === 'text') return t('entryMethod.survey.errors.textRequired');
      return question.kind === 'single'
        ? t('entryMethod.survey.errors.singleRequired')
        : t('entryMethod.survey.errors.multipleRequired');
    }
    if (question.kind === 'text' && (value as string).trim().length > SURVEY_ANSWER_MAX_LENGTH) {
      return t('entryMethod.survey.errors.tooLong');
    }
    if (question.kind !== 'text') {
      const known = new Set(question.options.map((option) => option.id));
      const chosen = Array.isArray(value) ? value : [value as string];
      if (chosen.some((id) => !known.has(id)) || (question.kind === 'single' && chosen.length > 1)) {
        return t('entryMethod.survey.errors.invalidOption');
      }
    }
    return null;
  };

  /** Text shown for a question refused by the server: always the localized one (§31.4). */
  const serverError = (question: EntrySurveyQuestion): string => {
    const value = values[question.id];
    if (isEmpty(value)) {
      return question.kind === 'text'
        ? t('entryMethod.survey.errors.textRequired')
        : question.kind === 'single'
          ? t('entryMethod.survey.errors.singleRequired')
          : t('entryMethod.survey.errors.multipleRequired');
    }
    return question.kind === 'text' ? t('entryMethod.survey.errors.tooLong') : t('entryMethod.survey.errors.invalidOption');
  };

  const setValue = (questionId: string, value: AnswerValue) => {
    setValues((prev) => ({ ...prev, [questionId]: value }));
    // Answering a question clears its error (the summary is refreshed on the next submit).
    setErrors((prev) => {
      if (!prev[questionId]) return prev;
      const next = { ...prev };
      delete next[questionId];
      return next;
    });
  };

  const toggleOption = (questionId: string, optionId: string, checked: boolean) => {
    const current = values[questionId];
    const list = Array.isArray(current) ? current : [];
    setValue(questionId, checked ? [...list, optionId] : list.filter((id) => id !== optionId));
  };

  const questionNumbers = (ids: Iterable<string>): number[] => {
    const set = new Set(ids);
    return questions.flatMap((question, index) => (set.has(question.id) ? [index + 1] : []));
  };

  const submit = async () => {
    if (preview || sending) return;
    // Emptied before each attempt: the same summary is announced again.
    setSummary(null);

    const found: Record<string, string> = {};
    questions.forEach((question) => {
      const error = localError(question, values[question.id]);
      if (error) found[question.id] = error;
    });
    if (Object.keys(found).length > 0) {
      setErrors(found);
      const numbers = questionNumbers(Object.keys(found));
      setSummary({ text: t('entryMethod.survey.summary', { count: numbers.length }), questions: numbers });
      return;
    }

    setErrors({});
    setSending(true);
    let outcome: EntryCompletionOutcome | undefined;
    try {
      outcome = (await onSubmit(buildSurveyAnswers(questions, values))) as EntryCompletionOutcome | undefined;
    } catch (err) {
      outcome = err instanceof ApiError && err.status === 429
        ? { ok: false, rateLimited: true }
        : { ok: false, network: true };
    }
    if (!mountedRef.current) return;
    setSending(false);
    if (!outcome || outcome.ok) return;

    if (outcome.rateLimited) {
      setSummary({ text: t('entryMethod.errors.rateLimited'), questions: [] });
      return;
    }
    if (outcome.network) {
      setSummary({ text: t('entryMethod.errors.network'), questions: [] });
      return;
    }
    if (outcome.code === 'INVALID_SURVEY') {
      const { byQuestion } = splitSurveyErrors(outcome.erros, questions.map((question) => question.id));
      const mapped: Record<string, string> = {};
      questions.forEach((question) => {
        if (byQuestion.has(question.id)) mapped[question.id] = serverError(question);
      });
      setErrors(mapped);
      setSummary({ text: t('entryMethod.errors.INVALID_SURVEY'), questions: questionNumbers(Object.keys(mapped)) });
    }
  };

  const handleSubmit = (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    void submit();
  };

  /** Summary link: the text field, or the fieldset of a choice question (tabIndex -1). */
  const goToQuestion = (number: number) => {
    const question = questions[number - 1];
    if (!question) return;
    const target = question.kind === 'text'
      ? document.getElementById(`${qid(question)}-input`)
      : document.getElementById(qid(question));
    target?.focus();
  };

  return (
    <form
      noValidate
      onSubmit={handleSubmit}
      aria-label={t('entryMethod.survey.formLabel', { title: entry.title })}
      aria-busy={sending || undefined}
      className="flex flex-col gap-4"
    >
      {intro && <p className="whitespace-pre-line break-words text-sm text-foreground">{intro}</p>}

      {questions.map((question, index) => {
        const id = qid(question);
        const legendId = `${id}-l`;
        const hintId = question.kind === 'multiple' ? `${id}-hint` : question.kind === 'text' ? `${id}-hint` : null;
        const errorId = `${id}-err`;
        const error = errors[question.id];
        const value = values[question.id];
        return (
          <fieldset
            key={question.id}
            id={id}
            tabIndex={-1}
            aria-describedby={describedBy(question.kind === 'multiple' ? hintId : null, errorId)}
            className={cn(
              'flex min-w-0 flex-col gap-2 rounded-md bg-surface p-3 pt-1 focus:outline-none',
              error ? 'border-2 border-danger' : 'border border-border',
            )}
          >
            <legend id={legendId} className="break-words px-1 text-base font-semibold text-foreground">
              <span className="tabular-nums">{index + 1}.</span> {question.text}
              {question.required && (
                <span className="text-sm font-normal text-muted-foreground"> {t('entryMethod.survey.required')}</span>
              )}
            </legend>

            {question.kind === 'multiple' && (
              <p id={hintId as string} className="text-sm text-muted-foreground">{t('entryMethod.survey.multipleHint')}</p>
            )}

            {question.kind === 'text' ? (
              <>
                <textarea
                  id={`${id}-input`}
                  rows={2}
                  maxLength={SURVEY_ANSWER_MAX_LENGTH}
                  placeholder={t('entryMethod.survey.textPlaceholder')}
                  value={typeof value === 'string' ? value : ''}
                  readOnly={sending}
                  disabled={preview}
                  aria-labelledby={legendId}
                  aria-invalid={!!error || undefined}
                  aria-describedby={describedBy(hintId, errorId)}
                  onChange={(event) => setValue(question.id, event.target.value)}
                  className={cn(controlClasses, 'min-h-12 resize-y')}
                />
                <div className="flex items-start justify-between gap-3">
                  <p id={hintId as string} className="text-sm text-muted-foreground">{t('entryMethod.survey.textHint')}</p>
                  <span aria-hidden="true" className="shrink-0 text-sm tabular-nums text-muted-foreground">
                    {t('entryMethod.answer.counter', {
                      count: typeof value === 'string' ? value.length : 0, max: SURVEY_ANSWER_MAX_LENGTH,
                    })}
                  </span>
                </div>
              </>
            ) : (
              <div className="flex flex-col">
                {question.options.map((option) => {
                  const optionId = `${id}-${option.id}`;
                  const checked = question.kind === 'single'
                    ? value === option.id
                    : Array.isArray(value) && value.includes(option.id);
                  return (
                    <label
                      key={option.id}
                      htmlFor={optionId}
                      className={cn(
                        'flex min-h-11 cursor-pointer items-center gap-3 rounded-md px-2 hover:bg-surface-2',
                        'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
                      )}
                    >
                      <input
                        id={optionId}
                        type={question.kind === 'single' ? 'radio' : 'checkbox'}
                        name={id}
                        value={option.id}
                        checked={checked}
                        disabled={preview}
                        onChange={(event) => (question.kind === 'single'
                          ? setValue(question.id, option.id)
                          : toggleOption(question.id, option.id, event.target.checked))}
                        className="size-5 shrink-0 accent-primary"
                      />
                      <span className="min-w-0 break-words text-base text-foreground">{option.text}</span>
                    </label>
                  );
                })}
              </div>
            )}

            <p id={errorId} className="flex items-start gap-1.5 text-sm font-medium text-danger empty:hidden">
              {error && (
                <>
                  <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
                  <span>{error}</span>
                </>
              )}
            </p>
          </fieldset>
        );
      })}

      <div id={summaryId} aria-live="assertive" aria-atomic="true">
        {summary && (
          <div className="rounded-md border border-danger bg-danger-subtle px-3 py-2.5 text-sm text-foreground">
            <p className="flex items-start gap-2">
              <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5 text-danger" aria-hidden="true" />
              <span>{summary.text}</span>
            </p>
            {summary.questions.length > 0 && (
              <ul className="ml-6 flex flex-wrap gap-x-4">
                {summary.questions.map((number) => (
                  <li key={number}>
                    <button
                      type="button"
                      onClick={() => goToQuestion(number)}
                      className={cn('min-h-11 cursor-pointer rounded-sm font-semibold underline underline-offset-2', focusRing)}
                    >
                      {t('entryMethod.survey.questionLink', { n: number })}
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </div>
        )}
      </div>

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
            <span>
              {t('entryMethod.survey.submit')}
              <span className="sr-only">: {entry.title}</span>
            </span>
            <FontAwesomeIcon icon={faPaperPlane} aria-hidden="true" />
          </>
        )}
      </button>
    </form>
  );
};

export default SurveyForm;
