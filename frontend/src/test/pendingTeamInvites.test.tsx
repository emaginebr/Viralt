// Feature 016 fix (B): panel notice of the team invites pending for the account e-mail
// (GET api/TeamInvite/pending + POST api/TeamInvite/accept-pending/{id}). teamService, useAuth and
// useBrand are mocked.
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { toast } from 'sonner';
import PendingTeamInvites, { DISMISSED_INVITES_KEY } from '../Components/PendingTeamInvites';
import { TeamProvider } from '../Contexts/TeamContext';
import { ApiError } from '../Services/apiHelpers';
import { getPendingInvite, savePendingInvite } from '../Services/pendingInvite';
import type { PendingInviteListResult, PendingTeamInvite } from '../types/team';

vi.mock('react-i18next', () => {
  const t = (key: string, options?: Record<string, unknown>): string => {
    const parts = Object.entries(options ?? {})
      .filter(([name]) => name !== 'defaultValue')
      .map(([name, value]) => `${name}=${String(value)}`);
    return parts.length > 0 ? `${key}(${parts.join(',')})` : key;
  };
  return { useTranslation: () => ({ t, i18n: { language: 'pt', resolvedLanguage: 'pt' }, ready: true }) };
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

const auth = vi.hoisted(() => ({
  isAuthenticated: true,
  emailConfirmed: true,
  user: { userId: 9, name: 'Bia Souza', email: 'bia@example.com', emailConfirmed: true } as
    { userId: number; name: string; email: string; emailConfirmed?: boolean } | null,
}));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => auth, default: () => auth }));

const brand = vi.hoisted(() => ({ loadBrands: vi.fn() }));
vi.mock('../hooks/useBrand', () => ({ useBrand: () => brand, default: () => brand }));

const invite = (overrides: Partial<PendingTeamInvite> = {}): PendingTeamInvite => ({
  inviteId: 41, ownerUserId: 12, ownerName: 'Carla Mendes', expiresAt: '2026-12-18T10:00:00', createdAt: '2026-12-11T10:00:00',
  ...overrides,
});

const listed = (...invites: PendingTeamInvite[]): PendingInviteListResult => ({ sucesso: true, mensagem: null, erros: null, invites });

const renderNotice = () =>
  render(
    <TeamProvider>
      <PendingTeamInvites />
      <main id="main" tabIndex={-1}><h1>Painel</h1></main>
    </TeamProvider>,
  );

beforeEach(() => {
  vi.clearAllMocks();
  window.localStorage.clear();
  window.sessionStorage.clear();
  auth.isAuthenticated = true;
  auth.emailConfirmed = true;
  auth.user = { userId: 9, name: 'Bia Souza', email: 'bia@example.com', emailConfirmed: true };
  serviceMock.listPendingInvites.mockResolvedValue(listed(invite()));
  serviceMock.listMemberships.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, memberships: [] });
  brand.loadBrands.mockResolvedValue(undefined);
});

