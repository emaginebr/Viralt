// T020 (feature 012, US2): EntryMethodCard density="compact" — the row of the public page. The
// disclosure is a native button in the h3, the panel stays mounted (typed text survives), an error
// opens the task, and a link task is completed by the action on the row, exactly as before.
import { act, render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { MockInstance } from 'vitest';
import EntryMethodCard, { isCompactExpandable, type EntryMethodCardProps } from '../Components/EntryMethodCard';
import CampaignPageView, { type CampaignPageViewProps } from '../Components/CampaignPageView';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryMethodStateResult } from '../Services/entryMethodState';
import type { CampaignInfo } from '../types/campaign';
import type { EntryCompletionOutcome, EntryMethodData } from '../types/campaignEntry';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const task = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 45,
  title: 'Visite nosso site',
  description: null,
  points: 3,
  entryType: T.VISIT_PAGE,
  icon: null,
  url: 'https://example.com',
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  ...overrides,
});

const question = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => task({
  entryMethodId: 50,
  title: 'Responda e ganhe',
  entryType: T.BONUS_FORM_FIELD,
  url: null,
  entryLabel: 'Qual seu sabor favorito?',
  ...overrides,
});

const renderCompact = (props: Partial<EntryMethodCardProps> = {}) =>
  render(<EntryMethodCard entry={task()} state="available" joined mode="live" density="compact" {...props} />);

