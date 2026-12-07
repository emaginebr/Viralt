import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { FontAwesomeIcon } from '@fortawesome/react-fontawesome';
import {
  faArrowDown, faArrowUp, faCircleDot, faCircleExclamation, faCircleInfo, faFont, faPlus, faSquareCheck, faTrash,
  faXmark, type IconDefinition,
} from '@fortawesome/free-solid-svg-icons';
import { faCircle, faSquare } from '@fortawesome/free-regular-svg-icons';
import { Button, Checkbox, Input, cn, describedBy, focusRing } from '../../../Components/ui';
import {
  SURVEY_MAX_OPTIONS, SURVEY_MAX_QUESTIONS, SURVEY_MIN_OPTIONS, SURVEY_OPTION_MAX_LENGTH, SURVEY_QUESTION_MAX_LENGTH,
  createSurveyQuestion, newSurveyId,
} from '../../../Services/entrySurvey';
import { validateSurvey } from '../../../Services/entryMethodValidation';
import {
  ENTRY_SURVEY_QUESTION_KINDS, type EntrySurvey, type EntrySurveyQuestion, type EntrySurveyQuestionKind,
} from '../../../types/campaignEntry';

export interface SurveyEditorProps {
  /** Prefix of every element id (`entry-{key}-sv`) */
  idPrefix: string;
  /** Id of the "Perguntas" heading (target of the step's error links) */
  titleId: string;
  survey: EntrySurvey;
  /** Shows every error (after "Próximo" / on review), not only those of fields already left */
  showErrors: boolean;
  /** The task is saved: edits only affect new answers (note under the title, §10.6) */
  saved: boolean;
  onChange: (survey: EntrySurvey) => void;
  /** Polite announcement of the step */
  announce?: (message: string) => void;
}

const KIND_ICONS: Record<EntrySurveyQuestionKind, IconDefinition> = {
  text: faFont,
  single: faCircleDot,
  multiple: faSquareCheck,
};

const KIND_LABEL_KEYS: Record<EntrySurveyQuestionKind, string> = {
  text: 'kindText',
  single: 'kindSingle',
  multiple: 'kindMultiple',
};

const P = 'campaignBuilder.entries';

/**
 * Survey editor of the builder (docs/design/entry-methods.md §10.3–§10.6): add, reorder and remove
 * questions and options, answer type and "Obrigatória". Ids are generated here and never change;
 * numbers and accessible names follow the position. Nothing is saved before "Salvar"/"Publicar".
 */
