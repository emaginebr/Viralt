// T018 (US1, feature 010): "Confirmar e-mail" card (available, sent with the 60 s re-send, no e-mail,
// already confirmed, done) and the page /c/:slug/confirm-email (success with points, expired, one
// call under StrictMode, "Pedir novo link" with and without the participant token).
import { StrictMode } from 'react';
import { act, render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import EntryMethodCard, { type EntryMethodCardProps } from '../Components/EntryMethodCard';
import ConfirmParticipantEmailPage from '../Pages/ConfirmParticipantEmailPage';
import { publicService } from '../Services/publicService';
import { clearParticipantToken, saveParticipantToken } from '../Services/apiHelpers';
import { ENTRY_ACTION_TYPE } from '../Services/entryActionCatalog';
import type { EmailSendOutcome, EntryMethodData } from '../types/campaignEntry';
import type { CampaignInfo } from '../types/campaign';

// react-i18next: t() returns the key plus its options ("key(name=value,…)"), so the texts can be checked.
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
});

const confirmTask = (overrides: Partial<EntryMethodData> = {}): EntryMethodData => ({
  entryMethodId: 50,
  title: 'Confirme seu e-mail',
  description: null,
  points: 5,
  entryType: ENTRY_ACTION_TYPE.CONFIRM_EMAIL,
  icon: null,
  url: null,
  daily: false,
  mandatory: false,
  unlockAfterPoints: 0,
  sortOrder: 0,
  ...overrides,
});

const renderCard = (props: Partial<EntryMethodCardProps> = {}) =>
  render(<EntryMethodCard entry={confirmTask()} state="available" joined mode="live" {...props} />);

