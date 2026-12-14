// T037 (feature 018, US3 + US4, docs/design/dashboard.md): welcome, billing alert, plan limits
// ("1 de 1" at the limit, "Ilimitado"), feature availability with the first plan of the catalog,
// period change calling the service, empty account and a partial error that keeps the plan blocks.
import { fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import DashboardPage from '../Pages/DashboardPage';
import { FALLBACK_PLANS, type SubscriptionInfo } from '../types/billing';
import type { DashboardOverview } from '../types/dashboard';

vi.mock('react-i18next', () => import('./ptI18nMock'));

const { getOverview } = vi.hoisted(() => ({ getOverview: vi.fn() }));
vi.mock('../Services/dashboardService', () => ({
  dashboardService: { getOverview },
  browserTimeZone: () => 'America/Sao_Paulo',
}));

vi.mock('../hooks/useAuth', () => {
  const auth = { user: { userId: 1, name: 'Ana Souza', email: 'ana@x.com', emailConfirmed: true } };
  return { useAuth: () => auth, default: () => auth };
});

const free: SubscriptionInfo = {
  planKey: 'free', planRenewsAt: null, status: 'none', billingCycle: null, nextDueDate: null, nextChargeAmount: null,
  paymentMethod: null, card: null, scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null,
  nextChargeOrderId: null,
  usage: { campaigns: 1, brands: 0, members: 0 },
  limits: { campaigns: 1, brands: 1, team: false, allSocialActions: false, mcp: false, viraltBadge: true },
};

const enterprise: SubscriptionInfo = {
  ...free, planKey: 'enterprise', planRenewsAt: '2027-01-08T12:00:00', status: 'active',
  usage: { campaigns: 14, brands: 4, members: 2 },
  limits: { campaigns: null, brands: null, team: true, allSocialActions: true, mcp: true, viraltBadge: false },
};

const billing = {
  subscription: free as SubscriptionInfo | null,
  subscriptionState: 'ready' as 'idle' | 'loading' | 'ready' | 'failed',
  plans: [...FALLBACK_PLANS],
  loadPlans: vi.fn(async () => undefined),
  loadSubscription: vi.fn(async () => undefined),
};
vi.mock('../hooks/useBilling', () => ({
  useBilling: () => billing, useOptionalBilling: () => billing, default: () => billing,
}));

const daysOf = (count: number, value = 0) => Array.from({ length: count }, (_, index) => ({
  date: `2026-11-${String(index + 1).padStart(2, '0')}`, registrations: value,
}));

const overview = (overrides: Partial<DashboardOverview> = {}): DashboardOverview => ({
  sucesso: true, mensagem: null, erros: null,
  days: 30, timezone: 'America/Sao_Paulo', from: '2026-11-01', to: '2026-11-30',
  totals: { campaigns: 3, activeCampaigns: 2, participants: 250, points: 1200, referrals: 12, views: 124500 },
  periodParticipants: 40,
  daily: daysOf(30, 1),
  entryTypes: [{ entryType: 1, completions: 30, points: 300, participants: 25, campaigns: 2 }],
  topCampaigns: [{ campaignId: 7, title: 'Verão', slug: 'verao', status: 2, periodParticipants: 30, totalParticipants: 120 }],
  ...overrides,
});

const renderPage = (path = '/admin') => render(
  <MemoryRouter initialEntries={[path]}>
    <DashboardPage />
  </MemoryRouter>,
);

beforeEach(() => {
  getOverview.mockReset();
  billing.subscription = free;
  billing.subscriptionState = 'ready';
  billing.loadSubscription.mockClear();
});

describe('DashboardPage — welcome, plan and limits (US3)', () => {
  it('greets by first name and summarizes active campaigns and new participants', async () => {
    getOverview.mockResolvedValue(overview());
    renderPage();
    expect(screen.getByRole('heading', { level: 1, name: 'Bem-vindo(a), Ana' })).toBeInTheDocument();
    expect(await screen.findByText(
      'Você tem 2 campanhas ativas e 40 novos participantes nos últimos 30 dias.',
    )).toBeInTheDocument();
  });

  it('order: statistics first, then "Seu plano" and the limits; no campaign shortcut links', async () => {
    getOverview.mockResolvedValue(overview());
    renderPage();
    const stats = await screen.findByTestId('dashboard-stats');
    const plan = screen.getByTestId('dashboard-plan');
    const limits = screen.getByTestId('dashboard-limits');
    expect(stats.compareDocumentPosition(plan) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(plan.compareDocumentPosition(limits) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(screen.queryByRole('navigation', { name: 'Atalhos do painel' })).not.toBeInTheDocument();
    // Only the welcome header keeps its "Nova campanha" button.
    expect(screen.getAllByRole('link', { name: 'Nova campanha' })).toHaveLength(1);
  });

  it('Free at the limit: campaigns "1 de 1" reached with upgrade CTA; team/MCP/Instagram unavailable from the first plan', async () => {
    getOverview.mockResolvedValue(overview());
    renderPage();
    const campaigns = screen.getByTestId('limit-campaigns');
    expect(campaigns).toHaveAttribute('data-level', 'reached');
    expect(within(campaigns).getByText('1 de 1')).toBeInTheDocument();
    expect(within(campaigns).getByText('Limite atingido')).toBeInTheDocument();
    expect(within(campaigns).getByRole('progressbar', { name: 'Campanhas: 1 de 1' })).toBeInTheDocument();
    expect(within(campaigns).getByRole('link', { name: 'Fazer upgrade' })).toHaveAttribute('href', '/account/plan/change');

    const team = screen.getByTestId('feature-team');
    expect(within(team).getByText('Indisponível')).toBeInTheDocument();
    expect(within(team).getByText(/Disponível a partir do Basic/)).toBeInTheDocument();
    expect(within(screen.getByTestId('feature-mcp')).getByText(/Disponível a partir do Business/)).toBeInTheDocument();
    expect(within(screen.getByTestId('feature-instagram')).getByText(/Disponível a partir do Basic/)).toBeInTheDocument();

    // Free: "Ver planos" instead of upgrade in the plan card.
    const plan = screen.getByTestId('dashboard-plan');
    expect(within(plan).getByRole('link', { name: 'Ver planos' })).toHaveAttribute('href', '/#planos');
    await screen.findByTestId('dashboard-tiles');
  });

  it('Enterprise: "Ilimitado", everything included and no upgrade button', async () => {
    billing.subscription = enterprise;
    getOverview.mockResolvedValue(overview());
    renderPage();
    expect(within(screen.getByTestId('limit-campaigns')).getByText('14 · Ilimitado')).toBeInTheDocument();
    expect(within(screen.getByTestId('limit-brands')).queryByRole('progressbar')).not.toBeInTheDocument();
    for (const id of ['team', 'mcp', 'instagram']) {
      expect(within(screen.getByTestId(`feature-${id}`)).getByText('Incluído')).toBeInTheDocument();
    }
    expect(screen.queryByRole('link', { name: 'Fazer upgrade' })).not.toBeInTheDocument();
    expect(within(screen.getByTestId('dashboard-plan')).getByText('Renova em 08/01/2027')).toBeInTheDocument();
    await screen.findByTestId('dashboard-tiles');
  });

  it('overdue subscription: alert links to the checkout wizard of the pending order', async () => {
    billing.subscription = { ...enterprise, planKey: 'business', overdue: true, status: 'overdue', pendingOrderId: 42 };
    getOverview.mockResolvedValue(overview());
    renderPage();
    expect(screen.getByText('Pagamento em atraso.')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Pagar agora' })).toHaveAttribute('href', '/account/plan/checkout?order=42');
    await screen.findByTestId('dashboard-tiles');
  });

  // Feature 019: the renewal generated right after a PIX subscription is the next charge, not a pending payment.
  it('only an upcoming renewal (nextChargeOrderId, no pendingOrderId): no billing alert', async () => {
    billing.subscription = {
      ...enterprise, planKey: 'basic', paymentMethod: 'pix', pendingOrderId: null, nextChargeOrderId: 31, nextDueDate: '2027-01-08',
    };
    getOverview.mockResolvedValue(overview());
    renderPage();
    await screen.findByTestId('dashboard-tiles');
    expect(screen.queryByText('Pagamento pendente.')).not.toBeInTheDocument();
    expect(screen.queryByText('Pagamento em atraso.')).not.toBeInTheDocument();
    expect(screen.queryByText(/Sua mensalidade vence em/)).not.toBeInTheDocument();
  });

  it('renewal inside the notice window: info "Sua mensalidade vence em {data}" with the payment link', async () => {
    billing.subscription = {
      ...enterprise, planKey: 'basic', paymentMethod: 'pix', pendingOrderId: 31, nextChargeOrderId: 31, nextDueDate: '2027-01-08',
    };
    getOverview.mockResolvedValue(overview());
    renderPage();
    expect(screen.getByText('Sua mensalidade vence em 08/01/2027.')).toBeInTheDocument();
    expect(screen.queryByText('Pagamento pendente.')).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Pagar mensalidade' })).toHaveAttribute('href', '/account/plan/checkout?order=31');
    await screen.findByTestId('dashboard-tiles');
  });

  it('pending first payment or upgrade keeps "Pagamento pendente."', async () => {
    billing.subscription = { ...enterprise, planKey: 'basic', status: 'pending', pendingOrderId: 30, nextChargeOrderId: null };
    getOverview.mockResolvedValue(overview());
    renderPage();
    expect(screen.getByText('Pagamento pendente.')).toBeInTheDocument();
    await screen.findByTestId('dashboard-tiles');
  });

  it('plan failure shows "Tentar novamente" without hiding the statistics', async () => {
    billing.subscription = null;
    billing.subscriptionState = 'failed';
    getOverview.mockResolvedValue(overview());
    renderPage();
    expect(screen.getByText('Não foi possível carregar seu plano.')).toBeInTheDocument();
    expect(await screen.findByTestId('dashboard-tiles')).toBeInTheDocument();
    fireEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));
    expect(billing.loadSubscription).toHaveBeenCalled();
  });
});

describe('DashboardPage — overview statistics (US4)', () => {
  it('shows the six tiles (compact above 99 999), the top campaigns and the entry types', async () => {
    getOverview.mockResolvedValue(overview());
    renderPage();
    const tiles = await screen.findByTestId('dashboard-tiles');
    expect(within(tiles).getByText('Visualizações').closest('div')).toBeInTheDocument();
    expect(within(screen.getByTestId('stat-participants')).getByText('250')).toBeInTheDocument();
    expect(within(screen.getByTestId('stat-views')).getByLabelText('124.500')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: /Verão/ })).toHaveAttribute('href', '/campaigns/7');
    expect(within(screen.getByTestId('dashboard-types')).getAllByText('Visitar página').length).toBeGreaterThan(0);
  });

  it('sends the browser time zone and refetches when the period changes', async () => {
    getOverview.mockResolvedValue(overview());
    renderPage();
    await screen.findByTestId('dashboard-tiles');
    expect(getOverview).toHaveBeenLastCalledWith(30);

    getOverview.mockResolvedValue(overview({ days: 7, daily: daysOf(7, 2) }));
    const group = screen.getByRole('group', { name: 'Período' });
    fireEvent.click(within(group).getByRole('button', { name: '7 dias' }));
    await waitFor(() => expect(getOverview).toHaveBeenLastCalledWith(7));
    expect(within(group).getByRole('button', { name: '7 dias' })).toHaveAttribute('aria-pressed', 'true');
    expect(await screen.findByText('últimos 7 dias')).toBeInTheDocument();
  });

  it('reads the period from the URL (?days=90)', async () => {
    getOverview.mockResolvedValue(overview({ days: 90 }));
    renderPage('/admin?days=90');
    await screen.findByTestId('dashboard-tiles');
    expect(getOverview).toHaveBeenCalledWith(90);
  });

  it('empty account: welcome CTA, zero tiles and empty chart / tables', async () => {
    getOverview.mockResolvedValue(overview({
      totals: { campaigns: 0, activeCampaigns: 0, participants: 0, points: 0, referrals: 0, views: 0 },
      periodParticipants: 0, daily: daysOf(30), entryTypes: [], topCampaigns: [],
    }));
    renderPage();
    expect(await screen.findByText(
      'Sua conta está pronta. Crie a primeira campanha e comece a juntar participantes.',
    )).toBeInTheDocument();
    expect(screen.getAllByRole('link', { name: 'Crie sua primeira campanha' })[0]).toHaveAttribute('href', '/campaigns/new');
    expect(screen.getByTestId('dashboard-daily-empty')).toHaveTextContent('Nenhum cadastro nos últimos 30 dias.');
    expect(screen.getByTestId('dashboard-top-empty')).toBeInTheDocument();
    expect(screen.getByTestId('dashboard-types-empty')).toHaveTextContent('Crie uma campanha e adicione tarefas para ver o desempenho.');
  });

  it('partial error: statistics show "Tentar novamente", plan blocks stay, retry calls the service again', async () => {
    getOverview.mockRejectedValueOnce(new Error('boom'));
    renderPage();
    expect(await screen.findByText('Não foi possível carregar as estatísticas.')).toBeInTheDocument();
    expect(screen.getByText('Veja abaixo o plano e os limites da sua conta.')).toBeInTheDocument();
    expect(screen.getByTestId('dashboard-plan')).toBeInTheDocument();
    expect(screen.getByTestId('dashboard-limits')).toBeInTheDocument();

    getOverview.mockResolvedValue(overview());
    fireEvent.click(screen.getByRole('button', { name: 'Tentar novamente' }));
    expect(await screen.findByTestId('dashboard-tiles')).toBeInTheDocument();
    expect(getOverview).toHaveBeenCalledTimes(2);
  });
});
