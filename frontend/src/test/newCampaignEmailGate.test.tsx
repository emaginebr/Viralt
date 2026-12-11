// Creating a campaign needs a confirmed e-mail: `/campaigns/new` is blocked (notice + re-send) while
// the organizer's e-mail is not confirmed, refreshes GET /me on mount, and the builder handles the
// API refusal 403 `EMAIL_NOT_CONFIRMED` (toast + GET /me, the form is kept).
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { toast } from 'sonner';
import CampaignBuilderPage from '../Pages/CampaignBuilderPage';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ApiError } from '../Services/apiHelpers';
import { campaignService } from '../Services/campaignService';
import type { ReviewPending } from '../Pages/CampaignBuilderPage/formState';
import type { AuthActionResult } from '../types/auth';
import type { EmailSendOutcome } from '../types/campaignEntry';

// react-i18next: t() returns the key, with the interpolation values (stable function).
vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
});

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

const mocks = vi.hoisted(() => ({
  campaign: { getCampaignById: vi.fn(), getCampaignFull: vi.fn(), insertCampaign: vi.fn(), updateCampaign: vi.fn() },
  prize: { listByCampaign: vi.fn(), getPrizeById: vi.fn(), insertPrize: vi.fn(), updatePrize: vi.fn(), deletePrize: vi.fn() },
  entry: {
    listEntryMethods: vi.fn(), insertEntryMethod: vi.fn(), updateEntryMethod: vi.fn(),
    reorderEntryMethods: vi.fn(), deleteEntryMethod: vi.fn(),
  },
  auth: {
    isAuthenticated: true,
    emailConfirmed: false,
    user: { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: false as boolean | undefined },
    resendConfirmation: vi.fn(),
    loadProfile: vi.fn(),
  },
}));

vi.mock('../hooks/useCampaign', () => ({ useCampaign: () => mocks.campaign }));
vi.mock('../hooks/usePrize', () => ({ usePrize: () => mocks.prize }));
vi.mock('../hooks/useCampaignEntry', () => ({ useCampaignEntry: () => mocks.entry }));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => mocks.auth, default: () => mocks.auth }));
// Feature 014: one brand (auto-selected on a new campaign), stable object.
vi.mock('../hooks/useBrand', async () => {
  const { createBrandHookMock } = await import('./brandHookMock');
  const brand = createBrandHookMock();
  return { useBrand: () => brand, default: () => brand };
});

// The 403 test needs a publishable form: the review has no pendings.
vi.mock('../Pages/CampaignBuilderPage/formState', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../Pages/CampaignBuilderPage/formState')>()),
  getReviewPendings: (): ReviewPending[] => [],
}));

const ok: AuthActionResult = { sucesso: true, mensagem: null, erros: null, status: 200 };

const setConfirmed = (confirmed: boolean) => {
  mocks.auth.emailConfirmed = confirmed;
  mocks.auth.user = { ...mocks.auth.user, emailConfirmed: confirmed };
};

const page = () => (
  <MemoryRouter initialEntries={['/campaigns/new']}>
    <ConfirmProvider>
      <Routes>
        <Route path="/campaigns/new" element={<CampaignBuilderPage />} />
        <Route path="/campaigns" element={<p>campaigns list</p>} />
      </Routes>
    </ConfirmProvider>
  </MemoryRouter>
);

const NOTICE = 'campaignBuilder.emailRequired.title';
const RESEND = 'auth.confirmEmail.resend';

beforeEach(() => {
  vi.clearAllMocks();
  mocks.auth.isAuthenticated = true;
  setConfirmed(false);
  mocks.auth.loadProfile.mockResolvedValue(ok);
});

