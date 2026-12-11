// T011 (US4, feature 016): unconfirmed account — RequireAuth sends every panel route (except the
// profile) to /account/confirm-email, the block page (re-send, "Já confirmei", fix e-mail, sign out)
// and the 403 EMAIL_NOT_CONFIRMED signal of the panel services.
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import RequireAuth, { isAllowedWhileUnconfirmed } from '../Components/RequireAuth';
import ConfirmAccountEmailPage from '../Pages/ConfirmAccountEmailPage';
import { ApiError, EMAIL_NOT_CONFIRMED_EVENT, panelError } from '../Services/apiHelpers';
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

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

interface AuthMock {
  isAuthenticated: boolean;
  emailConfirmed: boolean;
  user: { userId: number; name: string; email: string; emailConfirmed?: boolean } | null;
  confirmEmail: ReturnType<typeof vi.fn>;
  resendConfirmation: ReturnType<typeof vi.fn>;
  loadProfile: ReturnType<typeof vi.fn>;
  logout: ReturnType<typeof vi.fn>;
}

const auth: AuthMock = {
  isAuthenticated: true,
  emailConfirmed: false,
  user: null,
  confirmEmail: vi.fn(),
  resendConfirmation: vi.fn(),
  loadProfile: vi.fn(),
  logout: vi.fn(),
};
vi.mock('../hooks/useAuth', () => ({ useAuth: () => auth, default: () => auth }));

/** Shows where the router ended up. */
const Where = () => {
  const location = useLocation();
  return <p data-testid="where">{`${location.pathname}${location.search}`}</p>;
};

const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <Routes>
        <Route element={<RequireAuth />}>
          <Route path="/campaigns" element={<h1>Campanhas</h1>} />
          <Route path="/team" element={<h1>Time</h1>} />
          <Route path="/account/edit-account" element={<h1>Perfil</h1>} />
        </Route>
        <Route path="/account/confirm-email" element={<><ConfirmAccountEmailPage /><Where /></>} />
        <Route path="/account/login" element={<><h1>Login</h1><Where /></>} />
      </Routes>
    </MemoryRouter>,
  );

beforeEach(() => {
  vi.clearAllMocks();
  auth.isAuthenticated = true;
  auth.emailConfirmed = false;
  auth.user = { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: false };
  auth.loadProfile.mockResolvedValue({ sucesso: true });
});

describe('RequireAuth with an unconfirmed e-mail', () => {
  it('sends panel routes to /account/confirm-email with the returnUrl', async () => {
    renderAt('/team?x=1');
    expect(await screen.findByRole('heading', { level: 1, name: 'confirmGate.title' })).toBeInTheDocument();
    expect(screen.getByTestId('where')).toHaveTextContent(`/account/confirm-email?returnUrl=${encodeURIComponent('/team?x=1')}`);
    expect(screen.queryByRole('heading', { name: 'Time' })).not.toBeInTheDocument();
  });

  it('keeps /account/edit-account open (fix the e-mail)', () => {
    renderAt('/account/edit-account');
    expect(screen.getByRole('heading', { level: 1, name: 'Perfil' })).toBeInTheDocument();
    expect(isAllowedWhileUnconfirmed('/account/edit-account')).toBe(true);
    expect(isAllowedWhileUnconfirmed('/campaigns/new')).toBe(false);
  });

  it('a confirmed account opens the panel', () => {
    auth.emailConfirmed = true;
    auth.user = { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: true };
    renderAt('/campaigns');
    expect(screen.getByRole('heading', { level: 1, name: 'Campanhas' })).toBeInTheDocument();
  });

  it('a session without emailConfirmed (before feature 010) asks GET /me once and is not blocked', () => {
    auth.emailConfirmed = true;
    auth.user = { userId: 1, name: 'Ana', email: 'ana@example.com' };
    renderAt('/campaigns');
    expect(screen.getByRole('heading', { level: 1, name: 'Campanhas' })).toBeInTheDocument();
    expect(auth.loadProfile).toHaveBeenCalledTimes(1);
  });
});

