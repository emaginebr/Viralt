// T036 (US4, feature 010): panel notice "Confirme seu e-mail" (shows/hides, re-send, 429 with the
// wait), page /account/confirm-email (one call under StrictMode, signed in and signed out) and the
// `retryAfterSeconds` of the API errors.
import { StrictMode } from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import EmailConfirmationBanner from '../Components/EmailConfirmationBanner';
import ConfirmAccountEmailPage from '../Pages/ConfirmAccountEmailPage';
import { readApiError } from '../Services/apiHelpers';
import type { AuthActionResult } from '../types/auth';
import type { EmailSendOutcome } from '../types/campaignEntry';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
});

interface AuthMock {
  isAuthenticated: boolean;
  emailConfirmed: boolean;
  user: { userId: number; name: string; email: string; emailConfirmed?: boolean } | null;
  confirmEmail: ReturnType<typeof vi.fn>;
  resendConfirmation: ReturnType<typeof vi.fn>;
  loadProfile: ReturnType<typeof vi.fn>;
}

const auth: AuthMock = {
  isAuthenticated: true,
  emailConfirmed: false,
  user: { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: false },
  confirmEmail: vi.fn(),
  resendConfirmation: vi.fn(),
  loadProfile: vi.fn().mockResolvedValue({ sucesso: true }),
};
vi.mock('../hooks/useAuth', () => ({ useAuth: () => auth, default: () => auth }));

const success: AuthActionResult = { sucesso: true, mensagem: null, erros: null, status: 200, code: null };
const failure = (code: string): AuthActionResult => ({ sucesso: false, mensagem: code, erros: null, status: 400, code });

beforeEach(() => {
  auth.isAuthenticated = true;
  auth.emailConfirmed = false;
  auth.user = { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: false };
  auth.confirmEmail.mockReset();
  auth.resendConfirmation.mockReset();
});

describe('panel notice "Confirme seu e-mail"', () => {
  it('shows while the e-mail is not confirmed (with the address) and hides once confirmed', () => {
    const { rerender } = render(<EmailConfirmationBanner />);
    const region = screen.getByRole('region', { name: 'auth.confirmEmail.bannerTitle' });
    expect(region).toHaveTextContent('ana@example.com');
    expect(screen.queryByRole('button', { name: /close|fechar/i })).not.toBeInTheDocument();

    auth.emailConfirmed = true;
    rerender(<EmailConfirmationBanner />);
    expect(screen.queryByRole('region', { name: 'auth.confirmEmail.bannerTitle' })).not.toBeInTheDocument();
  });

  it('is not shown signed out', () => {
    auth.isAuthenticated = false;
    render(<EmailConfirmationBanner />);
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
  });

  it('re-sends: success line and 60 s wait without opacity on the focusable button', async () => {
    const user = userEvent.setup();
    auth.resendConfirmation.mockResolvedValue({ ok: true } satisfies EmailSendOutcome);
    render(<EmailConfirmationBanner />);

    const button = screen.getByRole('button', { name: 'auth.confirmEmail.resend' });
    await user.click(button);

    expect(auth.resendConfirmation).toHaveBeenCalledTimes(1);
    expect(await screen.findByText('auth.confirmEmail.resent')).toBeInTheDocument();
    expect(screen.getByText('auth.confirmEmail.wait(count=60)')).toBeInTheDocument();
    expect(button).toHaveAttribute('aria-disabled', 'true');
    expect(screen.getByText('auth.confirmEmail.announceSent')).toHaveAttribute('aria-live', 'polite');
    await user.click(button);
    expect(auth.resendConfirmation).toHaveBeenCalledTimes(1);
  });

  it('429: "Você já pediu vários links" with the time of retryAfterSeconds, blocked until then', async () => {
    const user = userEvent.setup();
    auth.resendConfirmation.mockResolvedValue({
      ok: false, code: 'CONFIRMATION_RATE_LIMITED', retryAfterSeconds: 600,
    } satisfies EmailSendOutcome);
    render(<EmailConfirmationBanner />);

    await user.click(screen.getByRole('button', { name: 'auth.confirmEmail.resend' }));

    const line = 'auth.errors.CONFIRMATION_RATE_LIMITED(time=auth.time.minutes(count=10))';
    expect((await screen.findAllByText(line)).length).toBeGreaterThan(0);
    expect(screen.getByText('auth.confirmEmail.availableIn(time=auth.time.minutes(count=10))')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'auth.confirmEmail.resend' })).toHaveAttribute('aria-disabled', 'true');
  });

  it('network failure: the error line, the button stays active', async () => {
    const user = userEvent.setup();
    auth.resendConfirmation.mockResolvedValue({ ok: false, network: true } satisfies EmailSendOutcome);
    render(<EmailConfirmationBanner />);

    await user.click(screen.getByRole('button', { name: 'auth.confirmEmail.resend' }));
    expect((await screen.findAllByText('auth.confirmEmail.resendFailed')).length).toBeGreaterThan(0);
    expect(screen.getByRole('button', { name: 'auth.confirmEmail.resend' })).not.toHaveAttribute('aria-disabled');
  });
});

