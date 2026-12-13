// T021 (US1, feature 016): "/team" page — members with the brand matrix, invites (e-mail and link
// shown once), limit, remove/revoke/leave with confirmation and API codes. teamService is mocked.
import type { ReactNode } from 'react';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { toast } from 'sonner';
import TeamPage from '../Pages/TeamPage';
import { TeamProvider } from '../Contexts/TeamContext';
import { ConfirmProvider } from '../Components/ui/ConfirmModal';
import { ApiError } from '../Services/apiHelpers';
import type { Membership, MembershipListResult, TeamGetResult, TeamInvite, TeamMember } from '../types/team';

// react-i18next: real pt texts (nested keys + {{x}} interpolation).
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
  const plural = (key: string, options?: Record<string, unknown>): string => {
    if (options && typeof options.count === 'number') {
      const form = lookup(`${key}_${options.count === 1 ? 'one' : 'other'}`);
      if (!form.endsWith(options.count === 1 ? '_one' : '_other')) return form;
    }
    return lookup(key);
  };
  const t = (key: string, options?: Record<string, unknown>): string =>
    plural(key, options).replace(/\{\{(\w+)\}\}/g, (match: string, name: string) =>
      (options && name in options ? String(options[name]) : match));
  const i18n = { language: 'pt', resolvedLanguage: 'pt' };
  return {
    useTranslation: () => ({ t, i18n, ready: true }),
    Trans: ({ i18nKey }: { i18nKey: string; components?: Record<string, ReactNode> }) =>
      createElement(Fragment, null, t(i18nKey)),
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

const member = (overrides: Partial<TeamMember> = {}): TeamMember => ({
  userId: 9, name: 'Bia Souza', email: 'bia@example.com', joinedAt: '2026-12-01T12:00:00', writeBrandIds: [4], ...overrides,
});

const invite = (overrides: Partial<TeamInvite> = {}): TeamInvite => ({
  inviteId: 3, kind: 'email', email: 'caio@example.com', tokenPrefix: 'vrt_inv_abcd', status: 'pending',
  expiresAt: '2026-12-18T12:00:00', maxUses: null, useCount: 0, createdAt: '2026-12-11T12:00:00', ...overrides,
});

const team = (overrides: Partial<TeamGetResult> = {}): TeamGetResult => ({
  sucesso: true, mensagem: null, erros: null,
  members: [member()],
  invites: [invite(), invite({ inviteId: 4, kind: 'link', email: null, tokenPrefix: 'vrt_inv_wxyz', maxUses: 5, useCount: 2, status: 'expired' })],
  brands: [{ brandId: 4, name: 'Loja X', logoImageUrl: null }, { brandId: 5, name: 'Padaria Sol', logoImageUrl: null }],
  maxMembers: null,
  count: 1,
  teamIncluded: true,
  ...overrides,
});

const memberships = (teams: Membership[] = []): MembershipListResult => ({ sucesso: true, mensagem: null, erros: null, teams });

const renderPage = () =>
  render(
    <MemoryRouter>
      <TeamProvider>
        <ConfirmProvider>
          <TeamPage />
        </ConfirmProvider>
      </TeamProvider>
    </MemoryRouter>,
  );

beforeEach(() => {
  vi.clearAllMocks();
  serviceMock.getTeam.mockResolvedValue(team());
  serviceMock.listMemberships.mockResolvedValue(memberships());
});

describe('TeamPage — lists', () => {
  it('shows the usage, the members with their write summary and the invites (pending first)', async () => {
    renderPage();
    expect(await screen.findByRole('heading', { name: 'Bia Souza' })).toBeInTheDocument();
    expect(screen.getByText('bia@example.com')).toBeInTheDocument();
    expect(screen.getByText('1 de 2 marcas')).toBeInTheDocument();
    // Feature 017: no member limit on paid plans — "{n} membros", without a maximum.
    expect(document.getElementById('team-usage')).toHaveTextContent('1 membro');
    expect(document.getElementById('team-usage')).not.toHaveTextContent('/');

    const table = screen.getByRole('table');
    const rows = within(table).getAllByRole('row');
    expect(rows).toHaveLength(3);
    expect(within(rows[1]).getByText('caio@example.com')).toBeInTheDocument();
    expect(within(rows[1]).getByText('Pendente')).toBeInTheDocument();
    expect(within(rows[2]).getByText('Expirado')).toBeInTheDocument();
    expect(within(rows[2]).getByText('2/5')).toBeInTheDocument();
    // Only pending invites can be revoked.
    expect(within(table).getAllByRole('button', { name: /Revogar/ })).toHaveLength(1);
  });

  it('hides "Times de que você participa" without memberships and lists them otherwise', async () => {
    serviceMock.listMemberships.mockResolvedValue(memberships([
      { ownerUserId: 12, ownerName: 'Carla Mendes', joinedAt: '2026-11-02T12:00:00', writeBrandIds: [1, 2], ownerPlan: 'business', suspended: false },
    ]));
    renderPage();
    expect(await screen.findByText('Time de Carla Mendes')).toBeInTheDocument();
    expect(screen.getByText(/Pode editar em 2 marcas/)).toBeInTheDocument();
    expect(screen.getByText('Plano Business')).toBeInTheDocument();
    expect(screen.queryByText('Acesso suspenso')).not.toBeInTheDocument();
  });

  it('highlights a suspended membership (owner back on Free) and hides "Ver marcas"', async () => {
    serviceMock.listMemberships.mockResolvedValue(memberships([
      { ownerUserId: 12, ownerName: 'Carla Mendes', joinedAt: '2026-11-02T12:00:00', writeBrandIds: [], ownerPlan: 'free', suspended: true },
    ]));
    renderPage();
    expect(await screen.findByText('Acesso suspenso')).toBeInTheDocument();
    expect(screen.getByText('Plano Gratuito')).toBeInTheDocument();
    expect(screen.getByText(/O plano de Carla Mendes não inclui time no momento/)).toBeInTheDocument();
    expect(screen.queryByRole('link', { name: 'Ver marcas' })).not.toBeInTheDocument();
  });

  it('a failed team load shows the retry and hides the invite buttons', async () => {
    serviceMock.getTeam.mockRejectedValueOnce(new Error('boom'));
    renderPage();
    expect(await screen.findByText('Não foi possível carregar seu time.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Convidar por e-mail' })).not.toBeInTheDocument();

    serviceMock.getTeam.mockResolvedValue(team());
    await userEvent.setup().click(screen.getByRole('button', { name: 'Tentar de novo' }));
    expect(await screen.findByRole('heading', { name: 'Bia Souza' })).toBeInTheDocument();
  });

  it('Free plan without members: empty state with "Ver planos" and no invite buttons', async () => {
    serviceMock.getTeam.mockResolvedValue(team({ members: [], invites: [], count: 0, teamIncluded: false }));
    renderPage();
    expect(await screen.findByText('Time é dos planos pagos')).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Ver planos' })[0]).toHaveAttribute('href', '/account/plan');
    expect(screen.queryByRole('button', { name: 'Convidar por e-mail' })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Gerar link de convite' })).not.toBeInTheDocument();
  });

  it('Free plan with members (back to Free): warning, members kept, no invite buttons', async () => {
    serviceMock.getTeam.mockResolvedValue(team({ teamIncluded: false }));
    renderPage();
    expect(await screen.findByText('Seu membro está sem acesso enquanto a conta estiver no Gratuito.')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Bia Souza' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Ver planos' })).toHaveAttribute('href', '/account/plan');
    expect(screen.queryByRole('button', { name: 'Convidar por e-mail' })).not.toBeInTheDocument();
  });
});

