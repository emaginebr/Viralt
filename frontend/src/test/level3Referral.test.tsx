// T017 (US1, feature 009): referral task — catalog, builder validation of the limit, participant
// state (counter, "Limite atingido") and the card (link, counter, locked, visitor not registered).
import { useState } from 'react';
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import EntriesStep from '../Pages/CampaignBuilderPage/steps/EntriesStep';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ENTRY_ACTION_TYPE, getEntryAction, isOnceOnlyEntryAction } from '../Services/entryActionCatalog';
import { validateEntryMethod } from '../Services/entryMethodValidation';
import { getEntryMethodState } from '../Services/entryMethodState';
import type { EntryMethodData, EntryMethodFormItem } from '../types/campaignEntry';

// react-i18next: t() returns the key (plus the count, to check the counter texts).
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string =>
    (options && 'count' in options ? `${key}:${String(options.count)}${'limit' in options ? `/${String(options.limit)}` : ''}` : key);
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
  };
});

const T = ENTRY_ACTION_TYPE;

const referral = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 30,
  title: 'Indique seus amigos',
  description: null,
  points: 3,
  entryType: T.REFER_A_FRIEND,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  referralLimit: 2,
  ...overrides,
});

const row = (id: number) => ({ entryMethodId: 30, completedAt: `2026-12-0${id}T12:00:00`, status: 1 });

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(
    <EntryMethodCard
      entry={referral()}
      state="available"
      joined
      mode="live"
      referralLink="https://viralt.app/c/cafe?ref=abc123"
      campaign={{ title: 'Café', endTime: null, timezone: 'America/Sao_Paulo', url: 'https://viralt.app/c/cafe' }}
      {...props}
    />,
  );

describe('referral catalog and validation', () => {
  it('enables type 3 as "referral", once only, with the limit field', () => {
    const action = getEntryAction(T.REFER_A_FRIEND);
    expect(action?.available).toBe(true);
    expect(action?.kind).toBe('referral');
    expect(action?.extraFields).toEqual(['referralLimit']);
    expect(isOnceOnlyEntryAction(T.REFER_A_FRIEND)).toBe(true);
  });

  it('accepts an empty limit or 1–1000 and refuses the rest', () => {
    const base: EntryMethodFormItem = {
      key: 'r', entryType: T.REFER_A_FRIEND, title: 'Indique', entries: 3, daily: false, mandatory: false,
      unlockAfterPoints: 0, targetUrl: '',
    };
    expect(validateEntryMethod({ ...base, referralLimit: null }).referralLimit).toBeUndefined();
    expect(validateEntryMethod({ ...base, referralLimit: 1 }).referralLimit).toBeUndefined();
    expect(validateEntryMethod({ ...base, referralLimit: 1000 }).referralLimit).toBeUndefined();
    expect(validateEntryMethod({ ...base, referralLimit: 0 }).referralLimit).toBe('referralLimitRange');
    expect(validateEntryMethod({ ...base, referralLimit: 1001 }).referralLimit).toBe('referralLimitRange');
    expect(validateEntryMethod({ ...base, referralLimit: 2.5 }).referralLimit).toBe('referralLimitRange');
    expect(validateEntryMethod({ ...base, referralLimit: Number.NaN }).referralLimit).toBe('referralLimitRange');
  });
});

describe('referral state', () => {
  const stateWith = (count: number, limit: number | null) => getEntryMethodState({
    entry: { entryMethodId: 30, daily: false, mandatory: false, unlockAfterPoints: 0, entryType: T.REFER_A_FRIEND, referralLimit: limit },
    completions: Array.from({ length: count }, (_, index) => row(index + 1)),
    totalPoints: count * 3,
    hasPendingMandatory: false,
    campaignOpen: true,
    timezone: 'America/Sao_Paulo',
    now: Date.parse('2026-12-06T12:00:00Z'),
  }).state;

  it('is never "done": it stays available until the limit', () => {
    expect(stateWith(0, 2)).toBe('available');
    expect(stateWith(1, 2)).toBe('available');
    expect(stateWith(5, null)).toBe('available');
  });

  it('turns "referralCapped" when the referrals reach the limit', () => {
    expect(stateWith(2, 2)).toBe('referralCapped');
    expect(stateWith(3, 2)).toBe('referralCapped');
  });
});