describe('/account/confirm-email without code (block page)', () => {
  it('shows the account e-mail, the fix-e-mail link and the campaigns notice', () => {
    renderAt('/account/confirm-email');
    expect(screen.getByRole('heading', { level: 1, name: 'confirmGate.title' })).toBeInTheDocument();
    expect(screen.getByText('ana@example.com')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'confirmGate.fixEmail' })).toHaveAttribute('href', '/account/edit-account');
    expect(screen.getByText('confirmGate.campaignsLive')).toBeInTheDocument();
  });

  it('re-sends the link: success line and a countdown on the button', async () => {
    const user = userEvent.setup();
    auth.resendConfirmation.mockResolvedValue({ ok: true } satisfies EmailSendOutcome);
    renderAt('/account/confirm-email');
    await user.click(screen.getByRole('button', { name: 'confirmGate.resend' }));

    expect(auth.resendConfirmation).toHaveBeenCalledTimes(1);
    expect((await screen.findAllByText('confirmGate.resent(email=ana@example.com)')).length).toBeGreaterThan(0);
    const button = screen.getByRole('button', { name: 'confirmGate.resendIn(time=1:00)' });
    expect(button).toHaveAttribute('aria-disabled', 'true');
    await user.click(button);
    expect(auth.resendConfirmation).toHaveBeenCalledTimes(1);
  });

  it('429: "Você pediu vários e-mails seguidos"', async () => {
    const user = userEvent.setup();
    auth.resendConfirmation.mockResolvedValue({ ok: false, code: 'CONFIRMATION_RATE_LIMITED', retryAfterSeconds: 600 } satisfies EmailSendOutcome);
    renderAt('/account/confirm-email');
    await user.click(screen.getByRole('button', { name: 'confirmGate.resend' }));
    expect(await screen.findByText('confirmGate.tooMany')).toBeInTheDocument();
  });

  it('"Já confirmei" still unconfirmed: reloads /me and says so', async () => {
    const user = userEvent.setup();
    renderAt('/account/confirm-email');
    await user.click(screen.getByRole('button', { name: 'confirmGate.alreadyConfirmed' }));
    expect(auth.loadProfile).toHaveBeenCalled();
    expect(await screen.findByText('confirmGate.notYet')).toBeInTheDocument();
  });

  it('confirmed: goes to the returnUrl', async () => {
    auth.emailConfirmed = true;
    auth.user = { userId: 1, name: 'Ana', email: 'ana@example.com', emailConfirmed: true };
    renderAt(`/account/confirm-email?returnUrl=${encodeURIComponent('/campaigns')}`);
    expect(await screen.findByRole('heading', { level: 1, name: 'Campanhas' })).toBeInTheDocument();
  });

  it('"Sair" signs out and goes to the login', async () => {
    const user = userEvent.setup();
    renderAt('/account/confirm-email');
    await user.click(screen.getByRole('button', { name: 'confirmGate.logout' }));
    expect(auth.logout).toHaveBeenCalledTimes(1);
    expect(await screen.findByRole('heading', { level: 1, name: 'Login' })).toBeInTheDocument();
  });

  it('signed out: goes to the login', async () => {
    auth.isAuthenticated = false;
    auth.user = null;
    renderAt('/account/confirm-email');
    expect(await screen.findByRole('heading', { level: 1, name: 'Login' })).toBeInTheDocument();
  });

  it('with ?code= keeps the link confirmation flow', async () => {
    auth.confirmEmail.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, status: 200, code: null });
    renderAt('/account/confirm-email?code=abc');
    expect(await screen.findByRole('heading', { level: 1, name: 'confirmEmail.successTitle' })).toBeInTheDocument();
    expect(auth.confirmEmail).toHaveBeenCalledWith('abc');
  });
});

describe('panelError (403 EMAIL_NOT_CONFIRMED)', () => {
  it('notifies the AuthProvider only for the 403 EMAIL_NOT_CONFIRMED of a panel call', () => {
    const listener = vi.fn();
    window.addEventListener(EMAIL_NOT_CONFIRMED_EVENT, listener);
    try {
      const refused = new ApiError(403, 'x', null, 'EMAIL_NOT_CONFIRMED');
      expect(panelError(refused)).toBe(refused);
      expect(listener).toHaveBeenCalledTimes(1);

      panelError(new ApiError(403, 'x', null, 'ACCESS_WRITE_REQUIRED'));
      panelError(new ApiError(400, 'x', null, 'EMAIL_NOT_CONFIRMED'));
      panelError(new Error('network'));
      expect(listener).toHaveBeenCalledTimes(1);
    } finally {
      window.removeEventListener(EMAIL_NOT_CONFIRMED_EVENT, listener);
    }
  });
});

