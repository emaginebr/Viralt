// T034 (US3, feature 009): survey — builder editor (add, remove, reorder, errors), the public form
// (required questions, body sent, INVALID_SURVEY per question) and the "Respostas" modal with the
// snapshot as plain text.
import { useState } from 'react';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import SurveyEditor from '../Pages/CampaignBuilderPage/steps/SurveyEditor';
import EntryMethodCard from '../Components/EntryMethodCard';
import AnswersModal from '../Pages/ParticipantListPage/AnswersModal';
import { buildSurveyAnswers } from '../Components/EntryMethodCard/SurveyForm';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { validateSurvey } from '../Services/entryMethodValidation';
import { normalizeSurveyForSave, parseSurveyData } from '../Services/entrySurvey';
import { splitSurveyErrors } from '../Services/entryMethodState';
import type { EntryCompletionOutcome, EntryMethodData, EntrySurvey } from '../types/campaignEntry';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string =>
    (options && 'n' in options ? `${key}#${String(options.n)}` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const survey: EntrySurvey = {
  questions: [
    { id: 'q1', text: 'Onde nos conheceu?', kind: 'text', required: true, options: [] },
    {
      id: 'q2', text: 'Sabor favorito', kind: 'single', required: true,
      options: [{ id: 'o1', text: 'Morango' }, { id: 'o2', text: 'Chocolate' }],
    },
    {
      id: 'q3', text: 'O que mais gosta?', kind: 'multiple', required: false,
      options: [{ id: 'o3', text: 'Preço' }, { id: 'o4', text: 'Sabor' }],
    },
  ],
};

describe('survey data and validation', () => {
  it('parses the GraphQL JSON string and drops malformed data', () => {
    expect(parseSurveyData(JSON.stringify(survey))).toEqual(survey);
    expect(parseSurveyData('{oops')).toBeNull();
    expect(parseSurveyData(null)).toBeNull();
  });

  it('saves text questions with options [] (options kept only in memory)', () => {
    const saved = normalizeSurveyForSave({
      questions: [{ id: 'q1', text: ' Texto ', kind: 'text', required: true, options: [{ id: 'o1', text: 'x' }] }],
    });
    expect(saved?.questions[0]).toEqual({ id: 'q1', text: 'Texto', kind: 'text', required: true, options: [] });
  });

  it('mirrors the server rules: empty survey, empty text, < 2 options, empty and repeated options', () => {
    expect(validateSurvey({ questions: [] }).survey).toBe('surveyEmpty');
    const errors = validateSurvey({
      questions: [
        { id: 'a', text: '', kind: 'text', required: true, options: [] },
        { id: 'b', text: 'B', kind: 'single', required: true, options: [{ id: 'x', text: 'Um' }] },
        { id: 'c', text: 'C', kind: 'multiple', required: true, options: [{ id: 'y', text: 'Sim' }, { id: 'z', text: 'sim' }, { id: 'w', text: ' ' }] },
      ],
    });
    expect(errors.questions.a.text).toBe('questionTextRequired');
    expect(errors.questions.b.options).toBe('optionsMin');
    expect(errors.questions.c.optionErrors).toEqual({ z: 'optionDuplicate', w: 'optionRequired' });
    expect(validateSurvey(survey).questions).toEqual({});
  });

  it('splits INVALID_SURVEY messages by question id', () => {
    const { byQuestion, other } = splitSurveyErrors(['q2: opção inválida', 'geral'], ['q1', 'q2']);
    expect(byQuestion.get('q2')).toBe('opção inválida');
    expect(other).toEqual(['geral']);
  });
});

describe('SurveyEditor', () => {
  let latest: EntrySurvey = { questions: [] };
  const announce = vi.fn();

  const Harness = ({ initial, showErrors = false }: { initial: EntrySurvey; showErrors?: boolean }) => {
    const [value, setValue] = useState(initial);
    latest = value;
    return (
      <SurveyEditor
        idPrefix="sv"
        titleId="sv-title"
        survey={value}
        showErrors={showErrors}
        saved={false}
        onChange={setValue}
        announce={announce}
      />
    );
  };

  beforeEach(() => announce.mockReset());

  it('adds a question (single choice, required, 2 options) and focuses its text', async () => {
    const user = userEvent.setup();
    render(<Harness initial={{ questions: [] }} />);

    expect(screen.getByText('campaignBuilder.entries.survey.empty')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.survey.addQuestion' }));

    expect(latest.questions).toHaveLength(1);
    expect(latest.questions[0]).toMatchObject({ kind: 'single', required: true });
    expect(latest.questions[0].options).toHaveLength(2);
    expect(latest.questions[0].id).toMatch(/^q[a-z0-9]{6}$/);
    await waitFor(() => expect(screen.getByLabelText(/campaignBuilder\.entries\.survey\.questionText/)).toHaveFocus());
    expect(announce).toHaveBeenCalledWith('campaignBuilder.entries.survey.announce.questionAdded#1');
  });

  it('moves a question with the buttons, keeping the focus on the same button', async () => {
    const user = userEvent.setup();
    render(<Harness initial={survey} />);

    const up = screen.getByRole('button', { name: 'campaignBuilder.entries.survey.moveQuestionUp#2' });
    await user.click(up);

    expect(latest.questions.map((q) => q.id)).toEqual(['q2', 'q1', 'q3']);
    await waitFor(() => expect(document.getElementById('sv-q2-up')).toHaveFocus());
    // At the top the button stays focusable but aria-disabled.
    expect(document.getElementById('sv-q2-up')).toHaveAttribute('aria-disabled', 'true');
  });

  it('removes a question and an option (not below 2 options)', async () => {
    const user = userEvent.setup();
    render(<Harness initial={survey} />);

    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.survey.removeQuestion#1' }));
    expect(latest.questions.map((q) => q.id)).toEqual(['q2', 'q3']);

    // q2 has 2 options: "Remover opção" is aria-disabled and does nothing.
    const remove = screen.getAllByRole('button', { name: 'campaignBuilder.entries.survey.removeOption#1' })[0];
    expect(remove).toHaveAttribute('aria-disabled', 'true');
    await user.click(remove);
    expect(latest.questions[0].options).toHaveLength(2);

    await user.click(screen.getAllByRole('button', { name: 'campaignBuilder.entries.survey.addOption' })[0]);
    expect(latest.questions[0].options).toHaveLength(3);
  });

  it('shows the errors per question when asked (border, text and the empty option)', () => {
    render(
      <Harness
        showErrors
        initial={{ questions: [{ id: 'q1', text: '', kind: 'single', required: true, options: [{ id: 'o1', text: 'A' }, { id: 'o2', text: '' }] }] }}
      />,
    );

    expect(screen.getByLabelText(/campaignBuilder\.entries\.survey\.questionText/)).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByText('campaignBuilder.entries.errors.questionTextRequired')).toBeInTheDocument();
    expect(screen.getByLabelText('campaignBuilder.entries.survey.optionLabel#2')).toHaveAccessibleDescription(
      'campaignBuilder.entries.errors.optionRequired',
    );
  });

  it('text question hides the options but keeps them in memory', async () => {
    const user = userEvent.setup();
    render(<Harness initial={{ questions: [survey.questions[1]] }} />);

    await user.click(screen.getByLabelText('campaignBuilder.entries.survey.kindText'));
    expect(latest.questions[0].kind).toBe('text');
    expect(latest.questions[0].options).toHaveLength(2);
    expect(screen.queryByLabelText('campaignBuilder.entries.survey.optionLabel#1')).not.toBeInTheDocument();
    expect(announce).toHaveBeenCalledWith('campaignBuilder.entries.survey.announce.optionsHidden');
  });
});

describe('survey card form', () => {
  const entry: EntryMethodData = {
    entryMethodId: 46,
    title: 'Pesquisa rápida',
    description: null,
    points: 2,
    entryType: T.SURVEY,
    icon: null,
    url: null,
    daily: false,
    mandatory: false,
    unlockAfterPoints: 0,
    sortOrder: 0,
    instructions: 'Leva 1 minuto.',
    survey,
  };

  it('builds the body: text trimmed, option ids, optional empty omitted', () => {
    expect(buildSurveyAnswers(survey.questions, { q1: ' Instagram ', q2: 'o2', q3: [] })).toEqual([
      { questionId: 'q1', text: 'Instagram' },
      { questionId: 'q2', optionIds: ['o2'] },
    ]);
  });

  it('refuses the missing required answers locally, with a summary and errors per question', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    render(<EntryMethodCard entry={entry} state="available" joined mode="live" onComplete={onComplete} />);

    expect(screen.getByRole('group', { name: /Onde nos conheceu\?/ })).toBeInTheDocument();
    const submit = screen.getByRole('button', { name: /^entryMethod\.survey\.submit/ });
    await user.click(submit);

    expect(onComplete).not.toHaveBeenCalled();
    const summary = document.getElementById('em-46-summary') as HTMLElement;
    expect(summary).toHaveAttribute('aria-live', 'assertive');
    expect(within(summary).getByText('entryMethod.survey.summary')).toBeInTheDocument();
    expect(within(summary).getAllByRole('button')).toHaveLength(2);
    expect(screen.getByRole('textbox')).toHaveAttribute('aria-invalid', 'true');
    expect(screen.getByRole('group', { name: /Sabor favorito/ })).toHaveAccessibleDescription('entryMethod.survey.errors.singleRequired');
    // The focus stays on the button.
    expect(submit).toHaveFocus();
  });

  it('sends the answers with surveyAnswers and maps INVALID_SURVEY to the question', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({
      ok: false, code: 'INVALID_SURVEY', erros: ['q2: opção inexistente'],
    } satisfies EntryCompletionOutcome);
    render(<EntryMethodCard entry={entry} state="available" joined mode="live" onComplete={onComplete} />);

    await user.type(screen.getByRole('textbox'), 'Instagram');
    await user.click(screen.getByLabelText('Chocolate'));
    await user.click(screen.getByLabelText('Sabor'));
    await user.click(screen.getByRole('button', { name: /^entryMethod\.survey\.submit/ }));

    expect(onComplete).toHaveBeenCalledWith(46, null, {
      surveyAnswers: [
        { questionId: 'q1', text: 'Instagram' },
        { questionId: 'q2', optionIds: ['o2'] },
        { questionId: 'q3', optionIds: ['o4'] },
      ],
    });
    await waitFor(() => expect(screen.getByRole('group', { name: /Sabor favorito/ }))
      .toHaveAccessibleDescription('entryMethod.survey.errors.invalidOption'));
    expect(screen.getByText('entryMethod.errors.INVALID_SURVEY')).toBeInTheDocument();
  });

  it('done: thanks without repeating the answers', () => {
    render(<EntryMethodCard entry={entry} state="done" joined mode="live" />);
    expect(screen.getByText('entryMethod.survey.done')).toBeInTheDocument();
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
  });
});

