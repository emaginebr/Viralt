// T032 (US2, feature 008): participant cards of the answer actions — question, secret code and
// wallet send `entryValue` and show the refusals inline; custom "Fiz"; calendar menu; preview.
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { MockInstance } from 'vitest';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import { ApiError } from '../Services/apiHelpers';
import type { EntryCompletionOutcome, EntryMethodData } from '../types/campaignEntry';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const entry = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 50,
  title: 'Responda e ganhe',
  description: null,
  points: 2,
  entryType: T.BONUS_FORM_FIELD,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  entryLabel: 'Qual seu sabor favorito?',
  instructions: null,
  eventStartAt: null,
  eventEndAt: null,
  ...overrides,
});

const campaign = { title: 'Café especial', endTime: '2026-12-31T23:00:00', timezone: 'America/Sao_Paulo', url: 'https://viralt.app/c/cafe' };

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(<EntryMethodCard entry={entry()} state="available" joined mode="live" campaign={campaign} {...props} />);

const submitButton = (): HTMLElement => screen.getByRole('button', { name: /^entryMethod\.answer\.submit/ });
const message = (): HTMLElement => document.getElementById('em-50-msg') as HTMLElement;

describe('answer cards (question, secret code, wallet)', () => {
  it('question: sends the answer as typed (entryValue)', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    // The question itself is the label of the field.
    const field = screen.getByLabelText('Qual seu sabor favorito?');
    await user.type(field, 'Morango ');
    await user.click(submitButton());

    expect(onComplete).toHaveBeenCalledWith(50, 'Morango ');
  });

  it('empty answer: local error in the live region, no request', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ onComplete });

    await user.click(submitButton());

    expect(onComplete).not.toHaveBeenCalled();
    expect(message()).toHaveAttribute('aria-live', 'assertive');
    expect(message()).toHaveTextContent('entryMethod.answer.answerEmpty');
    expect(screen.getByLabelText('Qual seu sabor favorito?')).toHaveAttribute('aria-invalid', 'true');
  });

  it('secret code: WRONG_CODE keeps the value, marks the field and announces the error', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: false, code: 'WRONG_CODE' } satisfies EntryCompletionOutcome);
    renderCard({
      entry: entry({ entryType: T.SECRET_CODE, entryLabel: null, instructions: 'Dito na live de sexta' }),
      onComplete,
    });

    // The organizer hint shows above the field; the code itself never comes to the client.
    expect(screen.getByText('Dito na live de sexta')).toBeInTheDocument();
    const field = screen.getByLabelText('entryMethod.answer.codeLabel');
    await user.type(field, 'errado');
    await user.click(submitButton());

    expect(onComplete).toHaveBeenCalledWith(50, 'errado');
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.WRONG_CODE'));
    expect(field).toHaveAttribute('aria-invalid', 'true');
    expect(field).toHaveValue('errado');
    expect(field).toHaveFocus();
  });

  it('secret code: TOO_MANY_ATTEMPTS shows the wait and blocks new attempts', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({
      ok: false, code: 'TOO_MANY_ATTEMPTS', retryAfterSeconds: 600,
    } satisfies EntryCompletionOutcome);
    renderCard({ entry: entry({ entryType: T.SECRET_CODE, entryLabel: null }), onComplete });

    await user.type(screen.getByLabelText('entryMethod.answer.codeLabel'), 'errado');
    await user.click(submitButton());

    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.TOO_MANY_ATTEMPTS'));
    expect(submitButton()).toHaveAttribute('aria-disabled', 'true');
    expect(screen.getByLabelText('entryMethod.answer.codeLabel')).not.toHaveAttribute('aria-invalid');

    await user.click(submitButton());
    await user.type(screen.getByLabelText('entryMethod.answer.codeLabel'), '{Enter}');
    expect(onComplete).toHaveBeenCalledTimes(1);
  });

  it('wallet: an invalid format is refused locally; the server INVALID_WALLET is shown too', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: false, code: 'INVALID_WALLET' } satisfies EntryCompletionOutcome);
    renderCard({ entry: entry({ entryType: T.CRYPTO_WALLET, entryLabel: 'Ethereum' }), onComplete });

    const field = screen.getByLabelText('entryMethod.answer.walletLabelNetwork');
    expect(field).toHaveAttribute('placeholder', '0x…');
    await user.type(field, 'abc');
    await user.click(submitButton());
    expect(onComplete).not.toHaveBeenCalled();
    expect(message()).toHaveTextContent('entryMethod.errors.INVALID_WALLET');

    await user.clear(field);
    await user.type(field, '0x52908400098527886E0F7030069857D2E4169EE7');
    await user.click(submitButton());
    expect(onComplete).toHaveBeenCalledWith(50, '0x52908400098527886E0F7030069857D2E4169EE7');
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.INVALID_WALLET'));
  });

  it('question: INVALID_ANSWER and network failures are shown inline', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn()
      .mockResolvedValueOnce({ ok: false, code: 'INVALID_ANSWER' } satisfies EntryCompletionOutcome)
      .mockResolvedValueOnce({ ok: false, network: true } satisfies EntryCompletionOutcome);
    renderCard({ onComplete });

    await user.type(screen.getByLabelText('Qual seu sabor favorito?'), 'Morango');
    await user.click(submitButton());
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.INVALID_ANSWER'));

    await user.click(submitButton());
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.network'));
  });

  it('HTTP 429 (rate limit `entry`) has its own inline message, distinct from a network failure', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn()
      .mockResolvedValueOnce({ ok: false, rateLimited: true } satisfies EntryCompletionOutcome)
      .mockRejectedValueOnce(new ApiError(429, 'Too Many Requests'))
      .mockRejectedValueOnce(new TypeError('Failed to fetch'));
    renderCard({ onComplete });

    const field = screen.getByLabelText('Qual seu sabor favorito?');
    await user.type(field, 'Morango');

    // Outcome from the page (publicService threw ApiError 429).
    await user.click(submitButton());
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.rateLimited'));
    expect(message()).toHaveAttribute('aria-live', 'assertive');
    expect(message()).not.toHaveTextContent('entryMethod.errors.network');
    expect(field).toHaveValue('Morango');

    // ApiError 429 thrown straight to the form.
    await user.click(submitButton());
    await waitFor(() => expect(onComplete).toHaveBeenCalledTimes(2));
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.rateLimited'));

    // A real network failure keeps the connection message.
    await user.click(submitButton());
    await waitFor(() => expect(message()).toHaveTextContent('entryMethod.errors.network'));
  });

  it('done: recap of the answer (question) and "Código aceito" without the code', () => {
    const { unmount } = renderCard({ state: 'done', completionValue: 'Morango' });
    expect(screen.getByText('entryMethod.answer.sentAnswerLabel')).toBeInTheDocument();
    expect(screen.getByText('Morango', { exact: false })).toBeInTheDocument();
    expect(screen.queryByRole('form')).not.toBeInTheDocument();
    unmount();

    renderCard({ entry: entry({ entryType: T.SECRET_CODE }), state: 'done', completionValue: 'VIRALT2026' });
    expect(screen.getByText('entryMethod.answer.codeAccepted')).toBeInTheDocument();
    expect(screen.queryByText(/VIRALT2026/)).not.toBeInTheDocument();
  });

  it('preview: the form shows (as if registered) with the field disabled, nothing is sent', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ mode: 'preview', joined: false, onComplete });

    const field = screen.getByLabelText('Qual seu sabor favorito?');
    expect(field).toBeDisabled();
    await user.click(submitButton());
    expect(onComplete).not.toHaveBeenCalled();
  });
});

