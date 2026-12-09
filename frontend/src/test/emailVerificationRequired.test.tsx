// T022 (US2, feature 010): campaign that requires a confirmed e-mail — `waitingEmail` state (rule
// 4b, only the "Confirmar e-mail" task stays open), the mandatory 50 that never blocks a participant
// without e-mail, the `inviteCapped` state and the public notice with "Reenviar link".
import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import EntryMethodCard from '../Components/EntryMethodCard';
import CampaignPageView, { type CampaignPageViewProps } from '../Components/CampaignPageView';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import {
  DONE_STATES, emailInviteLimit, getEntryMethodState, hasPendingMandatory, type EntryCompletionInput,
  type EntryMethodStateInput,
} from '../Services/entryMethodState';
import type { CampaignInfo } from '../types/campaign';
import type { EntryMethodData } from '../types/campaignEntry';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
});

const T = ENTRY_ACTION_TYPE;
const NOW = Date.UTC(2026, 11, 7, 15, 0, 0);

const task = (entryType: number, overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: entryType,
  title: `Tarefa ${entryType}`,
  description: null,
  points: 2,
  entryType,
  icon: null,
  url: entryType === T.INSTAGRAM_FOLLOW ? 'https://instagram.com/viralt' : null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  ...overrides,
});

const stateOf = (entry: EntryMethodData, overrides: Partial<EntryMethodStateInput> = {}) =>
  getEntryMethodState({
    entry,
    completions: [],
    totalPoints: 0,
    hasPendingMandatory: false,
    campaignOpen: true,
    timezone: 'America/Sao_Paulo',
    now: NOW,
    ...overrides,
  }).state;

const rows = (entryMethodId: number, count: number): EntryCompletionInput[] =>
  Array.from({ length: count }, (_, i) => ({ entryMethodId, completedAt: `2026-12-0${(i % 6) + 1}T10:00:00`, status: 1 }));

describe('entryMethodState: waitingEmail (rule 4b)', () => {
  it('every task but "Confirmar e-mail" waits while the e-mail is not confirmed', () => {
    expect(stateOf(task(T.INSTAGRAM_FOLLOW), { emailNotConfirmed: true })).toBe('waitingEmail');
    expect(stateOf(task(T.SURVEY), { emailNotConfirmed: true })).toBe('waitingEmail');
    expect(stateOf(task(T.EMAIL_INVITE), { emailNotConfirmed: true })).toBe('waitingEmail');
    expect(stateOf(task(T.CONFIRM_EMAIL), { emailNotConfirmed: true })).toBe('available');
    expect(stateOf(task(T.INSTAGRAM_FOLLOW))).toBe('available');
  });

  it('comes right after "closed" and before waitingMandatory/locked', () => {
    expect(stateOf(task(T.INSTAGRAM_FOLLOW), { emailNotConfirmed: true, campaignOpen: false })).toBe('closed');
    expect(stateOf(task(T.INSTAGRAM_FOLLOW), { emailNotConfirmed: true, hasPendingMandatory: true })).toBe('waitingEmail');
    expect(stateOf(task(T.INSTAGRAM_FOLLOW, { unlockAfterPoints: 10 }), { emailNotConfirmed: true })).toBe('waitingEmail');
  });

  it('a mandatory "Confirmar e-mail" does not block a participant without e-mail', () => {
    const entries = [task(T.CONFIRM_EMAIL, { mandatory: true }), task(T.INSTAGRAM_FOLLOW)];
    expect(hasPendingMandatory(entries, [])).toBe(true);
    expect(hasPendingMandatory(entries, [], { participantHasEmail: true })).toBe(true);
    expect(hasPendingMandatory(entries, [], { participantHasEmail: false })).toBe(false);
    // Another mandatory task still blocks.
    const withOther = [...entries, task(T.SURVEY, { mandatory: true })];
    expect(hasPendingMandatory(withOther, [], { participantHasEmail: false })).toBe(true);
  });
});

describe('entryMethodState: inviteCapped (type 51)', () => {
  it('is never "done": capped by "Convites que pontuam" (empty = 20)', () => {
    expect(emailInviteLimit(null)).toBe(20);
    expect(emailInviteLimit(3)).toBe(3);
    const limited = task(T.EMAIL_INVITE, { referralLimit: 2 });
    expect(stateOf(limited, { completions: rows(51, 1) })).toBe('available');
    expect(stateOf(limited, { completions: rows(51, 2) })).toBe('inviteCapped');
    const open = task(T.EMAIL_INVITE, { referralLimit: null });
    expect(stateOf(open, { completions: rows(51, 19) })).toBe('available');
    expect(stateOf(open, { completions: rows(51, 20) })).toBe('inviteCapped');
    expect(DONE_STATES.has('inviteCapped')).toBe(true);
  });
});

