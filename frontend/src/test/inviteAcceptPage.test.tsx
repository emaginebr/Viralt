// T021 (US1, feature 016): public page "/invite/:token" — preview states, sign-in/sign-up coming
// back, unconfirmed e-mail, accept → /brands, refusals by code. teamService and useAuth are mocked.
import type { ReactNode } from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { toast } from 'sonner';
import InviteAcceptPage from '../Pages/InviteAcceptPage';
import { TeamProvider } from '../Contexts/TeamContext';
import { ApiError } from '../Services/apiHelpers';
import type { InvitePreview, InvitePreviewResult } from '../types/team';

vi.mock('react-i18next', async () => {
  const { createElement, Fragment } = await import('react');
  const translations = (await import('../../public/locales/pt/translation.json')).default as Record<string, unknown>;
  const lookup = (key: string): string => {
    const value = key.split('.').reduce<unknown>(
      (node, part) => (node && typeof node === 'object' ? (node as Record<string, unknown>)[part] : undefined),
      translations,
    );
    return typeof value === 'string' ? value : key;
  };
  const t = (key: string, options?: Record<string, unknown>): string =>
    lookup(key).replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
      (options && name in options ? String(options[name]) : match));
  const i18n = { language: 'pt', resolvedLanguage: 'pt' };
  return {
    useTranslation: () => ({ t, i18n, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string; children?: ReactNode }) => createElement(Fragment, null, t(i18nKey)),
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
  user: { userId: number; name: string; email: string; emailConfirmed?: boolean } | null;
  logout: ReturnType<typeof vi.fn>;
  loadProfile: ReturnType<typeof vi.fn>;
  resendConfirmation: ReturnType<typeof vi.fn>;
}

const auth: AuthMock = {
  isAuthenticated: false,
  emailConfirmed: true,
  user: null,
  logout: vi.fn(),
  loadProfile: vi.fn(),
  resendConfirmation: vi.fn(),
};
vi.mock('../hooks/useAuth', () => ({ useAuth: () => auth, default: () => auth }));

const TOKEN = 'vrt_inv_abc';

const preview = (overrides: Partial<InvitePreview> = {}): InvitePreviewResult => ({
  sucesso: true, mensagem: null, erros: null,
  preview: { ownerName: 'Carla Mendes', kind: 'email', emailHint: 'b***@example.com', status: 'pending', ...overrides },
});

const signIn = (confirmed = true): void => {
  auth.isAuthenticated = true;
  auth.emailConfirmed = confirmed;
  auth.user = { userId: 9, name: 'Bia Souza', email: 'bia@example.com', emailConfirmed: confirmed };
};

const renderPage = () =>
  render(
    <MemoryRouter initialEntries={[`/invite/${TOKEN}`]}>
      <TeamProvider>
        <Routes>
          <Route path="/invite/:token" element={<InviteAcceptPage />} />
          <Route path="/brands" element={<h1>Marcas</h1>} />
          <Route path="/account/login" element={<h1>Login</h1>} />
        </Routes>
      </TeamProvider>
    </MemoryRouter>,
  );

beforeEach(() => {
  vi.clearAllMocks();
  auth.isAuthenticated = false;
  auth.emailConfirmed = true;
  auth.user = null;
  auth.loadProfile.mockResolvedValue({ sucesso: true });
  serviceMock.getInvitePreview.mockResolvedValue(preview());
});

describe('InviteAcceptPage', () => {
  it('signed out: shows the owner and the masked e-mail, and sign-in/sign-up come back here', async () => {
    renderPage();
    expect(await screen.findByRole('heading', { level: 1, name: 'Carla Mendes convidou você para o time' })).toBeInTheDocument();
    expect(serviceMock.getInvitePreview).toHaveBeenCalledWith(TOKEN);
    expect(screen.getByText('Convite para b***@example.com')).toBeInTheDocument();

    const back = encodeURIComponent(`/invite/${TOKEN}`);
    expect(screen.getByRole('link', { name: 'Entrar para aceitar' })).toHaveAttribute('href', `/account/login?returnUrl=${back}`);
    expect(screen.getByRole('link', { name: 'Criar conta' })).toHaveAttribute('href', `/account/new-account?returnUrl=${back}`);
    expect(screen.queryByRole('button', { name: 'Aceitar convite' })).not.toBeInTheDocument();
  });

  it('404 INVITE_INVALID: "Convite inválido ou expirado"', async () => {
    serviceMock.getInvitePreview.mockRejectedValue(new ApiError(404, 'x', null, 'INVITE_INVALID'));
    renderPage();
    expect(await screen.findByRole('heading', { level: 1, name: 'Convite inválido ou expirado' })).toBeInTheDocument();
  });

  it.each([
    ['expired', 'Convite expirado'],
    ['revoked', 'Convite cancelado'],
    ['accepted', 'Este convite já foi usado'],
  ] as const)('status %s has its own state', async (status, title) => {
    serviceMock.getInvitePreview.mockResolvedValue(preview({ status }));
    renderPage();
    expect(await screen.findByRole('heading', { level: 1, name: title })).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Entrar para aceitar' })).not.toBeInTheDocument();
  });

  it('signed in, e-mail not confirmed: asks for the confirmation instead of accepting', async () => {
    signIn(false);
    auth.resendConfirmation.mockResolvedValue({ ok: true });
    const user = userEvent.setup();
    renderPage();
    expect(await screen.findByText('Confirme seu e-mail para aceitar')).toBeInTheDocument();
    expect(screen.getByText(/Enviamos um link para bia@example.com/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Aceitar convite' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Reenviar e-mail' }));
    expect(auth.resendConfirmation).toHaveBeenCalledTimes(1);
    expect(await screen.findByText('Enviamos um novo link de confirmação.')).toBeInTheDocument();
  });

  it('signed in and confirmed: accepts and goes to /brands', async () => {
    signIn();
    serviceMock.acceptInvite.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, ownerUserId: 12, ownerName: 'Carla Mendes' });
    const user = userEvent.setup();
    renderPage();
    expect(await screen.findByText('Você está entrando como Bia Souza (bia@example.com).')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Aceitar convite' }));

    await waitFor(() => expect(serviceMock.acceptInvite).toHaveBeenCalledWith(TOKEN));
    expect(toast.success).toHaveBeenCalledWith('Você agora faz parte do time de Carla Mendes.');
    expect(await screen.findByRole('heading', { level: 1, name: 'Marcas' })).toBeInTheDocument();
  });

  it('INVITE_EMAIL_MISMATCH: explains, hides "Aceitar" and offers to sign in with another account', async () => {
    signIn();
    serviceMock.acceptInvite.mockRejectedValue(new ApiError(400, 'x', null, 'INVITE_EMAIL_MISMATCH'));
    const user = userEvent.setup();
    renderPage();
    await user.click(await screen.findByRole('button', { name: 'Aceitar convite' }));

    expect(await screen.findByText('Este convite é para outro e-mail')).toBeInTheDocument();
    expect(screen.getByText(/Ele foi enviado para b\*\*\*@example.com/)).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Aceitar convite' })).not.toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Sair e entrar com outra conta' }));
    expect(auth.logout).toHaveBeenCalledTimes(1);
    expect(await screen.findByRole('heading', { level: 1, name: 'Login' })).toBeInTheDocument();
  });

  it('CANNOT_JOIN_OWN_TEAM links to the own team', async () => {
    signIn();
    serviceMock.acceptInvite.mockRejectedValue(new ApiError(400, 'x', null, 'CANNOT_JOIN_OWN_TEAM'));
    const user = userEvent.setup();
    renderPage();
    await user.click(await screen.findByRole('button', { name: 'Aceitar convite' }));
    expect(await screen.findByText('Este é o seu próprio time')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ir para o time' })).toHaveAttribute('href', '/team');
  });
});
