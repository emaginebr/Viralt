// Feature 016 fix (A): the team invite kept in this browser (`viralt:pendingInvite`) survives
// "Criar conta" + e-mail confirmation + login and brings the guest back to /invite/{token}.
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import InviteAcceptPage from '../Pages/InviteAcceptPage';
import LoginPage from '../Pages/LoginPage';
import ConfirmAccountEmailRoute from '../Pages/ConfirmAccountEmailPage';
import { TeamProvider } from '../Contexts/TeamContext';
import { ApiError } from '../Services/apiHelpers';
import {
  PENDING_INVITE_KEY, PENDING_INVITE_MAX_AGE_MS, afterAuthPath, clearPendingInvite, getPendingInvite, savePendingInvite,
} from '../Services/pendingInvite';
import type { InvitePreview, InvitePreviewResult } from '../types/team';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return {
    useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string }) => t(i18nKey),
  };
});

const serviceMock = vi.hoisted(() => ({
  getTeam: vi.fn(),
  inviteEmail: vi.fn(),
  inviteLink: vi.fn(),
  revokeInvite: vi.fn(),
  removeMember: vi.fn(),
  setPermissions: vi.fn(),
  listMemberships: vi.fn(),
  leave: vi.fn(),
  getInvitePreview: vi.fn(),
  acceptInvite: vi.fn(),
  listPendingInvites: vi.fn(),
  acceptPendingInvite: vi.fn(),
}));
vi.mock('../Services/teamService', () => ({
  teamService: serviceMock,
  default: class TeamServiceStub {},
}));

vi.mock('sonner', async (importOriginal) => ({
  ...(await importOriginal<typeof import('sonner')>()),
  toast: { success: vi.fn(), error: vi.fn(), info: vi.fn(), warning: vi.fn() },
}));

interface AuthMock {
  isAuthenticated: boolean;
  emailConfirmed: boolean;
  loading: boolean;
  user: { userId: number; name: string; email: string; emailConfirmed?: boolean } | null;
  login: ReturnType<typeof vi.fn>;
  logout: ReturnType<typeof vi.fn>;
  loadProfile: ReturnType<typeof vi.fn>;
  confirmEmail: ReturnType<typeof vi.fn>;
  resendConfirmation: ReturnType<typeof vi.fn>;
}

const auth: AuthMock = {
  isAuthenticated: false,
  emailConfirmed: true,
  loading: false,
  user: null,
  login: vi.fn(),
  logout: vi.fn(),
  loadProfile: vi.fn(),
  confirmEmail: vi.fn(),
  resendConfirmation: vi.fn(),
};
vi.mock('../hooks/useAuth', () => ({ useAuth: () => auth, default: () => auth }));

const TOKEN = 'vrt_inv_abc';
const INVITE_PATH = `/invite/${TOKEN}`;

const preview = (overrides: Partial<InvitePreview> = {}): InvitePreviewResult => ({
  sucesso: true, mensagem: null, erros: null,
  preview: { ownerName: 'Carla Mendes', kind: 'email', emailHint: 'b***@example.com', status: 'pending', ...overrides },
});

const signIn = (confirmed = true): void => {
  auth.isAuthenticated = true;
  auth.emailConfirmed = confirmed;
  auth.user = { userId: 9, name: 'Bia Souza', email: 'bia@example.com', emailConfirmed: confirmed };
};

const Where = () => {
  const location = useLocation();
  return <p data-testid="where">{`${location.pathname}${location.search}`}</p>;
};

const renderAt = (path: string) =>
  render(
    <MemoryRouter initialEntries={[path]}>
      <TeamProvider>
        <Routes>
          <Route path="/invite/:token" element={<><InviteAcceptPage /><Where /></>} />
          <Route path="/account/login" element={<LoginPage />} />
          <Route path="/account/confirm-email" element={<ConfirmAccountEmailRoute />} />
          <Route path="/brands" element={<h1>Marcas</h1>} />
          <Route path="/campaigns" element={<h1>Campanhas</h1>} />
          <Route path="/admin/dashboard" element={<h1>Dashboard</h1>} />
          <Route path="/" element={<h1>Home</h1>} />
        </Routes>
      </TeamProvider>
    </MemoryRouter>,
  );