describe('EntryMethodCard density="compact"', () => {
  let openSpy: MockInstance<typeof window.open>;

  beforeEach(() => {
    openSpy = vi.spyOn(window, 'open').mockImplementation(() => null);
  });

  afterEach(() => {
    openSpy.mockRestore();
  });

  it('link task: the action on the row opens the URL in the click, then credits (same as before)', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCompact({ onComplete });

    // No disclosure for a link task without description: the row is a plain heading.
    expect(screen.queryByRole('button', { expanded: false })).not.toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 3 })).toHaveTextContent('Visite nosso site');

    const action = screen.getByRole('button', { name: /^entryActions\.visitPage\.cta/ });
    expect(action).toHaveAccessibleName(/entryMethod\.state\.actionDetails.*shared\.opensNewTab/);
    await user.click(action);

    expect(openSpy).toHaveBeenCalledWith('https://example.com', '_blank', 'noopener');
    expect(onComplete).toHaveBeenCalledWith(45);
    expect(openSpy.mock.invocationCallOrder[0]).toBeLessThan(onComplete.mock.invocationCallOrder[0]);
  });

  it('link task while crediting: aria-busy, "registering" and no second credit', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCompact({ loading: true, onComplete });

    const action = screen.getByRole('button');
    expect(action).toHaveAttribute('aria-busy', 'true');
    expect(action).toHaveTextContent('entryMethod.state.registering');
    await user.click(action);
    expect(onComplete).not.toHaveBeenCalled();
  });

  it('row state: points and badges; done shows "Concluída" instead of the points; lock reason on the row', () => {
    const { rerender } = renderCompact({ entry: task({ mandatory: true, daily: true }) });
    expect(screen.getByText('entryMethod.points')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.state.mandatory')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.state.daily')).toBeInTheDocument();

    rerender(<EntryMethodCard entry={task()} state="done" joined mode="live" density="compact" />);
    expect(screen.getByText('entryMethod.state.done')).toBeInTheDocument();
    expect(screen.queryByText('entryMethod.points')).not.toBeInTheDocument();
    expect(screen.queryByRole('button')).not.toBeInTheDocument();

    rerender(<EntryMethodCard entry={task({ daily: true })} state="doneToday" joined mode="live" density="compact" />);
    expect(screen.getByText('entryMethod.state.doneTodayRow')).toBeInTheDocument();

    rerender(<EntryMethodCard entry={task()} state="locked" pointsToUnlock={4} joined mode="live" density="compact" />);
    // Short reason on the row ("Faltam N pontos"); the long sentence stays in the panel.
    expect(screen.getByText('entryMethod.state.lockedRow')).toBeInTheDocument();
    expect(screen.queryByText('entryMethod.state.locked')).not.toBeInTheDocument();

    rerender(<EntryMethodCard entry={task()} state="waitingMandatory" joined mode="live" density="compact" />);
    expect(screen.getByText('entryMethod.state.waitingMandatoryRow')).toBeInTheDocument();
    // A visitor is not "waiting" yet: points only.
    rerender(<EntryMethodCard entry={task()} state="waitingMandatory" joined={false} mode="live" density="compact" />);
    expect(screen.queryByText('entryMethod.state.waitingMandatoryRow')).not.toBeInTheDocument();
    expect(screen.getByText('entryMethod.points')).toBeInTheDocument();
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
  });

  it('visitor: the row has no action and no disclosure', () => {
    render(
      <>
        <EntryMethodCard entry={task()} state="available" joined={false} mode="live" density="compact" />
        <EntryMethodCard entry={question()} state="available" joined={false} mode="live" density="compact" />
      </>,
    );
    expect(screen.queryAllByRole('button')).toHaveLength(0);
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
    expect(isCompactExpandable(question(), false)).toBe(false);
  });

  it('form task: native disclosure in the h3 (aria-expanded/aria-controls), closed on load, panel kept mounted', async () => {
    const user = userEvent.setup();
    renderCompact({ entry: question() });

    const heading = screen.getByRole('heading', { level: 3 });
    const toggle = within(heading).getByRole('button', { name: /Responda e ganhe/ });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    expect(toggle).toHaveAttribute('aria-controls', 'em-50-body');
    const panel = document.getElementById('em-50-body') as HTMLElement;
    expect(panel).not.toBeVisible();
    // Mounted but out of the accessibility tree while closed.
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
    expect(within(panel).getByLabelText('Qual seu sabor favorito?')).toBeInTheDocument();

    await user.click(toggle);
    expect(toggle).toHaveAttribute('aria-expanded', 'true');
    expect(panel).toBeVisible();
    expect(screen.getByRole('textbox', { name: 'Qual seu sabor favorito?' })).toBeInTheDocument();
    // Never a button inside a button: the disclosure holds no other control.
    expect(toggle.querySelector('button, a, input')).toBeNull();
  });

  it('the answer is sent as typed from the panel (same entryValue as the comfortable card)', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true } satisfies EntryCompletionOutcome);
    renderCompact({ entry: question(), onComplete });

    await user.click(screen.getByRole('button', { name: /Responda e ganhe/ }));
    await user.type(screen.getByLabelText('Qual seu sabor favorito?'), 'Morango ');
    await user.click(screen.getByRole('button', { name: /^entryMethod\.answer\.submit/ }));

    expect(onComplete).toHaveBeenCalledWith(50, 'Morango ');
  });

  it('an error that arrives while the task is closed opens it and shows the message', async () => {
    const user = userEvent.setup();
    let resolve: (outcome: EntryCompletionOutcome) => void = () => undefined;
    const onComplete = vi.fn(() => new Promise<EntryCompletionOutcome>((done) => { resolve = done; }));
    const code = question({ entryType: T.SECRET_CODE, entryLabel: null });
    renderCompact({ entry: code, onComplete });

    const toggle = screen.getByRole('button', { name: /Responda e ganhe/ });
    await user.click(toggle);
    await user.type(screen.getByLabelText('entryMethod.answer.codeLabel'), 'errado');
    await user.click(screen.getByRole('button', { name: /^entryMethod\.answer\.submit/ }));
    expect(onComplete).toHaveBeenCalledWith(50, 'errado');

    // The participant closes the task before the answer comes back.
    await user.click(toggle);
    expect(toggle).toHaveAttribute('aria-expanded', 'false');

    await act(async () => {
      resolve({ ok: false, code: 'WRONG_CODE' });
    });

    await waitFor(() => expect(toggle).toHaveAttribute('aria-expanded', 'true'));
    expect(document.getElementById('em-50-msg')).toHaveTextContent('entryMethod.errors.WRONG_CODE');
    expect(screen.getByLabelText('entryMethod.answer.codeLabel')).toHaveValue('errado');
  });

  it('controlled: expanded/onToggle/onRequestOpen come from the parent', async () => {
    const user = userEvent.setup();
    const onToggle = vi.fn();
    const onRequestOpen = vi.fn();
    const onComplete = vi.fn().mockResolvedValue({ ok: false, code: 'INVALID_ANSWER' } satisfies EntryCompletionOutcome);
    renderCompact({ entry: question(), expanded: true, onToggle, onRequestOpen, onComplete });

    // The open panel also names the task (submit button): take the disclosure by its heading.
    const toggle = document.getElementById('em-50-toggle') as HTMLElement;
    expect(toggle.closest('h3')).not.toBeNull();
    expect(toggle).toHaveAttribute('aria-expanded', 'true');
    await user.type(screen.getByLabelText('Qual seu sabor favorito?'), 'x');
    await user.click(screen.getByRole('button', { name: /^entryMethod\.answer\.submit/ }));
    await waitFor(() => expect(onRequestOpen).toHaveBeenCalledTimes(1));

    await user.click(toggle);
    expect(onToggle).toHaveBeenCalledTimes(1);
    // Controlled: the card does not close itself.
    expect(toggle).toHaveAttribute('aria-expanded', 'true');
  });

  it('a link task with a description opens it in the panel and keeps the action on the row', async () => {
    const user = userEvent.setup();
    renderCompact({ entry: task({ description: 'Leia o post fixado' }) });

    const toggle = screen.getByRole('button', { name: /Visite nosso site/ });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    expect(screen.getByRole('button', { name: /^entryActions\.visitPage\.cta/ })).toBeInTheDocument();
    await user.click(toggle);
    expect(screen.getByText('Leia o post fixado')).toBeVisible();
  });
});