describe('/campaigns/new without a confirmed e-mail', () => {
  it('shows the blocked notice with the account e-mail and no builder; reloads GET /me on mount', async () => {
    render(page());

    const notice = screen.getByRole('region', { name: NOTICE });
    expect(notice).toHaveTextContent('ana@example.com');
    expect(within(notice).getByRole('button', { name: RESEND })).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'campaignBuilder.newTitle' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'campaignBuilder.emailRequired.back' })).toHaveAttribute('href', '/campaigns');
    expect(screen.queryByRole('tab')).not.toBeInTheDocument();
    await waitFor(() => expect(mocks.auth.loadProfile).toHaveBeenCalledTimes(1));
  });

  it('re-sends the confirmation e-mail and shows the rate limit wait (429)', async () => {
    const user = userEvent.setup();
    mocks.auth.resendConfirmation.mockResolvedValue({
      ok: false, code: 'CONFIRMATION_RATE_LIMITED', retryAfterSeconds: 600,
    } satisfies EmailSendOutcome);
    render(page());

    await user.click(screen.getByRole('button', { name: RESEND }));

    expect(mocks.auth.resendConfirmation).toHaveBeenCalledTimes(1);
    const line = 'auth.errors.CONFIRMATION_RATE_LIMITED(time=auth.time.minutes(count=10))';
    expect((await screen.findAllByText(line)).length).toBeGreaterThan(0);
    expect(screen.getByRole('button', { name: RESEND })).toHaveAttribute('aria-disabled', 'true');
  });

  it('"Já confirmei" reloads GET /me; still unconfirmed says so', async () => {
    const user = userEvent.setup();
    render(page());
    await waitFor(() => expect(mocks.auth.loadProfile).toHaveBeenCalledTimes(1));

    await user.click(screen.getByRole('button', { name: 'campaignBuilder.emailRequired.checkAgain' }));

    expect(mocks.auth.loadProfile).toHaveBeenCalledTimes(2);
    expect(await screen.findByText('campaignBuilder.emailRequired.stillPending')).toBeInTheDocument();
    expect(screen.queryByRole('tab')).not.toBeInTheDocument();
  });

  it('opens the builder when GET /me says the e-mail was confirmed (e.g. in another tab)', async () => {
    mocks.auth.loadProfile.mockImplementation(async () => {
      setConfirmed(true);
      return ok;
    });
    render(page());

    expect(screen.getByRole('region', { name: NOTICE })).toBeInTheDocument();
    await waitFor(() => expect(screen.getAllByRole('tab')).toHaveLength(7));
    expect(screen.queryByRole('region', { name: NOTICE })).not.toBeInTheDocument();
  });
});

describe('/campaigns/new with a confirmed e-mail', () => {
  it('shows the builder, without the notice', async () => {
    setConfirmed(true);
    render(page());

    expect(screen.getAllByRole('tab')).toHaveLength(7);
    expect(screen.queryByRole('region', { name: NOTICE })).not.toBeInTheDocument();
    expect(screen.queryByRole('region', { name: 'auth.confirmEmail.bannerTitle' })).not.toBeInTheDocument();
    await waitFor(() => expect(mocks.auth.loadProfile).toHaveBeenCalledTimes(1));
  });

  it('403 EMAIL_NOT_CONFIRMED on save (stale session): toast, GET /me, form kept with the notice', async () => {
    const user = userEvent.setup();
    setConfirmed(true);
    const message = 'Confirme seu e-mail para criar campanhas.';
    mocks.campaign.insertCampaign.mockRejectedValue(new ApiError(403, message, null, 'EMAIL_NOT_CONFIRMED'));
    render(page());
    await waitFor(() => expect(mocks.auth.loadProfile).toHaveBeenCalledTimes(1));
    // The API knows better: the next GET /me answers "not confirmed".
    mocks.auth.loadProfile.mockImplementation(async () => {
      setConfirmed(false);
      return ok;
    });

    while (screen.queryByRole('button', { name: 'campaignBuilder.publish' }) === null) {
      await user.click(screen.getByRole('button', { name: /campaignBuilder\.nextStep/ }));
    }
    await user.click(screen.getByRole('button', { name: 'campaignBuilder.publish' }));
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'campaignBuilder.publish' }));

    await waitFor(() => expect(toast.error).toHaveBeenCalledWith(message));
    expect(mocks.auth.loadProfile).toHaveBeenCalledTimes(2);
    expect(mocks.entry.insertEntryMethod).not.toHaveBeenCalled();
    expect(mocks.prize.insertPrize).not.toHaveBeenCalled();
    // The form stays (nothing typed is lost) and the panel notice with "Reenviar" shows above it.
    expect(screen.getAllByRole('tab')).toHaveLength(7);
    expect(await screen.findByRole('region', { name: 'auth.confirmEmail.bannerTitle' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'campaignBuilder.publish' })).toBeEnabled();
  }, 15000);
});

describe('campaignService.insert', () => {
  it('turns the 403 EMAIL_NOT_CONFIRMED answer into an ApiError with the code and the message', async () => {
    const body = { sucesso: false, mensagem: 'Confirme seu e-mail para criar campanhas.', code: 'EMAIL_NOT_CONFIRMED' };
    const fetchMock = vi.spyOn(globalThis, 'fetch').mockResolvedValue({
      ok: false,
      status: 403,
      statusText: 'Forbidden',
      headers: new Headers({ 'Content-Type': 'application/json' }),
      json: async () => body,
      text: async () => JSON.stringify(body),
    } as unknown as Response);

    const error = await campaignService.insert({} as Parameters<typeof campaignService.insert>[0]).catch((err: unknown) => err);

    expect(error).toBeInstanceOf(ApiError);
    expect(error).toMatchObject({ status: 403, code: 'EMAIL_NOT_CONFIRMED', message: body.mensagem });
    fetchMock.mockRestore();
  });
});
