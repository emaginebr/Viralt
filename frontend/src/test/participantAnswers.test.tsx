// T040 (US3, feature 008): "Respostas" modal of the participant list — answers grouped by task,
// "Sem resposta" for a task not answered and the value always shown as plain text.
import { render, screen, within } from '@testing-library/react';
import AnswersModal, { type AnswerTask } from '../Pages/ParticipantListPage/AnswersModal';
import { clientService } from '../Services/clientService';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryAnswerInfo } from '../types/client';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const tasks: AnswerTask[] = [
  { entryId: 45, entryType: T.BONUS_FORM_FIELD, title: 'Qual seu sabor favorito?' },
  { entryId: 46, entryType: T.SECRET_CODE, title: 'Código da live' },
  { entryId: 47, entryType: T.CRYPTO_WALLET, title: 'Sua carteira' },
];

const answer = (overrides: Partial<EntryAnswerInfo>): EntryAnswerInfo => ({
  clientId: 7,
  entryId: 45,
  entryType: T.BONUS_FORM_FIELD,
  entryTitle: 'Qual seu sabor favorito?',
  value: 'Morango',
  completedAt: '2026-12-06T15:00:00',
  ...overrides,
});

const renderModal = (answers: EntryAnswerInfo[]) =>
  render(
    <AnswersModal
      open
      onOpenChange={() => undefined}
      participant={{ name: 'Ana', email: 'ana@example.com' }}
      tasks={tasks}
      answers={answers}
    />,
  );

describe('AnswersModal', () => {
  it('groups the answers by task, in task order, with "Sem resposta" for the others', () => {
    renderModal([
      answer({ value: 'Morango', completedAt: '2026-12-05T15:00:00' }),
      answer({ value: 'Chocolate', completedAt: '2026-12-06T15:00:00' }),
      answer({ entryId: 46, entryType: T.SECRET_CODE, entryTitle: 'Código da live', value: 'VIRALT2026' }),
    ]);

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByText('participantList.answers.title')).toBeInTheDocument();
    expect(within(dialog).getByText('ana@example.com')).toBeInTheDocument();

    const sections = within(dialog).getAllByRole('region');
    expect(sections.map((section) => within(section).getByRole('heading', { level: 3 }).textContent)).toEqual([
      'Qual seu sabor favorito?', 'Código da live', 'Sua carteira',
    ]);

    // Question: one figure per answer, most recent first.
    const quotes = Array.from(sections[0].querySelectorAll('blockquote'));
    expect(quotes.map((quote) => quote.textContent)).toEqual(['Chocolate', 'Morango']);
    expect(sections[0].querySelectorAll('time')).toHaveLength(2);
    // Secret code: only the accepted code.
    expect(within(sections[1]).getByText('VIRALT2026')).toHaveClass('font-mono');
    expect(within(sections[1]).getByText(/participantList\.answers\.codeAccepted/)).toBeInTheDocument();
    // Wallet not answered.
    expect(within(sections[2]).getByText('participantList.answers.noAnswer')).toBeInTheDocument();
  });

  it('shows a <script> answer as plain text (never as HTML)', () => {
    const malicious = '<script>alert(1)</script><img src=x onerror=alert(2)>';
    const { baseElement } = renderModal([answer({ value: malicious })]);

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByText(malicious)).toBeInTheDocument();
    expect(baseElement.querySelector('script')).toBeNull();
    expect(dialog.querySelector('img')).toBeNull();
  });

  it('wallet: the address comes with a copy button', () => {
    renderModal([answer({ entryId: 47, entryType: T.CRYPTO_WALLET, entryTitle: 'Sua carteira', value: '0xABCDEF0123456789abcdef0123456789' })]);

    const dialog = screen.getByRole('dialog');
    expect(within(dialog).getByText('0xABCDEF0123456789abcdef0123456789')).toHaveClass('font-mono');
    expect(within(dialog).getByRole('button', { name: 'participantList.answers.copyWallet' })).toBeInTheDocument();
  });
});

describe('clientService.getAnswers', () => {
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('reads GET api/Client/answers/{campaignId} with the auth header', async () => {
    const fetchMock = vi.fn().mockResolvedValue({
      ok: true,
      status: 200,
      json: async () => [answer({})],
      text: async () => '',
    } as unknown as Response);
    vi.stubGlobal('fetch', fetchMock);

    const result = await clientService.getAnswers(12);

    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toMatch(/\/api\/Client\/answers\/12$/);
    expect((init.headers as Record<string, string>)['Content-Type']).toBe('application/json');
    expect(result.sucesso).toBe(true);
    expect(result.answers).toEqual([answer({})]);
  });
});