describe('"Confirmar e-mail" card', () => {
  afterEach(() => {
    vi.useRealTimers();
  });

  it('sends the link, shows "Enviado" with the 60 s countdown, focuses "Reenviar link" and re-sends after it', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true });
    const user = userEvent.setup({ advanceTimers: vi.advanceTimersByTime });
    const onSend = vi.fn().mockResolvedValue({ ok: true } satisfies EmailSendOutcome);
    renderCard({ participantEmail: 'ana@example.com', onSendConfirmation: onSend });

    expect(screen.getByText('entryMethod.confirmEmail.intro(email=ana@example.com)')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.send/ }));
    expect(onSend).toHaveBeenCalledTimes(1);

    const resend = await screen.findByRole('button', { name: 'entryMethod.confirmEmail.resend' });
    expect(resend).toHaveFocus();
    expect(resend).toHaveAttribute('aria-disabled', 'true');
    expect(screen.getByText('entryMethod.confirmEmail.sentLead(email=ana@example.com)')).toBeInTheDocument();
    const wait = screen.getByText('entryMethod.confirmEmail.wait(count=60)');
    // The visible number is not a live region; the polite region announces the send.
    expect(wait.closest('[aria-live]')).toBeNull();
    expect(screen.getByText('entryMethod.confirmEmail.announceSent(email=ana@example.com)'))
      .toHaveAttribute('aria-live', 'polite');

    // Blocked while waiting.
    await user.click(resend);
    expect(onSend).toHaveBeenCalledTimes(1);

    act(() => { vi.advanceTimersByTime(30_000); });
    expect(screen.getByText('entryMethod.confirmEmail.announceWait(count=30)')).toHaveAttribute('aria-live', 'polite');
    act(() => { vi.advanceTimersByTime(20_000); });
    expect(screen.getByText('entryMethod.confirmEmail.announceWait(count=10)')).toBeInTheDocument();
    act(() => { vi.advanceTimersByTime(10_000); });
    // "Você já pode reenviar o link." both in the line and in the announcement.
    expect(screen.getAllByText('entryMethod.confirmEmail.ready')).toHaveLength(2);
    expect(resend).not.toHaveAttribute('aria-disabled');

    await user.click(resend);
    expect(onSend).toHaveBeenCalledTimes(2);
    expect(await screen.findByText('entryMethod.confirmEmail.announceResent(email=ana@example.com)')).toBeInTheDocument();
    expect(screen.getByText('entryMethod.confirmEmail.wait(count=60)')).toBeInTheDocument();
  });

  it('CONFIRMATION_RATE_LIMITED waits the retryAfterSeconds of the server', async () => {
    const user = userEvent.setup();
    const onSend = vi.fn().mockResolvedValue({ ok: false, code: 'CONFIRMATION_RATE_LIMITED', retryAfterSeconds: 42 });
    renderCard({ onSendConfirmation: onSend });

    expect(screen.getByText('entryMethod.confirmEmail.introNoValue')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.send/ }));

    expect(await screen.findByText('entryMethod.confirmEmail.wait(count=42)')).toBeInTheDocument();
    expect(document.getElementById('em-50-msg'))
      .toHaveTextContent('entryMethod.errors.CONFIRMATION_RATE_LIMITED(time=auth.time.seconds(count=42))');
    expect(screen.getByRole('button', { name: 'entryMethod.confirmEmail.resend' })).toHaveAttribute('aria-disabled', 'true');
  });

  it('EMAIL_REQUIRED turns the card into "Sem e-mail" and tells the page', async () => {
    const user = userEvent.setup();
    const onEmailRequired = vi.fn();
    renderCard({ onSendConfirmation: vi.fn().mockResolvedValue({ ok: false, code: 'EMAIL_REQUIRED' }), onEmailRequired });

    await user.click(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.send/ }));

    const blocked = await screen.findByRole('button', { name: /entryActions\.confirmEmail\.cta/ });
    expect(blocked).toHaveAttribute('aria-disabled', 'true');
    expect(blocked).toHaveAccessibleDescription('entryMethod.errors.EMAIL_REQUIRED');
    expect(onEmailRequired).toHaveBeenCalled();
  });

  it('a participant known to have no e-mail sees "Sem e-mail" from the start', () => {
    renderCard({ participantHasEmail: false });
    expect(screen.getByRole('button', { name: /entryActions\.confirmEmail\.cta/ }))
      .toHaveAccessibleDescription('entryMethod.errors.EMAIL_REQUIRED');
    expect(screen.queryByRole('button', { name: /entryMethod\.confirmEmail\.send/ })).not.toBeInTheDocument();
  });

  it('campaign that requires the confirmation: the sign-up already sent the link', () => {
    renderCard({ requireEmailVerification: true });
    expect(screen.getByText('entryMethod.confirmEmail.sentOnSignup')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.resendAfterSignup/ })).toBeInTheDocument();
  });

  it('e-mail already confirmed: "Receber os pontos" credits the task through complete-entry', async () => {
    const user = userEvent.setup();
    const onComplete = vi.fn().mockResolvedValue({ ok: true });
    renderCard({ emailVerified: true, onComplete });

    expect(screen.getByText('entryMethod.confirmEmail.alreadyVerified')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.claim/ }));
    expect(onComplete).toHaveBeenCalledWith(50, null, {});
  });

  it('EMAIL_ALREADY_CONFIRMED reloads the participant state without an error', async () => {
    const user = userEvent.setup();
    const onEmailConfirmedElsewhere = vi.fn();
    renderCard({
      onSendConfirmation: vi.fn().mockResolvedValue({ ok: false, code: 'EMAIL_ALREADY_CONFIRMED' }),
      onEmailConfirmedElsewhere,
    });

    await user.click(screen.getByRole('button', { name: /^entryMethod\.confirmEmail\.send/ }));
    await waitFor(() => expect(onEmailConfirmedElsewhere).toHaveBeenCalled());
    expect(document.getElementById('em-50-msg')).toBeEmptyDOMElement();
  });

  it('done: "Concluída" + "E-mail confirmado."', () => {
    renderCard({ state: 'done' });
    expect(screen.getByRole('button', { name: 'entryMethod.state.done' })).toBeInTheDocument();
    expect(screen.getByText('entryMethod.confirmEmail.done')).toBeInTheDocument();
  });

  it('preview: "Disponível" without the e-mail and inert', () => {
    renderCard({ mode: 'preview', joined: false, participantEmail: 'ana@example.com' });
    expect(screen.getByText('entryMethod.confirmEmail.introNoValue')).toBeInTheDocument();
  });
});