beforeEach(() => {
  vi.clearAllMocks();
  window.localStorage.clear();
  auth.isAuthenticated = false;
  auth.emailConfirmed = true;
  auth.loading = false;
  auth.user = null;
  auth.loadProfile.mockResolvedValue({ sucesso: true });
  serviceMock.getInvitePreview.mockResolvedValue(preview());
});

describe('pendingInvite storage', () => {
  it('saves, reads and clears the token', () => {
    expect(getPendingInvite()).toBeNull();
    savePendingInvite(TOKEN);
    expect(getPendingInvite()).toBe(TOKEN);
    clearPendingInvite('another');
    expect(getPendingInvite()).toBe(TOKEN);
    clearPendingInvite(TOKEN);
    expect(getPendingInvite()).toBeNull();
  });

  it('drops a token older than 30 days and a corrupt value', () => {
    const now = Date.now();
    savePendingInvite(TOKEN, now - PENDING_INVITE_MAX_AGE_MS - 1000);
    expect(getPendingInvite(now)).toBeNull();
    expect(window.localStorage.getItem(PENDING_INVITE_KEY)).toBeNull();

    savePendingInvite(TOKEN, now - PENDING_INVITE_MAX_AGE_MS + 60_000);
    expect(getPendingInvite(now)).toBe(TOKEN);

    window.localStorage.setItem(PENDING_INVITE_KEY, '{not json');
    expect(getPendingInvite()).toBeNull();
    expect(window.localStorage.getItem(PENDING_INVITE_KEY)).toBeNull();
  });

  it('afterAuthPath prefers the stored invite', () => {
    expect(afterAuthPath('/campaigns')).toBe('/campaigns');
    savePendingInvite(TOKEN);
    expect(afterAuthPath('/campaigns')).toBe(INVITE_PATH);
    expect(afterAuthPath('/invite/other')).toBe('/invite/other');
  });
});

