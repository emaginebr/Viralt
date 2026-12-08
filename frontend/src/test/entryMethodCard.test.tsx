// T036 (US2): participant's entry action card — states and the new tab opened in the click.
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import type { MockInstance } from 'vitest';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EntryMethodData } from '../types/campaignEntry';

// react-i18next: t() returns the key.
vi.mock('react-i18next', () => {
  const t = (key: string): string => key;
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const entry: EntryMethodData = {
  entryMethodId: 45,
  title: 'Visite nosso site',
  description: null,
  points: 3,
  entryType: ENTRY_ACTION_TYPE.VISIT_PAGE,
  icon: 'visit-page',
  url: 'https://example.com',
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
};

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(
    <EntryMethodCard entry={entry} state="available" joined mode="live" {...props} />,
  );

const actionButton = (): HTMLElement => screen.getByRole('button', { name: /^entryActions\.visitPage\.cta|^entryMethod\.state/ });

describe('EntryMethodCard', () => {
  let openSpy: MockInstance<typeof window.open>;

  beforeEach(() => {
    openSpy = vi.spyOn(window, 'open').mockImplementation(() => null);
  });

  afterEach(() => {
    openSpy.mockRestore();
  });

  it('available: opens the URL in the click itself, then credits', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ onComplete });

    await user.click(actionButton());

    expect(openSpy).toHaveBeenCalledWith('https://example.com', '_blank', 'noopener');
    expect(onComplete).toHaveBeenCalledWith(45);
    expect(openSpy.mock.invocationCallOrder[0]).toBeLessThan(onComplete.mock.invocationCallOrder[0]);
    expect(actionButton()).not.toHaveAttribute('aria-disabled');
    expect(actionButton()).toHaveAccessibleName(/shared\.opensNewTab/);
  });

  it('visitor not registered: asks to join first and does not open the URL', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    const onJoinFirst = vi.fn();
    renderCard({ joined: false, onComplete, onJoinFirst });

    expect(screen.getByText('entryMethod.joinFirst')).toBeInTheDocument();
    await user.click(actionButton());

    expect(onJoinFirst).toHaveBeenCalledTimes(1);
    expect(onComplete).not.toHaveBeenCalled();
    expect(openSpy).not.toHaveBeenCalled();
  });

  it.each([
    ['done', 'entryMethod.state.done', null],
    ['doneToday', 'entryMethod.state.doneToday', 'entryMethod.state.doneTodayHint'],
    ['locked', 'entryActions.visitPage.cta', 'entryMethod.state.locked'],
    ['waitingMandatory', 'entryActions.visitPage.cta', 'entryMethod.state.waitingMandatory'],
    ['closed', 'entryActions.visitPage.cta', 'entryMethod.state.closed'],
  ] as const)('%s: aria-disabled, label and support text, no action', async (state, label, support) => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ state, pointsToUnlock: 2, onComplete });

    const button = screen.getByRole('button');
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).toHaveTextContent(label);
    if (support) {
      expect(screen.getByText(support)).toBeInTheDocument();
      expect(button.getAttribute('aria-describedby')).toBe('em-45-status');
    }

    await user.click(button);
    expect(onComplete).not.toHaveBeenCalled();
    expect(openSpy).not.toHaveBeenCalled();
  });

  it('mandatory and daily badges; a pending mandatory task asks to start with it', () => {
    renderCard({ entry: { ...entry, mandatory: true, daily: true } });

    expect(screen.getByText('entryMethod.state.mandatory')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.state.daily')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.state.startHere')).toBeInTheDocument();
  });

  it('loading: aria-busy, "registering" label and no second credit', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ loading: true, onComplete });

    const button = screen.getByRole('button');
    expect(button).toHaveAttribute('aria-busy', 'true');
    expect(button).toHaveTextContent('entryMethod.state.registering');
    await user.click(button);
    expect(onComplete).not.toHaveBeenCalled();
  });

  // T017 (feature 008): link actions use the platform CTA, icon and color.
  it('link action: platform CTA as the button text, platform tile color, opens the link', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    // Feature 011: Instagram left the link actions; TikTok is the platform example now.
    const tiktok: EntryMethodData = {
      ...entry, entryMethodId: 46, entryType: ENTRY_ACTION_TYPE.TIKTOK, title: 'Siga-nos', url: 'https://tiktok.com/@viralt',
    };
    const { container } = renderCard({ entry: tiktok, onComplete });

    const button = screen.getByRole('button', { name: /^entryActions\.tiktok\.cta/ });
    expect(button).toHaveTextContent('entryActions.tiktok.cta');
    expect(button).not.toHaveTextContent('entryActions.tiktok.name');
    // The CTA already names the platform: no "(TikTok)" in the accessible name.
    expect(button).not.toHaveAccessibleName(/\(entryActions\.tiktok\.name\)/);
    // Platform tile (inline brand color + hairline ring) instead of the neutral `bg-surface-2` one.
    const tile = container.querySelector('article span[aria-hidden="true"]') as HTMLElement;
    expect(tile).toHaveClass('ring-1');
    expect(tile).not.toHaveClass('bg-surface-2');

    await user.click(button);
    expect(openSpy).toHaveBeenCalledWith('https://tiktok.com/@viralt', '_blank', 'noopener');
    expect(onComplete).toHaveBeenCalledWith(46);
  });

  it('link action whose CTA does not name the platform adds it to the accessible name', () => {
    renderCard({ entry: { ...entry, entryType: ENTRY_ACTION_TYPE.YOUTUBE, url: 'https://youtube.com/@viralt' } });

    expect(screen.getByRole('button', { name: /^entryActions\.youtube\.cta \(entryActions\.youtube\.name\)/ }))
      .toBeInTheDocument();
  });

  it('preview: same look, inert (no window.open, no calls)', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn();
    renderCard({ mode: 'preview', onComplete });

    const button = actionButton();
    expect(button).not.toHaveAttribute('aria-disabled');
    await user.click(button);
    expect(openSpy).not.toHaveBeenCalled();
    expect(onComplete).not.toHaveBeenCalled();
  });
});