describe('page /c/:slug/confirm-email', () => {
  const campaign = { campaignId: 1, slug: 'summer', title: 'Summer', themePrimaryColor: null, themeBgColor: null } as CampaignInfo;

  beforeEach(() => {
    vi.restoreAllMocks();
    localStorage.clear();
    vi.spyOn(publicService, 'getCampaign').mockResolvedValue(campaign);
  });

  const renderPage = (path: string) =>
    render(
      <StrictMode>
        <MemoryRouter initialEntries={[path]}>
          <Routes>
            <Route path="/c/:slug/confirm-email" element={<ConfirmParticipantEmailPage />} />
            <Route path="/c/:slug" element={<p>campaign page</p>} />
          </Routes>
        </MemoryRouter>
      </StrictMode>,
    );

  it('confirms once (StrictMode), shows the points and focuses the title', async () => {
    const confirm = vi.spyOn(publicService, 'confirmParticipantEmail').mockResolvedValue({
      sucesso: true, campaignSlug: 'summer', entriesEarned: 5, totalEntries: 12,
    });
    renderPage('/c/summer/confirm-email?code=abc');

    expect(screen.getByRole('status')).toHaveTextContent('confirmEmail.loading');
    const title = await screen.findByRole('heading', { level: 1, name: 'confirmEmail.successTitle' });
    await waitFor(() => expect(title).toHaveFocus());
    expect(confirm).toHaveBeenCalledTimes(1);
    expect(confirm).toHaveBeenCalledWith('abc');
    expect(await screen.findByText('confirmEmail.successPoints(count=5,earned=5,total=12,campaign=Summer)')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'confirmEmail.backToCampaign' })).toHaveAttribute('href', '/c/summer');
  });

  it('expired link: "Pedir novo link" sends right here when the token is on this device', async () => {
    const user = userEvent.setup();
    saveParticipantToken('summer', 'secret-tok');
    vi.spyOn(publicService, 'confirmParticipantEmail').mockResolvedValue({
      sucesso: false, code: 'CONFIRMATION_LINK_EXPIRED', campaignSlug: 'summer',
    });
    const send = vi.spyOn(publicService, 'sendConfirmation').mockResolvedValue({ sucesso: true });
    renderPage('/c/summer/confirm-email?code=old');

    expect(await screen.findByRole('heading', { level: 1, name: 'confirmEmail.expiredTitle' })).toBeInTheDocument();
    expect(screen.getByText('confirmEmail.expiredText')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'confirmEmail.requestNew' }));

    expect(send).toHaveBeenCalledWith('secret-tok');
    expect(await screen.findAllByText('confirmEmail.newSentNoValue')).not.toHaveLength(0);
    expect(screen.getByRole('button', { name: 'confirmEmail.requestNew' })).toHaveAttribute('aria-disabled', 'true');
    clearParticipantToken('summer');
  });

  it('without the token on this device, "Pedir novo link" goes to the campaign', async () => {
    const user = userEvent.setup();
    vi.spyOn(publicService, 'confirmParticipantEmail').mockResolvedValue({ sucesso: false, code: 'INVALID_CONFIRMATION_LINK' });
    const send = vi.spyOn(publicService, 'sendConfirmation');
    renderPage('/c/summer/confirm-email?code=bad');

    expect(await screen.findByRole('heading', { level: 1, name: 'confirmEmail.invalidTitle' })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'confirmEmail.requestNew' }));
    expect(await screen.findByText('campaign page')).toBeInTheDocument();
    expect(send).not.toHaveBeenCalled();
  });

  it('without a code: "Link inválido" and no call', async () => {
    const confirm = vi.spyOn(publicService, 'confirmParticipantEmail');
    renderPage('/c/summer/confirm-email');
    expect(await screen.findByRole('heading', { level: 1, name: 'confirmEmail.invalidTitle' })).toBeInTheDocument();
    expect(confirm).not.toHaveBeenCalled();
  });
});