describe('page /account/confirm-email', () => {
  const renderPage = (path: string) =>
    render(
      <StrictMode>
        <MemoryRouter initialEntries={[path]}>
          <Routes>
            <Route path="/account/confirm-email" element={<ConfirmAccountEmailPage />} />
          </Routes>
        </MemoryRouter>
      </StrictMode>,
    );

  it('confirms once, focuses the title and offers the panel (signed in)', async () => {
    auth.confirmEmail.mockResolvedValue(success);
    renderPage('/account/confirm-email?code=abc');

    const title = await screen.findByRole('heading', { level: 1, name: 'confirmEmail.successTitle' });
    await waitFor(() => expect(title).toHaveFocus());
    expect(auth.confirmEmail).toHaveBeenCalledTimes(1);
    expect(auth.confirmEmail).toHaveBeenCalledWith('abc');
    expect(screen.getByText('auth.confirmEmail.successLogged')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'auth.confirmEmail.goToPanel' })).toHaveAttribute('href', '/campaigns');
  });

  it('signed out: success offers "Entrar"', async () => {
    auth.isAuthenticated = false;
    auth.confirmEmail.mockResolvedValue(success);
    renderPage('/account/confirm-email?code=abc');

    expect(await screen.findByText('auth.confirmEmail.successGuest')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'auth.confirmEmail.login' })).toHaveAttribute('href', '/account/login');
  });

  it('expired, signed in: "Pedir novo link" calls resend-confirmation', async () => {
    const user = userEvent.setup();
    auth.confirmEmail.mockResolvedValue(failure('CONFIRMATION_LINK_EXPIRED'));
    auth.resendConfirmation.mockResolvedValue({ ok: true } satisfies EmailSendOutcome);
    renderPage('/account/confirm-email?code=old');

    expect(await screen.findByRole('heading', { level: 1, name: 'confirmEmail.expiredTitle' })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'confirmEmail.requestNew' }));
    expect(auth.resendConfirmation).toHaveBeenCalledTimes(1);
    expect((await screen.findAllByText('auth.confirmEmail.resent')).length).toBeGreaterThan(0);
  });

  it('expired, signed out: "Entrar para pedir um novo link" back to the panel', async () => {
    auth.isAuthenticated = false;
    auth.confirmEmail.mockResolvedValue(failure('CONFIRMATION_LINK_EXPIRED'));
    renderPage('/account/confirm-email?code=old');

    const link = await screen.findByRole('link', { name: 'auth.confirmEmail.loginToRequest' });
    expect(link).toHaveAttribute('href', `/account/login?returnUrl=${encodeURIComponent('/campaigns')}`);
    expect(screen.queryByRole('button', { name: 'confirmEmail.requestNew' })).not.toBeInTheDocument();
  });

  it('used link: "Este link já foi usado"', async () => {
    auth.confirmEmail.mockResolvedValue(failure('CONFIRMATION_LINK_USED'));
    renderPage('/account/confirm-email?code=used');
    expect(await screen.findByRole('heading', { level: 1, name: 'confirmEmail.usedTitle' })).toBeInTheDocument();
  });
});

describe('readApiError: retryAfterSeconds (feature 010)', () => {
  const response = (status: number, body: string, retryAfter: string | null = null): Response =>
    ({
      ok: false,
      status,
      statusText: 'Too Many Requests',
      headers: new Headers(retryAfter ? { 'Retry-After': retryAfter } : {}),
      text: async () => body,
    }) as unknown as Response;

  it('reads the body value, or the Retry-After header', async () => {
    const fromBody = await readApiError(response(429, JSON.stringify({ code: 'CONFIRMATION_RATE_LIMITED', retryAfterSeconds: 42 })));
    expect(fromBody.code).toBe('CONFIRMATION_RATE_LIMITED');
    expect(fromBody.retryAfterSeconds).toBe(42);

    const fromHeader = await readApiError(response(429, '', '30'));
    expect(fromHeader.retryAfterSeconds).toBe(30);

    const none = await readApiError(response(400, JSON.stringify({ code: 'EMAIL_ALREADY_CONFIRMED', mensagem: 'x' })));
    expect(none.retryAfterSeconds).toBeNull();
  });
});