describe('InviteAcceptPage keeps the invite while it cannot be accepted', () => {
  it('signed out: stores the token', async () => {
    renderAt(INVITE_PATH);
    expect(await screen.findByRole('heading', { level: 1, name: 'invite.title(owner=Carla Mendes)' })).toBeInTheDocument();
    await waitFor(() => expect(getPendingInvite()).toBe(TOKEN));
  });

  it('signed in with the e-mail not confirmed: stores the token', async () => {
    signIn(false);
    renderAt(INVITE_PATH);
    expect(await screen.findByText('invite.unconfirmed.title')).toBeInTheDocument();
    expect(getPendingInvite()).toBe(TOKEN);
  });

  it('accepting clears the token', async () => {
    const user = userEvent.setup();
    savePendingInvite(TOKEN);
    signIn();
    serviceMock.acceptInvite.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, ownerUserId: 12, ownerName: 'Carla Mendes' });
    renderAt(INVITE_PATH);
    await user.click(await screen.findByRole('button', { name: 'invite.accept' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Marcas' })).toBeInTheDocument();
    expect(getPendingInvite()).toBeNull();
  });

  it.each(['ALREADY_MEMBER', 'CANNOT_JOIN_OWN_TEAM', 'INVITE_INVALID'])('refusal %s clears the token', async (code) => {
    const user = userEvent.setup();
    savePendingInvite(TOKEN);
    signIn();
    serviceMock.acceptInvite.mockRejectedValue(new ApiError(400, 'x', null, code));
    renderAt(INVITE_PATH);
    await user.click(await screen.findByRole('button', { name: 'invite.accept' }));
    await waitFor(() => expect(getPendingInvite()).toBeNull());
  });

  it('PLAN_LIMIT_REACHED (owner plan without team) keeps the token (works after the upgrade)', async () => {
    const user = userEvent.setup();
    savePendingInvite(TOKEN);
    signIn();
    serviceMock.acceptInvite.mockRejectedValue(new ApiError(
      403, 'x', null, 'PLAN_LIMIT_REACHED', null, null, { limit: 'team', current: null, max: null, requiredPlan: 'basic' },
    ));
    renderAt(INVITE_PATH);
    await user.click(await screen.findByRole('button', { name: 'invite.accept' }));
    expect(await screen.findByText('invite.errors.TEAM_NOT_INCLUDED.title')).toBeInTheDocument();
    expect(getPendingInvite()).toBe(TOKEN);
  });

  it('an invalid invite clears the token', async () => {
    savePendingInvite(TOKEN);
    serviceMock.getInvitePreview.mockRejectedValue(new ApiError(404, 'x', null, 'INVITE_INVALID'));
    renderAt(INVITE_PATH);
    expect(await screen.findByText('invite.state.invalidTitle')).toBeInTheDocument();
    expect(getPendingInvite()).toBeNull();
  });

  it.each(['expired', 'revoked', 'accepted'] as const)('a %s invite clears the token', async (status) => {
    savePendingInvite(TOKEN);
    serviceMock.getInvitePreview.mockResolvedValue(preview({ status }));
    renderAt(INVITE_PATH);
    await waitFor(() => expect(getPendingInvite()).toBeNull());
  });

  it('"Agora não" discards the token and leaves the page', async () => {
    const user = userEvent.setup();
    renderAt(INVITE_PATH);
    await user.click(await screen.findByRole('button', { name: 'invite.dismiss' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Home' })).toBeInTheDocument();
    expect(getPendingInvite()).toBeNull();
  });
});

describe('coming back to the stored invite', () => {
  it('login goes to the invite instead of the default target', async () => {
    const user = userEvent.setup();
    savePendingInvite(TOKEN);
    auth.login.mockImplementation(async () => {
      signIn(false);
      return { sucesso: true, mensagem: null, erros: null };
    });
    renderAt('/account/login');
    await user.type(document.getElementById('login-email') as HTMLInputElement, 'bia@example.com');
    await user.type(document.getElementById('login-password') as HTMLInputElement, 'Senha1234!');
    await user.click(screen.getByRole('button', { name: 'account.login.submit' }));
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent(INVITE_PATH));
  });

  it('login without a stored invite keeps the returnUrl', async () => {
    const user = userEvent.setup();
    auth.login.mockImplementation(async () => {
      signIn();
      return { sucesso: true, mensagem: null, erros: null };
    });
    renderAt(`/account/login?returnUrl=${encodeURIComponent('/campaigns')}`);
    await user.type(document.getElementById('login-email') as HTMLInputElement, 'bia@example.com');
    await user.type(document.getElementById('login-password') as HTMLInputElement, 'Senha1234!');
    await user.click(screen.getByRole('button', { name: 'account.login.submit' }));
    expect(await screen.findByRole('heading', { level: 1, name: 'Campanhas' })).toBeInTheDocument();
  });

  it('confirming the e-mail by the link (signed in) goes to the invite', async () => {
    savePendingInvite(TOKEN);
    signIn(false);
    auth.confirmEmail.mockImplementation(async () => {
      auth.emailConfirmed = true;
      return { sucesso: true, mensagem: null, erros: null, status: 200, code: null };
    });
    renderAt('/account/confirm-email?code=abc');
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent(INVITE_PATH));
    expect(auth.confirmEmail).toHaveBeenCalledWith('abc');
  });

  it('confirming the e-mail by the link without a stored invite stays on the result', async () => {
    signIn(false);
    auth.confirmEmail.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, status: 200, code: null });
    renderAt('/account/confirm-email?code=abc');
    expect(await screen.findByText('confirmEmail.successTitle')).toBeInTheDocument();
    expect(screen.queryByTestId('where')).not.toBeInTheDocument();
  });

  it('"Já confirmei" on the block page goes to the invite', async () => {
    const user = userEvent.setup();
    savePendingInvite(TOKEN);
    signIn(false);
    auth.loadProfile.mockImplementation(async () => {
      signIn(true);
      return { sucesso: true };
    });
    renderAt(`/account/confirm-email?returnUrl=${encodeURIComponent('/campaigns')}`);
    await user.click(screen.getByRole('button', { name: 'confirmGate.alreadyConfirmed' }));
    await waitFor(() => expect(screen.getByTestId('where')).toHaveTextContent(INVITE_PATH));
  });
});