describe('card in waitingEmail', () => {
  it('blocks the button with the CTA and explains the reason (no form)', () => {
    render(<EntryMethodCard entry={task(T.BONUS_FORM_FIELD, { entryLabel: 'Pergunta?' })} state="waitingEmail" joined mode="live" />);
    const button = screen.getByRole('button', { name: /entryActions\.bonusFormField\.cta/ });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(button).toHaveAccessibleDescription('entryMethod.state.waitingEmail');
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();
  });

  it('a participant without e-mail sees the EMAIL_REQUIRED reason instead', () => {
    render(<EntryMethodCard entry={task(T.INSTAGRAM_FOLLOW)} state="waitingEmail" joined mode="live" participantHasEmail={false} />);
    // Feature 011: an Instagram card also describes its button with the "O que fazer" block (§37.5).
    expect(screen.getByRole('button', { name: /entryActions\.instagramFollow\.cta/ }))
      .toHaveAccessibleDescription(/^instagram\.ask .*entryMethod\.errors\.EMAIL_REQUIRED$/);
  });
});

describe('public notice "Confirme seu e-mail para começar a ganhar pontos"', () => {
  const campaign = {
    campaignId: 1, slug: 'summer', title: 'Summer', description: '', startTime: null, endTime: null, status: 2,
    isPublished: true, requireEmailVerification: true, emailRequired: true, nameRequired: true, phoneRequired: false,
    totalParticipants: 0, termsUrl: null, youtubeUrl: '', topImage: '', topImageUrl: null, bgImage: '', bgImageUrl: null,
    timezone: 'America/Sao_Paulo',
  } as unknown as CampaignInfo;

  const renderView = (props: Partial<CampaignPageViewProps> = {}) => {
    const entries = [task(T.CONFIRM_EMAIL), task(T.INSTAGRAM_FOLLOW)];
    return render(
      <CampaignPageView
        mode="live"
        campaign={campaign}
        prizes={[]}
        entryMethods={entries}
        entryStates={new Map([
          [T.CONFIRM_EMAIL, { state: 'available', pointsMissing: 0 }],
          [T.INSTAGRAM_FOLLOW, { state: 'waitingEmail', pointsMissing: 0 }],
        ])}
        participant={{ registered: true, totalPoints: 0, completedCount: 0, referralLink: null }}
        leaderboard={[]}
        pendingMandatory={false}
        campaignOpen
        participantEmail="ana@example.com"
        emailVerified={false}
        {...props}
      />,
    );
  };

  it('shows the notice at the top of the tasks and re-sends the link', async () => {
    const user = userEvent.setup();
    const onSendConfirmation = vi.fn().mockResolvedValue({ ok: true });
    renderView({ onSendConfirmation });

    const notice = screen.getByRole('region', { name: 'confirmEmail.publicBannerTitle' });
    expect(within(notice).getByText('ana@example.com')).toBeInTheDocument();
    await user.click(within(notice).getByRole('button', { name: 'confirmEmail.publicResend' }));

    expect(onSendConfirmation).toHaveBeenCalledTimes(1);
    expect(await within(notice).findByText('confirmEmail.publicResent(email=ana@example.com)')).toBeInTheDocument();
    expect(within(notice).getByRole('button', { name: 'confirmEmail.publicResend' })).toHaveAttribute('aria-disabled', 'true');
    expect(within(notice).getByText('entryMethod.confirmEmail.wait(count=60)')).toBeInTheDocument();
    // The confirm-e-mail card stays normal; the other task waits. Feature 012: the page shows compact
    // rows, so each task is opened (one at a time) to reach its content.
    await user.click(screen.getByRole('button', { name: /^Tarefa 50\b/ }));
    expect(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.resendAfterSignup/ })).toBeInTheDocument();
    const waiting = screen.getByRole('button', { name: /^Tarefa 2\b/ });
    // The reason is on the row itself, before opening it.
    expect(waiting).toHaveTextContent('entryMethod.state.waitingEmail');
    await user.click(waiting);
    expect(screen.getByRole('button', { name: /entryActions\.instagramFollow\.cta/ })).toHaveAttribute('aria-disabled', 'true');
  });

  it('is not shown once confirmed, nor to a participant without e-mail', () => {
    const { unmount } = renderView({ emailVerified: true });
    expect(screen.queryByRole('region', { name: 'confirmEmail.publicBannerTitle' })).not.toBeInTheDocument();
    unmount();
    renderView({ participantHasEmail: false });
    expect(screen.queryByRole('region', { name: 'confirmEmail.publicBannerTitle' })).not.toBeInTheDocument();
  });
});