describe('PendingTeamInvites', () => {
  it('shows each pending invite with accept and "Agora não"', async () => {
    serviceMock.listPendingInvites.mockResolvedValue(listed(invite(), invite({ inviteId: 42, ownerName: 'Davi Lima' })));
    renderNotice();
    const region = await screen.findByRole('region', { name: 'invite.pending.region' });
    expect(within(region).getByText('invite.pending.title(owner=Carla Mendes)')).toBeInTheDocument();
    expect(within(region).getByText('invite.pending.title(owner=Davi Lima)')).toBeInTheDocument();
    expect(within(region).getAllByRole('button', { name: 'invite.pending.accept' })).toHaveLength(2);
    expect(within(region).getByRole('button', { name: 'invite.pending.laterLabel(owner=Carla Mendes)' })).toBeInTheDocument();
    expect(serviceMock.listPendingInvites).toHaveBeenCalledTimes(1);
  });

  it('renders nothing and does not call the API for an unconfirmed e-mail', async () => {
    auth.emailConfirmed = false;
    auth.user = { userId: 9, name: 'Bia Souza', email: 'bia@example.com', emailConfirmed: false };
    renderNotice();
    await screen.findByRole('heading', { name: 'Painel' });
    expect(serviceMock.listPendingInvites).not.toHaveBeenCalled();
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
  });

  it('renders nothing without a session', async () => {
    auth.isAuthenticated = false;
    auth.user = null;
    renderNotice();
    await screen.findByRole('heading', { name: 'Painel' });
    expect(serviceMock.listPendingInvites).not.toHaveBeenCalled();
  });

  it('a failure to load keeps the panel working and shows nothing', async () => {
    serviceMock.listPendingInvites.mockRejectedValue(new Error('network'));
    renderNotice();
    await waitFor(() => expect(serviceMock.listPendingInvites).toHaveBeenCalled());
    expect(screen.getByRole('heading', { name: 'Painel' })).toBeInTheDocument();
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
    expect(toast.error).not.toHaveBeenCalled();
  });

  it('renders nothing for an empty list', async () => {
    serviceMock.listPendingInvites.mockResolvedValue(listed());
    renderNotice();
    await waitFor(() => expect(serviceMock.listPendingInvites).toHaveBeenCalled());
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
  });

  it('accepting joins the team, reloads memberships and brands and hides the notice', async () => {
    const user = userEvent.setup();
    savePendingInvite('vrt_inv_abc');
    serviceMock.acceptPendingInvite.mockResolvedValue({ sucesso: true, mensagem: null, erros: null, ownerUserId: 12, ownerName: 'Carla Mendes' });
    renderNotice();
    await user.click(await screen.findByRole('button', { name: 'invite.pending.accept' }));
    await waitFor(() => expect(screen.queryByRole('region')).not.toBeInTheDocument());
    expect(serviceMock.acceptPendingInvite).toHaveBeenCalledWith(41);
    expect(toast.success).toHaveBeenCalledWith('invite.accepted(owner=Carla Mendes)');
    await waitFor(() => expect(serviceMock.listMemberships).toHaveBeenCalled());
    expect(brand.loadBrands).toHaveBeenCalled();
    expect(getPendingInvite()).toBeNull();
  });

  it('"Agora não" hides the invite for the session without calling the API', async () => {
    const user = userEvent.setup();
    const { unmount } = renderNotice();
    await user.click(await screen.findByRole('button', { name: 'invite.pending.laterLabel(owner=Carla Mendes)' }));
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
    expect(serviceMock.acceptPendingInvite).not.toHaveBeenCalled();
    expect(window.sessionStorage.getItem(DISMISSED_INVITES_KEY)).toBe('[41]');
    unmount();

    // Same session (another panel page): still hidden.
    renderNotice();
    await waitFor(() => expect(serviceMock.listPendingInvites).toHaveBeenCalledTimes(2));
    expect(screen.queryByRole('region')).not.toBeInTheDocument();
  });

  it.each(['INVITE_INVALID', 'ALREADY_MEMBER', 'CANNOT_JOIN_OWN_TEAM', 'INVITE_EMAIL_MISMATCH'])(
    'refusal %s shows a message and removes the invite', async (code) => {
      const user = userEvent.setup();
      serviceMock.acceptPendingInvite.mockRejectedValue(new ApiError(400, 'x', null, code));
      renderNotice();
      await user.click(await screen.findByRole('button', { name: 'invite.pending.accept' }));
      await waitFor(() => expect(screen.queryByRole('region')).not.toBeInTheDocument());
      expect(code === 'ALREADY_MEMBER' ? toast.info : toast.error).toHaveBeenCalled();
    },
  );

  it('PLAN_LIMIT_REACHED keeps the invite (it works once the owner upgrades)', async () => {
    const user = userEvent.setup();
    serviceMock.acceptPendingInvite.mockRejectedValue(new ApiError(403, 'x', null, 'PLAN_LIMIT_REACHED'));
    renderNotice();
    await user.click(await screen.findByRole('button', { name: 'invite.pending.accept' }));
    await waitFor(() => expect(toast.error).toHaveBeenCalled());
    expect(screen.getByRole('region', { name: 'invite.pending.region' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'invite.pending.accept' })).toBeEnabled();
  });
});