describe('custom action ("Fiz")', () => {
  let openSpy: MockInstance<typeof window.open>;

  beforeEach(() => {
    openSpy = vi.spyOn(window, 'open').mockImplementation(() => null);
  });

  afterEach(() => {
    openSpy.mockRestore();
  });

  it('shows the instruction as text and "Fiz" opens the link, then credits', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({
      entry: entry({
        entryType: T.CREATE_YOUR_OWN, entryLabel: null, instructions: 'Marque dois amigos <b>agora</b>',
        url: 'https://www.instagram.com/p/123',
      }),
      onComplete,
    });

    expect(screen.getByText('entryMethod.custom.howTo')).toBeInTheDocument();
    // Plain text: the markup is not interpreted.
    expect(screen.getByText('Marque dois amigos <b>agora</b>')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.custom.opensHost')).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: /^entryActions\.createYourOwn\.cta/ }));
    expect(openSpy).toHaveBeenCalledWith('https://www.instagram.com/p/123', '_blank', 'noopener');
    expect(onComplete).toHaveBeenCalledWith(50);
  });

  it('without link, "Fiz" only credits', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ entry: entry({ entryType: T.CREATE_YOUR_OWN, instructions: 'Comente no post' }), onComplete });

    await user.click(screen.getByRole('button', { name: /^entryActions\.createYourOwn\.cta/ }));
    expect(openSpy).not.toHaveBeenCalled();
    expect(onComplete).toHaveBeenCalledWith(50);
  });
});