const SurveyEditor = ({ idPrefix, titleId, survey, showErrors, saved, onChange, announce }: SurveyEditorProps) => {
  const { t } = useTranslation();
  const [touched, setTouched] = useState<ReadonlySet<string>>(() => new Set());
  /** Element focused after the next render (add, move, remove). */
  const pendingFocusRef = useRef<string | null>(null);
  const questions = survey.questions;
  const errors = validateSurvey(survey);
  const maxQuestions = questions.length >= SURVEY_MAX_QUESTIONS;

  useEffect(() => {
    const id = pendingFocusRef.current;
    if (!id) return;
    pendingFocusRef.current = null;
    document.getElementById(id)?.focus();
  }, [survey]);

  const id = (...parts: string[]): string => [idPrefix, ...parts].join('-');
  const addQuestionId = id('add');
  const maxHintId = id('max');
  const emptyErrorId = id('empty-error');

  const touch = (key: string) => {
    setTouched((prev) => {
      if (prev.has(key)) return prev;
      const next = new Set(prev);
      next.add(key);
      return next;
    });
  };
  const visible = (key: string): boolean => showErrors || touched.has(key);

  const say = (message: string) => announce?.(message);

  const setQuestions = (next: EntrySurveyQuestion[]) => onChange({ questions: next });

  const updateQuestion = (questionId: string, patch: Partial<EntrySurveyQuestion>) =>
    setQuestions(questions.map((question) => (question.id === questionId ? { ...question, ...patch } : question)));

  // --- Questions ---

  const addQuestion = () => {
    if (maxQuestions) return;
    const question = createSurveyQuestion(questions.map((q) => q.id));
    pendingFocusRef.current = id(question.id, 'text');
    setQuestions([...questions, question]);
    say(t(`${P}.survey.announce.questionAdded`, { n: questions.length + 1 }));
  };

  const moveQuestion = (index: number, delta: -1 | 1) => {
    const target = index + delta;
    if (target < 0 || target >= questions.length) return;
    const next = [...questions];
    const [question] = next.splice(index, 1);
    next.splice(target, 0, question);
    // The same button keeps the focus, on the item in its new position.
    pendingFocusRef.current = id(question.id, delta < 0 ? 'up' : 'down');
    setQuestions(next);
    say(t(`${P}.survey.announce.questionMoved`, { pos: target + 1, total: questions.length }));
  };

  const removeQuestion = (index: number) => {
    const neighbour = questions[index + 1] ?? questions[index - 1];
    pendingFocusRef.current = neighbour ? id(neighbour.id, 'text') : addQuestionId;
    setQuestions(questions.filter((_, position) => position !== index));
    say(t(`${P}.survey.announce.questionRemoved`));
  };

  const changeKind = (question: EntrySurveyQuestion, kind: EntrySurveyQuestionKind) => {
    if (question.kind === kind) return;
    if (kind === 'text') {
      // The options stay in memory (restored when going back to a choice), §10.5.
      updateQuestion(question.id, { kind });
      if (question.options.some((option) => option.text.trim())) say(t(`${P}.survey.announce.optionsHidden`));
      return;
    }
    if (question.options.length === 0) {
      const first = newSurveyId('o');
      updateQuestion(question.id, {
        kind,
        options: [{ id: first, text: '' }, { id: newSurveyId('o', [first]), text: '' }],
      });
      return;
    }
    updateQuestion(question.id, { kind });
  };

  // --- Options ---

  const addOption = (question: EntrySurveyQuestion) => {
    if (question.options.length >= SURVEY_MAX_OPTIONS) return;
    const option = { id: newSurveyId('o', question.options.map((o) => o.id)), text: '' };
    pendingFocusRef.current = id(question.id, option.id);
    updateQuestion(question.id, { options: [...question.options, option] });
    say(t(`${P}.survey.announce.optionAdded`, { n: question.options.length + 1 }));
  };

  const moveOption = (question: EntrySurveyQuestion, index: number, delta: -1 | 1) => {
    const target = index + delta;
    if (target < 0 || target >= question.options.length) return;
    const options = [...question.options];
    const [option] = options.splice(index, 1);
    options.splice(target, 0, option);
    pendingFocusRef.current = id(question.id, option.id, delta < 0 ? 'up' : 'down');
    updateQuestion(question.id, { options });
    say(t(`${P}.survey.announce.optionMoved`, { pos: target + 1, total: options.length }));
  };

  const removeOption = (question: EntrySurveyQuestion, index: number) => {
    if (question.options.length <= SURVEY_MIN_OPTIONS) return;
    const neighbour = question.options[index + 1] ?? question.options[index - 1];
    pendingFocusRef.current = neighbour ? id(question.id, neighbour.id) : id(question.id, 'add-option');
    updateQuestion(question.id, { options: question.options.filter((_, position) => position !== index) });
    say(t(`${P}.survey.announce.optionRemoved`));
  };

  const errorText = (code: string | undefined): string | undefined => (code ? t(`${P}.errors.${code}`) : undefined);

  const iconButton = (
    buttonId: string,
    icon: IconDefinition,
    label: string,
    onClick: () => void,
    disabled = false,
    describedById?: string,
  ) => (
    <Button
      id={buttonId}
      variant="ghost"
      size="icon"
      aria-label={label}
      aria-disabled={disabled || undefined}
      aria-describedby={disabled ? describedById : undefined}
      // `aria-disabled` keeps the focus on the button at the ends of the list (§10.6).
      className="aria-disabled:cursor-default"
      onClick={() => { if (!disabled) onClick(); }}
    >
      <FontAwesomeIcon icon={icon} aria-hidden="true" />
    </Button>
  );

  return (
    <section aria-labelledby={titleId} className="flex min-w-0 flex-col gap-3">
      <div className="flex flex-wrap items-baseline justify-between gap-2">
        <h4 id={titleId} tabIndex={-1} className={cn('rounded-sm font-display text-base font-bold', focusRing)}>
          {t(`${P}.survey.questionsTitle`)}{' '}
          <span className="font-normal tabular-nums text-muted-foreground">
            {t(`${P}.survey.questionsCount`, { count: questions.length })}
          </span>
        </h4>
        <p id={maxHintId} className="text-sm text-muted-foreground">
          {maxQuestions ? t(`${P}.survey.maxQuestions`) : t(`${P}.survey.max10Hint`)}
        </p>
      </div>

      {saved && (
        <p className="flex items-start gap-2 rounded-md bg-surface-2 px-3 py-2.5 text-sm text-foreground">
          <FontAwesomeIcon icon={faCircleInfo} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
          <span>{t(`${P}.survey.editedNote`)}</span>
        </p>
      )}

      {questions.length === 0 ? (
        <div className="flex flex-col gap-2 rounded-md border-2 border-dashed border-input px-4 py-5 text-center text-sm text-muted-foreground">
          <p>{t(`${P}.survey.empty`)}</p>
          {showErrors && (
            <p id={emptyErrorId} className="flex items-start justify-center gap-1.5 font-medium text-danger">
              <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
              <span>{t(`${P}.errors.surveyEmpty`)}</span>
            </p>
          )}
        </div>
      ) : (
        <ol className="flex flex-col gap-4">
          {questions.map((question, index) => {
            const n = index + 1;
            const questionErrors = errors.questions[question.id];
            const textError = visible(`${question.id}:text`) ? errorText(questionErrors?.text) : undefined;
            const optionsError = showErrors ? errorText(questionErrors?.options) : undefined;
            const optionErrorShown = question.kind !== 'text' && question.options.some((option) =>
              visible(`${question.id}:${option.id}`) && !!questionErrors?.optionErrors[option.id]);
            const hasError = !!textError || !!optionsError || optionErrorShown;
            const legendId = id(question.id, 'legend');
            const optionsHintId = id(question.id, 'options-hint');
            const atMinOptions = question.options.length <= SURVEY_MIN_OPTIONS;
            const atMaxOptions = question.options.length >= SURVEY_MAX_OPTIONS;
            return (
              <li key={question.id}>
                <fieldset
                  aria-labelledby={legendId}
                  className={cn(
                    'min-w-0 rounded-lg bg-surface-2 p-3 @md/form:p-4',
                    hasError ? 'border-2 border-danger' : 'border border-border',
                  )}
                >
                  <div className="mb-3 flex flex-wrap items-center gap-2">
                    <legend id={legendId} className="float-left min-w-0 flex-1 whitespace-nowrap font-sans text-base font-semibold">
                      {t(`${P}.survey.question`, { n })}
                    </legend>
                    <div className="ml-auto flex items-center gap-1" role="group" aria-label={t(`${P}.survey.questionActions`, { n })}>
                      {iconButton(id(question.id, 'up'), faArrowUp, t(`${P}.survey.moveQuestionUp`, { n }), () => moveQuestion(index, -1), index === 0)}
                      {iconButton(
                        id(question.id, 'down'), faArrowDown, t(`${P}.survey.moveQuestionDown`, { n }),
                        () => moveQuestion(index, 1), index === questions.length - 1,
                      )}
                      <Button
                        variant="ghost"
                        size="sm"
                        className="ml-1 text-danger hover:bg-danger-subtle"
                        aria-label={t(`${P}.survey.removeQuestion`, { n })}
                        leftIcon={<FontAwesomeIcon icon={faTrash} aria-hidden="true" />}
                        onClick={() => removeQuestion(index)}
                      >
                        {t(`${P}.remove`)}
                      </Button>
                    </div>
                  </div>

                  <div className="clear-both flex flex-col gap-4">
                    <Input
                      id={id(question.id, 'text')}
                      required
                      maxLength={SURVEY_QUESTION_MAX_LENGTH}
                      label={t(`${P}.survey.questionText`)}
                      placeholder={t(`${P}.survey.questionTextPlaceholder`)}
                      value={question.text}
                      error={textError}
                      onChange={(e) => updateQuestion(question.id, { text: e.target.value })}
                      onBlur={() => touch(`${question.id}:text`)}
                    />

                    <fieldset className="min-w-0">
                      <legend className="mb-1.5 text-sm font-semibold text-foreground">{t(`${P}.survey.kind`)}</legend>
                      <div className="grid gap-2 @md/form:grid-cols-3">
                        {ENTRY_SURVEY_QUESTION_KINDS.map((kind) => {
                          const radioId = id(question.id, 'kind', kind);
                          return (
                            <label
                              key={kind}
                              htmlFor={radioId}
                              className={cn(
                                'flex min-h-11 cursor-pointer items-center gap-2 rounded-md border border-input bg-background px-3 text-sm',
                                'has-[:checked]:border-2 has-[:checked]:border-primary has-[:checked]:bg-primary-subtle',
                                'has-[:focus-visible]:outline-2 has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-ring',
                              )}
                            >
                              <input
                                id={radioId}
                                type="radio"
                                name={id(question.id, 'kind')}
                                value={kind}
                                checked={question.kind === kind}
                                onChange={() => changeKind(question, kind)}
                                className="size-5 shrink-0 accent-primary"
                              />
                              <FontAwesomeIcon icon={KIND_ICONS[kind]} className="text-muted-foreground" aria-hidden="true" />
                              <span className="font-semibold">{t(`${P}.survey.${KIND_LABEL_KEYS[kind]}`)}</span>
                            </label>
                          );
                        })}
                      </div>
                    </fieldset>

                    <Checkbox
                      id={id(question.id, 'required')}
                      variant="card"
                      label={<span className="font-semibold">{t(`${P}.survey.required`)}</span>}
                      description={t(`${P}.survey.requiredHint`)}
                      checked={question.required}
                      onChange={(e) => updateQuestion(question.id, { required: e.target.checked })}
                    />

                    {question.kind === 'text' ? (
                      <p className="flex items-start gap-2 rounded-md bg-surface px-3 py-2.5 text-sm text-foreground">
                        <FontAwesomeIcon icon={faFont} className="mt-0.5 text-muted-foreground" aria-hidden="true" />
                        <span>{t(`${P}.survey.textNote`)}</span>
                      </p>
                    ) : (
                      <fieldset className="min-w-0">
                        <legend className="text-sm font-semibold text-foreground">{t(`${P}.survey.options`)}</legend>
                        <p id={optionsHintId} className="mb-2 text-sm text-muted-foreground">
                          {t(`${P}.survey.optionsHint`)}
                          {atMinOptions && ` ${t(`${P}.survey.optionsMinNote`)}`}
                          {atMaxOptions && ` ${t(`${P}.survey.maxOptions`)}`}
                        </p>
                        <ol className="flex flex-col gap-2">
                          {question.options.map((option, optionIndex) => {
                            const on = optionIndex + 1;
                            const fieldId = id(question.id, option.id);
                            const errorId = `${fieldId}-error`;
                            const optionError = visible(`${question.id}:${option.id}`)
                              ? errorText(questionErrors?.optionErrors[option.id])
                              : undefined;
                            return (
                              <li key={option.id} className="flex flex-wrap items-center gap-2">
                                <FontAwesomeIcon
                                  icon={question.kind === 'single' ? faCircle : faSquare}
                                  className="text-muted-foreground"
                                  aria-hidden="true"
                                />
                                <label htmlFor={fieldId} className="sr-only">
                                  {t(`${P}.survey.optionLabel`, { n: on, q: n })}
                                </label>
                                <input
                                  id={fieldId}
                                  type="text"
                                  maxLength={SURVEY_OPTION_MAX_LENGTH}
                                  value={option.text}
                                  aria-invalid={!!optionError || undefined}
                                  aria-describedby={describedBy(optionError ? errorId : null)}
                                  onChange={(e) => updateQuestion(question.id, {
                                    options: question.options.map((o) => (o.id === option.id ? { ...o, text: e.target.value } : o)),
                                  })}
                                  onBlur={() => touch(`${question.id}:${option.id}`)}
                                  className={cn(
                                    'block min-h-11 min-w-40 flex-1 basis-40 rounded-md border border-input bg-background px-3 py-2',
                                    'text-base text-foreground placeholder:text-muted-foreground hover:border-foreground/70',
                                    focusRing, 'focus-visible:border-ring',
                                    'aria-[invalid=true]:border-danger aria-[invalid=true]:ring-1 aria-[invalid=true]:ring-danger',
                                  )}
                                />
                                <div className="ml-auto flex items-center gap-1">
                                  {iconButton(
                                    `${fieldId}-up`, faArrowUp, t(`${P}.survey.moveOptionUp`, { n: on }),
                                    () => moveOption(question, optionIndex, -1), optionIndex === 0,
                                  )}
                                  {iconButton(
                                    `${fieldId}-down`, faArrowDown, t(`${P}.survey.moveOptionDown`, { n: on }),
                                    () => moveOption(question, optionIndex, 1), optionIndex === question.options.length - 1,
                                  )}
                                  {iconButton(
                                    `${fieldId}-remove`, faXmark, t(`${P}.survey.removeOption`, { n: on }),
                                    () => removeOption(question, optionIndex), atMinOptions, optionsHintId,
                                  )}
                                </div>
                                {optionError && (
                                  <p id={errorId} className="flex basis-full items-start gap-1.5 pl-6 text-sm font-medium text-danger">
                                    <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
                                    <span>{optionError}</span>
                                  </p>
                                )}
                              </li>
                            );
                          })}
                        </ol>
                        {optionsError && (
                          <p className="mt-2 flex items-start gap-1.5 text-sm font-medium text-danger">
                            <FontAwesomeIcon icon={faCircleExclamation} className="mt-0.5" aria-hidden="true" />
                            <span>{optionsError}</span>
                          </p>
                        )}
                        <Button
                          id={id(question.id, 'add-option')}
                          variant="outline"
                          size="sm"
                          className="mt-2"
                          aria-disabled={atMaxOptions || undefined}
                          aria-describedby={atMaxOptions ? optionsHintId : undefined}
                          leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
                          onClick={() => addOption(question)}
                        >
                          {t(`${P}.survey.addOption`)}
                        </Button>
                      </fieldset>
                    )}
                  </div>
                </fieldset>
              </li>
            );
          })}
        </ol>
      )}

      <Button
        id={addQuestionId}
        variant="outline"
        className="self-start"
        aria-disabled={maxQuestions || undefined}
        aria-describedby={describedBy(maxQuestions ? maxHintId : null, questions.length === 0 && showErrors ? emptyErrorId : null)}
        leftIcon={<FontAwesomeIcon icon={faPlus} aria-hidden="true" />}
        onClick={addQuestion}
      >
        {t(`${P}.survey.addQuestion`)}
      </Button>
    </section>
  );
};

export default SurveyEditor;
