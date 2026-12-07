/**
 * Survey (type 46) helpers shared by the builder, the services and the public card (feature 009,
 * data-model `survey_data`, docs/design/entry-methods.md §10.3).
 */
import {
  ENTRY_SURVEY_QUESTION_KINDS,
  type EntrySurvey,
  type EntrySurveyOption,
  type EntrySurveyQuestion,
  type EntrySurveyQuestionKind,
} from '../types/campaignEntry';

export const SURVEY_MAX_QUESTIONS = 10;
export const SURVEY_MIN_OPTIONS = 2;
export const SURVEY_MAX_OPTIONS = 10;
export const SURVEY_QUESTION_MAX_LENGTH = 300;
export const SURVEY_OPTION_MAX_LENGTH = 100;
/** Free-text answer limit (server `INVALID_SURVEY` beyond it) */
export const SURVEY_ANSWER_MAX_LENGTH = 300;

const ID_ALPHABET = 'abcdefghijklmnopqrstuvwxyz0123456789';

const randomSuffix = (length: number): string => {
  let value = '';
  for (let index = 0; index < length; index += 1) {
    value += ID_ALPHABET.charAt(Math.floor(Math.random() * ID_ALPHABET.length));
  }
  return value;
};

/** New id `{prefix}` + 6 characters `[a-z0-9]`, not present in `taken` (questions `q`, options `o`). */
export const newSurveyId = (prefix: 'q' | 'o', taken: Iterable<string> = []): string => {
  const used = new Set(taken);
  let id = `${prefix}${randomSuffix(6)}`;
  while (used.has(id)) id = `${prefix}${randomSuffix(6)}`;
  return id;
};

/** A new question: single choice, required, two empty options (§10.3). */
export const createSurveyQuestion = (takenQuestionIds: Iterable<string> = []): EntrySurveyQuestion => {
  const first = newSurveyId('o');
  return {
    id: newSurveyId('q', takenQuestionIds),
    text: '',
    kind: 'single',
    required: true,
    options: [
      { id: first, text: '' },
      { id: newSurveyId('o', [first]), text: '' },
    ],
  };
};

/** A new survey (task just added) starts with one question. */
export const createSurvey = (): EntrySurvey => ({ questions: [createSurveyQuestion()] });

const isKind = (value: unknown): value is EntrySurveyQuestionKind =>
  typeof value === 'string' && (ENTRY_SURVEY_QUESTION_KINDS as readonly string[]).includes(value);

const toOption = (value: unknown): EntrySurveyOption | null => {
  if (!value || typeof value !== 'object') return null;
  const raw = value as { id?: unknown; text?: unknown };
  if (typeof raw.id !== 'string' || !raw.id) return null;
  return { id: raw.id, text: typeof raw.text === 'string' ? raw.text : '' };
};

const toQuestion = (value: unknown): EntrySurveyQuestion | null => {
  if (!value || typeof value !== 'object') return null;
  const raw = value as { id?: unknown; text?: unknown; kind?: unknown; required?: unknown; options?: unknown };
  if (typeof raw.id !== 'string' || !raw.id) return null;
  return {
    id: raw.id,
    text: typeof raw.text === 'string' ? raw.text : '',
    kind: isKind(raw.kind) ? raw.kind : 'text',
    required: raw.required === true,
    options: Array.isArray(raw.options)
      ? raw.options.map(toOption).filter((option): option is EntrySurveyOption => option !== null)
      : [],
  };
};

/**
 * Survey from the API: GraphQL `surveyData` is a JSON string, REST `survey` an object. Anything
 * malformed becomes `null` (the card then shows no question instead of breaking the page).
 */
export const parseSurveyData = (value: unknown): EntrySurvey | null => {
  let data: unknown = value;
  if (typeof value === 'string') {
    if (!value.trim()) return null;
    try {
      data = JSON.parse(value);
    } catch {
      return null;
    }
  }
  if (!data || typeof data !== 'object') return null;
  const questions = (data as { questions?: unknown }).questions;
  if (!Array.isArray(questions)) return null;
  return {
    questions: questions.map(toQuestion).filter((question): question is EntrySurveyQuestion => question !== null),
  };
};

/**
 * Survey as saved: texts trimmed, and `text` questions go with `options: []` (the options hidden by
 * the editor are kept only in memory, §10.5).
 */
export const normalizeSurveyForSave = (survey: EntrySurvey | null | undefined): EntrySurvey | null => {
  if (!survey) return null;
  return {
    questions: survey.questions.map((question) => ({
      id: question.id,
      text: question.text.trim(),
      kind: question.kind,
      required: question.required,
      options: question.kind === 'text'
        ? []
        : question.options.map((option) => ({ id: option.id, text: option.text.trim() })),
    })),
  };
};

/** Deep copy (the builder edits a copy of the loaded survey). */
export const cloneSurvey = (survey: EntrySurvey | null | undefined): EntrySurvey | null =>
  survey ? { questions: survey.questions.map((q) => ({ ...q, options: q.options.map((o) => ({ ...o })) })) } : null;