describe('"Respostas" modal with the survey', () => {
  it('shows question → answer, a list for multiple choice and HTML as literal text', () => {
    render(
      <AnswersModal
        open
        onOpenChange={() => undefined}
        participant={{ name: 'Ana', email: 'ana@example.com' }}
        tasks={[{ entryId: 46, entryType: T.SURVEY, title: 'Pesquisa rápida', questionCount: 3 }]}
        answers={[{
          clientId: 7,
          entryId: 46,
          entryType: T.SURVEY,
          entryTitle: 'Pesquisa rápida',
          value: null,
          completedAt: '2026-12-06T15:00:00',
          answers: [
            { questionId: 'q1', question: 'Onde nos conheceu?', answer: '<script>alert(1)</script>' },
            { questionId: 'q2', question: 'Sabor favorito', answer: ['<b>Morango</b>'] },
            { questionId: 'q3', question: 'O que mais gosta?', answer: ['Preço', 'Sabor'] },
            { questionId: 'q4', question: 'Opcional', answer: [] },
          ],
        }]}
      />,
    );

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByText('<script>alert(1)</script>')).toBeInTheDocument();
    expect(within(dialog).getByText('<b>Morango</b>')).toBeInTheDocument();
    expect(dialog.querySelector('script')).toBeNull();
    expect(dialog.querySelector('b')).toBeNull();
    const list = within(dialog).getByRole('list');
    expect(within(list).getAllByRole('listitem').map((item) => item.textContent)).toEqual(['Preço', 'Sabor']);
    expect(within(dialog).getByText('participantList.answers.noAnswer')).toBeInTheDocument();
    expect(within(dialog).getByText('participantList.answers.surveyKind')).toBeInTheDocument();
  });
});