describe('TeamPage — invites', () => {
  it('invites by e-mail and announces the re-send of a pending address', async () => {
    const user = userEvent.setup();
    serviceMock.inviteEmail.mockResolvedValue({
      sucesso: true, mensagem: null, erros: null, invite: invite({ inviteId: 7, email: 'caio@example.com' }),
    });
    renderPage();
    await user.click((await screen.findAllByRole('button', { name: 'Convidar por e-mail' }))[0]);
    const dialog = await screen.findByRole('dialog');
    await user.type(within(dialog).getByLabelText(/E-mail/), 'Caio@Example.com');
    await user.click(within(dialog).getByRole('button', { name: 'Enviar convite' }));

    await waitFor(() => expect(serviceMock.inviteEmail).toHaveBeenCalledWith('Caio@Example.com'));
    expect(toast.success).toHaveBeenCalledWith('Convite reenviado para Caio@Example.com. O anterior foi cancelado.');
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('validates the format before sending and maps ALREADY_MEMBER to the field', async () => {
    const user = userEvent.setup();
    serviceMock.inviteEmail.mockRejectedValue(new ApiError(400, 'x', null, 'ALREADY_MEMBER'));
    renderPage();
    await user.click((await screen.findAllByRole('button', { name: 'Convidar por e-mail' }))[0]);
    const dialog = await screen.findByRole('dialog');
    const field = within(dialog).getByLabelText(/E-mail/);

    await user.type(field, 'sem-arroba');
    await user.click(within(dialog).getByRole('button', { name: 'Enviar convite' }));
    expect(await within(dialog).findByText('Informe um e-mail válido.')).toBeInTheDocument();
    expect(serviceMock.inviteEmail).not.toHaveBeenCalled();

    await user.clear(field);
    await user.type(field, 'bia@example.com');
    await user.click(within(dialog).getByRole('button', { name: 'Enviar convite' }));
    expect(await within(dialog).findByText('Esta pessoa já faz parte do seu time.')).toBeInTheDocument();
  });

  it('403 PLAN_LIMIT_REACHED (limit: team) closes the modal and shows the plan toast', async () => {
    const user = userEvent.setup();
    serviceMock.inviteEmail.mockRejectedValue(new ApiError(
      403, 'O plano Gratuito não inclui time.', null, 'PLAN_LIMIT_REACHED', null, null,
      { limit: 'team', current: null, max: null, requiredPlan: 'basic' },
    ));
    renderPage();
    await user.click((await screen.findAllByRole('button', { name: 'Convidar por e-mail' }))[0]);
    const dialog = await screen.findByRole('dialog');
    await user.type(within(dialog).getByLabelText(/E-mail/), 'novo@example.com');
    await user.click(within(dialog).getByRole('button', { name: 'Enviar convite' }));
    await waitFor(() => expect(toast.warning).toHaveBeenCalledWith(
      'O plano Gratuito não inclui time.',
      expect.objectContaining({ action: expect.objectContaining({ label: 'Ver planos' }) }),
    ));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
  });

  it('TEAM_INVITE_LIMIT shows the team alert in the modal', async () => {
    const user = userEvent.setup();
    serviceMock.inviteEmail.mockRejectedValue(new ApiError(400, 'x', null, 'TEAM_INVITE_LIMIT'));
    renderPage();
    await user.click((await screen.findAllByRole('button', { name: 'Convidar por e-mail' }))[0]);
    const dialog = await screen.findByRole('dialog');
    await user.type(within(dialog).getByLabelText(/E-mail/), 'novo@example.com');
    await user.click(within(dialog).getByRole('button', { name: 'Enviar convite' }));
    expect(await within(dialog).findByText('Você enviou muitos convites agora. Tente de novo em alguns minutos.')).toBeInTheDocument();
  });

  it('generates a link: sends days/maxUses, shows the URL once and drops it on "Concluir"', async () => {
    const user = userEvent.setup();
    serviceMock.inviteLink.mockResolvedValue({
      sucesso: true, mensagem: null, erros: null,
      invite: invite({ inviteId: 8, kind: 'link', email: null, maxUses: 3 }),
      url: 'https://viralt.test/invite/vrt_inv_secret',
    });
    renderPage();
    await user.click((await screen.findAllByRole('button', { name: 'Gerar link de convite' }))[0]);
    const dialog = await screen.findByRole('dialog');
    await user.selectOptions(within(dialog).getByLabelText(/Validade/), '14');
    await user.click(within(dialog).getByLabelText(/Limitar o número de usos/));
    const uses = within(dialog).getByLabelText(/Número máximo de usos/);
    await user.clear(uses);
    await user.type(uses, '3');
    await user.click(within(dialog).getByRole('button', { name: 'Gerar link' }));

    expect(serviceMock.inviteLink).toHaveBeenCalledWith({ expiresInDays: 14, maxUses: 3 });
    expect(await within(dialog).findByDisplayValue('https://viralt.test/invite/vrt_inv_secret')).toBeInTheDocument();
    expect(within(dialog).getByText('Este link só será mostrado agora')).toBeInTheDocument();

    await user.click(within(dialog).getByRole('button', { name: 'Concluir' }));
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(screen.queryByDisplayValue('https://viralt.test/invite/vrt_inv_secret')).not.toBeInTheDocument();
    expect(serviceMock.getTeam).toHaveBeenCalledTimes(2);
  });

  it('refuses a use limit outside 1–100 before sending', async () => {
    const user = userEvent.setup();
    renderPage();
    await user.click((await screen.findAllByRole('button', { name: 'Gerar link de convite' }))[0]);
    const dialog = await screen.findByRole('dialog');
    await user.click(within(dialog).getByLabelText(/Limitar o número de usos/));
    const uses = within(dialog).getByLabelText(/Número máximo de usos/);
    await user.clear(uses);
    await user.type(uses, '101');
    await user.click(within(dialog).getByRole('button', { name: 'Gerar link' }));
    expect(await within(dialog).findByText('Informe um número entre 1 e 100.')).toBeInTheDocument();
    expect(serviceMock.inviteLink).not.toHaveBeenCalled();
  });

  it('revokes a pending invite after confirmation', async () => {
    const user = userEvent.setup();
    serviceMock.revokeInvite.mockResolvedValue({ sucesso: true, mensagem: null, erros: null });
    renderPage();
    const table = await screen.findByRole('table');
    await user.click(within(table).getByRole('button', { name: 'Revogar convite para caio@example.com' }));
    const confirm = await screen.findByRole('alertdialog');
    await user.click(within(confirm).getByRole('button', { name: 'Revogar convite' }));

    await waitFor(() => expect(serviceMock.revokeInvite).toHaveBeenCalledWith(3));
    expect(toast.success).toHaveBeenCalledWith('Convite revogado.');
    await waitFor(() => expect(within(screen.getByRole('table')).getByText('Revogado')).toBeInTheDocument());
  });
});

describe('TeamPage — members', () => {
  it('edits the permissions of a member (matrix) and saves only the changed list', async () => {
    const user = userEvent.setup();
    serviceMock.setPermissions.mockResolvedValue({
      sucesso: true, mensagem: null, erros: null, member: member({ writeBrandIds: [4, 5] }),
    });
    renderPage();
    const toggle = await screen.findByRole('button', { name: 'Editar permissões de Bia Souza' });
    expect(toggle).toHaveAttribute('aria-expanded', 'false');
    await user.click(toggle);
    expect(toggle).toHaveAttribute('aria-expanded', 'true');

    const group = screen.getByRole('group', { name: 'Marcas em que Bia Souza pode editar' });
    const save = within(group).getByRole('button', { name: 'Salvar permissões' });
    expect(save).toBeDisabled();
    expect(within(group).getByLabelText('Loja X: pode editar')).toBeChecked();

    await user.click(within(group).getByLabelText('Padaria Sol: pode editar'));
    expect(save).toBeEnabled();
    await user.click(save);

    await waitFor(() => expect(serviceMock.setPermissions).toHaveBeenCalledWith(9, [4, 5]));
    expect(toast.success).toHaveBeenCalledWith('Permissões de Bia Souza salvas.');
    await waitFor(() => expect(screen.getByText('Todas as marcas')).toBeInTheDocument());
  });

  it('"Selecionar todas" is tri-state', async () => {
    const user = userEvent.setup();
    renderPage();
    await user.click(await screen.findByRole('button', { name: 'Editar permissões de Bia Souza' }));
    const all = screen.getByLabelText('Selecionar todas');
    expect(all).toHaveAttribute('aria-checked', 'mixed');
    await user.click(all);
    expect(screen.getByLabelText('Padaria Sol: pode editar')).toBeChecked();
  });

  it('MEMBER_NOT_FOUND on save reloads the team', async () => {
    const user = userEvent.setup();
    serviceMock.setPermissions.mockRejectedValue(new ApiError(404, 'x', null, 'MEMBER_NOT_FOUND'));
    renderPage();
    await user.click(await screen.findByRole('button', { name: 'Editar permissões de Bia Souza' }));
    await user.click(screen.getByLabelText('Padaria Sol: pode editar'));
    await user.click(screen.getByRole('button', { name: 'Salvar permissões' }));

    await waitFor(() => expect(toast.error).toHaveBeenCalledWith('Esta pessoa não faz mais parte do time. A lista foi atualizada.'));
    expect(serviceMock.getTeam).toHaveBeenCalledTimes(2);
  });

  it('removes a member after confirmation', async () => {
    const user = userEvent.setup();
    serviceMock.removeMember.mockResolvedValue({ sucesso: true, mensagem: null, erros: null });
    renderPage();
    await user.click(await screen.findByRole('button', { name: 'Remover Bia Souza do time' }));
    const confirm = await screen.findByRole('alertdialog');
    expect(within(confirm).getByText('Remover Bia Souza do time?')).toBeInTheDocument();
    await user.click(within(confirm).getByRole('button', { name: 'Remover do time' }));

    await waitFor(() => expect(serviceMock.removeMember).toHaveBeenCalledWith(9));
    expect(toast.success).toHaveBeenCalledWith('Bia Souza saiu do time.');
    expect(await screen.findByText('Seu time ainda está vazio')).toBeInTheDocument();
  });

  it('leaves a team the user is a member of', async () => {
    const user = userEvent.setup();
    serviceMock.listMemberships.mockResolvedValue(memberships([
      { ownerUserId: 12, ownerName: 'Carla Mendes', joinedAt: '2026-11-02T12:00:00', writeBrandIds: [] },
    ]));
    serviceMock.leave.mockResolvedValue({ sucesso: true, mensagem: null, erros: null });
    renderPage();
    expect(await screen.findByText(/Só leitura/)).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Sair do time de Carla Mendes' }));
    const confirm = await screen.findByRole('alertdialog');
    await user.click(within(confirm).getByRole('button', { name: 'Sair do time' }));

    await waitFor(() => expect(serviceMock.leave).toHaveBeenCalledWith(12));
    expect(toast.success).toHaveBeenCalledWith('Você saiu do time de Carla Mendes.');
    await waitFor(() => expect(screen.queryByText('Time de Carla Mendes')).not.toBeInTheDocument());
  });
});