describe('referral card', () => {
  it('shows the link, Copiar, Compartilhar and the counter "N de M" (no complete button)', () => {
    const onComplete = vi.fn();
    renderCard({ completions: [row(1)], onComplete });

    expect(screen.getByLabelText('entryMethod.referral.linkLabel')).toHaveValue('https://viralt.app/c/cafe?ref=abc123');
    expect(screen.getByRole('button', { name: 'entryMethod.referral.copyName' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /entryMethod\.referral\.share/ })).toBeInTheDocument();
    expect(screen.getByText('entryMethod.referral.countLimit:1/2')).toBeInTheDocument();
    // Points badge "+3 por indicação".
    expect(screen.getByText('entryMethod.referral.pointsBadge:3')).toBeInTheDocument();
    expect(onComplete).not.toHaveBeenCalled();
  });

  it('copies the link and announces it politely', async () => {
    const user = userEvent.setup();
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    renderCard();

    await user.click(screen.getByRole('button', { name: 'entryMethod.referral.copyName' }));

    expect(writeText).toHaveBeenCalledWith('https://viralt.app/c/cafe?ref=abc123');
    expect(await screen.findByText('entryMethod.referral.copiedAnnounce')).toHaveAttribute('aria-live', 'polite');
    expect(screen.getByRole('button', { name: 'entryMethod.referral.copied' })).toBeInTheDocument();
  });

  it('"Limite atingido": done look, text in words and the link still there', () => {
    renderCard({ state: 'referralCapped', completions: [row(1), row(2)] });

    expect(screen.getByText('entryMethod.referral.capped')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.referral.cappedText')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.referral.countLimit:2/2')).toBeInTheDocument();
    expect(screen.getByLabelText('entryMethod.referral.linkLabel')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /entryMethod\.referral\.share/ })).not.toBeInTheDocument();
  });

  it('locked: no link, blocked button described by the locked note', () => {
    renderCard({ state: 'locked', pointsToUnlock: 2, entry: referral({ unlockAfterPoints: 4 }) });

    expect(screen.queryByLabelText('entryMethod.referral.linkLabel')).not.toBeInTheDocument();
    const button = screen.getByRole('button', { name: /entryActions\.referAFriend\.cta/ });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    const note = screen.getByText('entryMethod.referral.lockedNote');
    expect(button.getAttribute('aria-describedby')).toContain(note.parentElement?.id);
  });

  it('visitor not registered: "Indicar amigos" takes them to the sign-up', async () => {
    const user = userEvent.setup();
    const onJoinFirst = vi.fn();
    renderCard({ joined: false, referralLink: null, onJoinFirst });

    expect(screen.queryByLabelText('entryMethod.referral.linkLabel')).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /entryActions\.referAFriend\.cta/ }));
    expect(onJoinFirst).toHaveBeenCalled();
    expect(screen.getByText('entryMethod.joinFirst')).toBeInTheDocument();
  });

  it('preview: example link, inert (no clipboard call)', async () => {
    const user = userEvent.setup();
    const writeText = vi.fn().mockResolvedValue(undefined);
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    renderCard({ mode: 'preview', joined: false, referralLink: null });

    expect((screen.getByLabelText('entryMethod.referral.linkLabel') as HTMLInputElement).value).toContain('?ref=…');
    await user.click(screen.getByRole('button', { name: 'entryMethod.referral.copyName' }));
    expect(writeText).not.toHaveBeenCalled();
  });
});

describe('referral in the builder', () => {
  const Harness = ({ initial }: { initial: EntryMethodFormItem[] }) => {
    const [items, setItems] = useState(initial);
    return (
      <MemoryRouter>
        <ConfirmProvider>
          <EntriesStep items={items} onChange={setItems} />
        </ConfirmProvider>
      </MemoryRouter>
    );
  };

  const saved: EntryMethodFormItem = {
    key: 'r', entryType: T.REFER_A_FRIEND, title: 'Indique', entries: 3, daily: false, mandatory: false,
    unlockAfterPoints: 0, targetUrl: '', referralLimit: 5,
  };

  it('locks Diária and Obrigatória with the reason in text, and shows the limit in the summary', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[saved]} />);

    expect(screen.getByText(/campaignBuilder\.entries\.summaryReferralLimit:5/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.editNamed' }));

    const daily = screen.getByLabelText(/campaignBuilder\.entries\.fields\.daily/);
    expect(daily).toBeDisabled();
    expect(daily).toHaveAccessibleDescription('campaignBuilder.entries.fields.dailyLocked.referral');
    const mandatory = screen.getByLabelText(/campaignBuilder\.entries\.fields\.mandatory/);
    expect(mandatory).toBeDisabled();
    expect(mandatory).toHaveAccessibleDescription('campaignBuilder.entries.fields.mandatoryLocked.referral');
    expect(screen.getByLabelText(/campaignBuilder\.entries\.fields\.referralLimit/)).toHaveValue(5);
  });

  it('the picker shows "Já adicionada" for a second referral and does not add it', async () => {
    const user = userEvent.setup();
    render(<Harness initial={[saved]} />);

    await user.click(screen.getByRole('button', { name: 'campaignBuilder.entries.add' }));
    const dialog = await screen.findByRole('dialog');
    const option = within(dialog).getByRole('button', { name: /entryActions\.referAFriend\.name/ });
    expect(option).toHaveAttribute('aria-disabled', 'true');
    expect(within(option).getByText('campaignBuilder.entries.picker.alreadyAdded')).toBeInTheDocument();

    await user.click(option);
    expect(screen.getByRole('dialog')).toBeInTheDocument();
    // The page behind the modal is aria-hidden: count the task groups including hidden ones.
    expect(screen.getAllByRole('group', { name: /campaignBuilder\.entries\.actionsGroup/, hidden: true })).toHaveLength(1);
  });
});