describe('task list of the page (accordion)', () => {
  const campaign = {
    campaignId: 1, slug: 'cafe', title: 'Café', description: '', startTime: null, endTime: null, status: 2,
    isPublished: true, requireEmailVerification: false, emailRequired: true, nameRequired: true, phoneRequired: false,
    totalParticipants: 0, termsUrl: null, youtubeUrl: '', topImage: '', topImageUrl: null, bgImage: '', bgImageUrl: null,
    timezone: 'America/Sao_Paulo',
  } as unknown as CampaignInfo;

  const entries = [
    question({ entryMethodId: 1, title: 'Primeira pergunta', entryLabel: 'Pergunta 1' }),
    question({ entryMethodId: 2, title: 'Segunda pergunta', entryLabel: 'Pergunta 2' }),
    task({ entryMethodId: 3, title: 'Visite o site' }),
  ];

  const renderView = (props: Partial<CampaignPageViewProps> = {}) => render(
    <CampaignPageView
      mode="live"
      campaign={campaign}
      prizes={[]}
      entryMethods={entries}
      entryStates={new Map<number, EntryMethodStateResult>()}
      participant={{ registered: true, totalPoints: 0, completedCount: 0, referralLink: null }}
      leaderboard={[]}
      pendingMandatory={false}
      campaignOpen
      {...props}
    />,
  );

  it('nothing opens on load; one open at a time; what was typed survives switching tasks', async () => {
    const user = userEvent.setup();
    renderView();

    const first = screen.getByRole('button', { name: /Primeira pergunta/ });
    const second = screen.getByRole('button', { name: /Segunda pergunta/ });
    expect(first).toHaveAttribute('aria-expanded', 'false');
    expect(second).toHaveAttribute('aria-expanded', 'false');

    await user.click(first);
    await user.type(screen.getByLabelText('Pergunta 1'), 'Morango');
    await user.click(second);
    expect(first).toHaveAttribute('aria-expanded', 'false');
    expect(second).toHaveAttribute('aria-expanded', 'true');
    expect(screen.queryByRole('textbox', { name: 'Pergunta 1' })).not.toBeInTheDocument();

    await user.click(first);
    expect(second).toHaveAttribute('aria-expanded', 'false');
    expect(screen.getByRole('textbox', { name: 'Pergunta 1' })).toHaveValue('Morango');
  });
});