describe('calendar action', () => {
  let openSpy: MockInstance<typeof window.open>;

  beforeEach(() => {
    openSpy = vi.spyOn(window, 'open').mockImplementation(() => null);
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  const calendarEntry = entry({
    entryType: T.ADD_TO_CALENDAR, entryLabel: 'Live de lançamento',
    eventStartAt: '2026-12-20T22:00:00', eventEndAt: '2026-12-21T00:00:00',
  });

  const openMenu = async (user: ReturnType<typeof userEvent.setup>) => {
    const trigger = screen.getByRole('button', { name: /^entryActions\.addToCalendar\.cta/ });
    trigger.focus();
    await user.keyboard('{Enter}');
    return trigger;
  };

  it('shows the event and "Google Agenda" opens the TEMPLATE link, then credits', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ entry: calendarEntry, onComplete });

    expect(screen.getByText('Live de lançamento')).toBeInTheDocument();
    await openMenu(user);
    await user.click(await screen.findByRole('menuitem', { name: /entryMethod\.calendar\.google/ }));

    expect(openSpy).toHaveBeenCalledTimes(1);
    const [url, target] = openSpy.mock.calls[0] as [string, string];
    expect(url).toContain('https://calendar.google.com/calendar/render?action=TEMPLATE');
    expect(url).toContain('dates=20261220T220000Z/20261221T000000Z');
    expect(target).toBe('_blank');
    expect(onComplete).toHaveBeenCalledWith(50);
  });

  it('non-modal menu: the page stays exposed (no aria-hidden), focus on the first item, Escape returns to the button', async () => {
    const user = userEvent.setup();
    render(
      <>
        <a href="#rules">Regulamento</a>
        <EntryMethodCard entry={calendarEntry} state="available" joined mode="live" campaign={campaign} onComplete={vi.fn()} />
      </>,
    );

    const trigger = await openMenu(user);
    const items = await screen.findAllByRole('menuitem');
    await waitFor(() => expect(items[0]).toHaveFocus());
    // Modal Radix would set aria-hidden on the rest of the page while its links stay focusable.
    const outsideLink = screen.getByRole('link', { name: 'Regulamento' });
    expect(outsideLink.closest('[aria-hidden="true"]')).toBeNull();

    await user.keyboard('{Escape}');
    await waitFor(() => expect(screen.queryByRole('menu')).not.toBeInTheDocument());
    expect(trigger).toHaveFocus();
  });

  it('"Baixar arquivo (.ics)" downloads the event and credits', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    const createObjectURL = vi.fn(() => 'blob:ics');
    Object.defineProperty(URL, 'createObjectURL', { value: createObjectURL, configurable: true, writable: true });
    Object.defineProperty(URL, 'revokeObjectURL', { value: vi.fn(), configurable: true, writable: true });
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    renderCard({ entry: calendarEntry, onComplete });

    await openMenu(user);
    await user.click(await screen.findByRole('menuitem', { name: /entryMethod\.calendar\.ics/ }));

    expect(createObjectURL).toHaveBeenCalledTimes(1);
    expect(openSpy).not.toHaveBeenCalled();
    expect(onComplete).toHaveBeenCalledWith(50);
  });
});
