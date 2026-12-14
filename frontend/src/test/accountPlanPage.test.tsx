// T027 (feature 017) + docs/design/account-plan.md ("Extrato de assinatura"): `/account/plan` —
// plan with timeline, next charge (or upgrade on Free), usage tiles (≥ 80 % and at the limit),
// saved card (remove with an inline confirmation; change only for card subscriptions),
// "Manter assinatura"/"Desfazer troca", loading skeleton and the paged payment history (table +
// phone list, empty state). Feature 018: plan change, card change, payer, cancel and "Ver
// pagamento" are links to their own pages (no dialog) — see also billingNoModals.test.tsx.
import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react';
import { MemoryRouter, Route, Routes, useLocation } from 'react-router-dom';
import AccountPlanPage from '../Pages/AccountPlanPage';
import { toast } from 'sonner';
import { ApiError } from '../Services/apiHelpers';
import {
  FALLBACK_PAYMENTS,
  FALLBACK_PLANS,
  type BillingOrder,
  type PaymentCheckout,
  type PlanPreviewInfo,
  type SubscriptionInfo,
} from '../types/billing';

vi.mock('react-i18next', () => import('./ptI18nMock'));
vi.mock('sonner', () => ({
  toast: Object.assign(vi.fn(), { success: vi.fn(), error: vi.fn(), warning: vi.fn(), info: vi.fn() }),
}));

const authMock = vi.hoisted(() => ({
  isAuthenticated: true,
  emailConfirmed: true,
  user: { userId: 7, name: 'Ana Souza', email: 'ana@example.com' },
}));
vi.mock('../hooks/useAuth', () => ({ useAuth: () => authMock, default: () => authMock }));

const billing = vi.hoisted(() => ({}) as Record<string, unknown>);
vi.mock('../hooks/useBilling', () => ({
  useBilling: () => billing,
  useOptionalBilling: () => billing,
  default: () => billing,
}));

const ok = <T extends object>(data: T): T & { sucesso: boolean; mensagem: null; erros: null } =>
  ({ sucesso: true, mensagem: null, erros: null, ...data });

const business: SubscriptionInfo = {
  planKey: 'business', planRenewsAt: '2027-01-08T12:00:00', status: 'active', billingCycle: 'monthly',
  nextDueDate: '2027-01-08', nextChargeAmount: 99.9, paymentMethod: 'credit_card',
  card: { brand: 'VISA', last4: '4242', createdAt: '2026-11-01T10:00:00' },
  scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null, nextChargeOrderId: null,
  usage: { campaigns: 12, brands: 10, members: 4 },
  limits: FALLBACK_PLANS[2].limits,
};

const order = (orderId: number, overrides: Partial<BillingOrder> = {}): BillingOrder => ({
  orderId, kind: 'renewal', planKey: 'business', amount: 99.9, paymentMethod: 'credit_card', status: 'paid',
  dueDate: '2026-11-08', paidAt: '2026-11-08T12:00:00', createdAt: '2026-11-08T12:00:00',
  upcoming: false, canCancel: false, ...overrides,
});

const downgradePreview: PlanPreviewInfo = {
  changeKind: 'downgrade', listAmount: 49.9, prorationCredit: 0, prorationDays: 0, totalAmount: 0,
  minimumApplied: false, effectiveAt: '2027-01-08T12:00:00', nextChargeAmount: 49.9, nextChargeDate: '2027-01-08',
};
const upgradePreview: PlanPreviewInfo = {
  changeKind: 'upgrade', listAmount: 199.9, prorationCredit: 59.94, prorationDays: 18, totalAmount: 139.96,
  minimumApplied: false, effectiveAt: null, nextChargeAmount: 199.9, nextChargeDate: '2027-01-08',
};

const firstPage = [
  order(30, { kind: 'subscription', status: 'pending', paymentMethod: 'pix', paidAt: null, createdAt: '2026-12-10T09:00:00' }),
  ...Array.from({ length: 9 }, (_, i) => order(29 - i)),
];

const pendingPix: PaymentCheckout = {
  orderId: 30, kind: 'subscription', upcoming: false, canCancel: true, status: 'pending', method: 'pix', amount: 99.9, listAmount: 99.9, prorationCredit: 0, dueDate: null,
  pix: { qrCodeImage: 'data:image/png;base64,iVBORw0KGgo=', copyPaste: '000201pix', expiresAt: '2026-12-14T02:59:00' },
  boleto: null, card: null, message: null, cardSaved: null, cardSavedMessage: null,
};

beforeEach(() => {
  Object.assign(billing, {
    plans: [...FALLBACK_PLANS],
    payments: { ...FALLBACK_PAYMENTS },
    subscription: { ...business },
    subscriptionState: 'ready',
    currentPlanKey: 'business',
    loadPlans: vi.fn(async () => undefined),
    loadSubscription: vi.fn(async () => undefined),
    getSavedCard: vi.fn(async () => ok({ card: { brand: 'VISA', last4: '4242', createdAt: '2026-11-01T10:00:00' } })),
    getProfile: vi.fn(async () => ok({ profile: { name: 'Ana Souza', cpfCnpj: '***.982.247-**' } })),
    cancelSubscription: vi.fn(async () => ok({})),
    changePlan: vi.fn(async () => ok({})),
    previewPlan: vi.fn(async (key: string) => ok({ preview: key === 'enterprise' ? upgradePreview : downgradePreview })),
    removeSavedCard: vi.fn(async () => ok({})),
    updateSubscriptionCard: vi.fn(async () => ok({ card: null })),
    updateProfile: vi.fn(async () => ok({ profile: null })),
    listOrders: vi.fn(async (skip: number) => (skip === 0
      ? ok({ items: firstPage, hasMore: true })
      : ok({ items: [order(5), order(4)], hasMore: false }))),
    getOrderPayment: vi.fn(async () => ok({ payment: pendingPix })),
    downloadBoleto: vi.fn(async () => new Blob()),
    cancelOrder: vi.fn(async () => ok({})),
  });
});

/** Stands in for every action page of `/account/plan/*` and shows where the user went. */
const RouteProbe = () => {
  const location = useLocation();
  return <p data-testid="route-probe">{`${location.pathname}${location.search}`}</p>;
};

const renderPage = (url: string = '/account/plan') =>
  render(
    <MemoryRouter initialEntries={[url]}>
      <Routes>
        <Route path="/account/plan" element={<AccountPlanPage />} />
        <Route path="/account/plan/:action" element={<RouteProbe />} />
      </Routes>
    </MemoryRouter>,
  );

const expectRoute = async (path: string) =>
  expect(await screen.findByTestId('route-probe')).toHaveTextContent(path);

const settle = async () => {
  await screen.findByRole('heading', { name: 'Seu plano: Business' });
  await waitFor(() => expect(billing.listOrders).toHaveBeenCalled());
  await screen.findAllByText('Contratação do Business');
};

describe('AccountPlanPage — plan, usage and billing', () => {
  it('shows the plan, the badge, the renewal timeline and the usage tiles (unlimited, at the limit)', async () => {
    renderPage();
    await settle();

    expect(screen.getByText('Ativo')).toBeInTheDocument();
    const timeline = screen.getByTestId('plan-timeline');
    expect(within(timeline).getByText('Renova em 08/01/2027')).toBeInTheDocument();
    expect(within(timeline).getByText(/R\$ 99,90 no cartão Visa •••• 4242\./)).toBeInTheDocument();

    const campaigns = screen.getByTestId('usage-campaigns');
    expect(campaigns).toHaveAttribute('data-state', 'unlimited');
    expect(within(campaigns).getByText('12')).toBeInTheDocument();
    expect(within(campaigns).getByText('ilimitado')).toBeInTheDocument();
    expect(within(campaigns).getByText('Sem limite no seu plano')).toBeInTheDocument();

    const brands = screen.getByTestId('usage-brands');
    expect(brands).toHaveAttribute('data-state', 'at-limit');
    expect(within(brands).getByText('de 10')).toBeInTheDocument();
    expect(within(brands).getByText('No limite')).toBeInTheDocument();
    expect(within(brands).getByRole('progressbar')).toHaveAttribute('aria-valuetext', '10 de 10, no limite');
    // Some item at the limit: "Aumentar limites" opens the plan change page.
    fireEvent.click(screen.getByRole('button', { name: 'Aumentar limites' }));
    await expectRoute('/account/plan/change');
  });

  it('below 80 %: "Restam N" in muted text, primary bar with the current value, no "Aumentar limites"', async () => {
    billing.subscription = {
      ...business, planKey: 'basic', limits: FALLBACK_PLANS[1].limits, usage: { campaigns: 4, brands: 1, members: 0 },
    };
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Basic' });
    const campaigns = screen.getByTestId('usage-campaigns');
    expect(campaigns).toHaveAttribute('data-state', 'ok');
    expect(within(campaigns).getByText('Restam 6')).toBeInTheDocument();
    expect(within(campaigns).queryByText('No limite')).not.toBeInTheDocument();
    const bar = within(campaigns).getByRole('progressbar');
    expect(bar).toHaveAttribute('aria-valuenow', '4');
    expect(bar).toHaveAttribute('aria-valuetext', '4 de 10');
    expect(bar.firstElementChild).toHaveClass('bg-primary');
    expect(screen.queryByRole('button', { name: 'Aumentar limites' })).not.toBeInTheDocument();
  });

  it('from 80 % to the limit: warning bar and "Resta/Restam N" (text, not only color)', async () => {
    billing.subscription = {
      ...business, planKey: 'basic', limits: FALLBACK_PLANS[1].limits, usage: { campaigns: 8, brands: 2, members: 0 },
    };
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Basic' });

    const campaigns = screen.getByTestId('usage-campaigns');
    expect(campaigns).toHaveAttribute('data-state', 'near-limit');
    expect(within(campaigns).getByText('Restam 2')).toHaveClass('text-warning');
    expect(within(campaigns).getByRole('progressbar').firstElementChild).toHaveClass('bg-warning');

    // 2 of 3 brands = 67 %: still below the warning band, muted "Resta 1".
    const brands = screen.getByTestId('usage-brands');
    expect(brands).toHaveAttribute('data-state', 'ok');
    expect(within(brands).getByText('Resta 1')).not.toHaveClass('text-warning');
    expect(screen.queryByRole('button', { name: 'Aumentar limites' })).not.toBeInTheDocument();
  });

  it('shows the next charge (card) and the saved card with change/remove', async () => {
    renderPage();
    await settle();

    const next = screen.getByTestId('next-charge');
    expect(within(next).getByRole('heading', { name: 'Próxima cobrança' })).toBeInTheDocument();
    expect(within(next).getByText('R$ 99,90')).toBeInTheDocument();
    expect(next).toHaveTextContent('em 08/01/2027');
    expect(within(next).getByText('Visa terminado em 4242')).toBeInTheDocument();
    expect(within(next).getByRole('link', { name: 'Trocar cartão' })).toHaveAttribute('href', '/account/plan/card');

    const card = screen.getByTestId('saved-card');
    expect(within(card).getByText('Visa •••• 4242')).toBeInTheDocument();
    expect(within(card).getAllByText('Visa terminado em 4242').length).toBeGreaterThan(0);
    expect(within(card).getByRole('link', { name: 'Trocar Visa terminado em 4242' })).toHaveAttribute('href', '/account/plan/card');
    expect(within(card).getByRole('button', { name: 'Remover' })).toBeInTheDocument();
    expect(screen.getByTestId('payer-profile')).toHaveTextContent('Ana Souza · ***.982.247-**');
    expect(within(screen.getByTestId('payer-profile')).getByRole('link', { name: 'Editar' }))
      .toHaveAttribute('href', '/account/plan/payer');
  });

  it('PIX/boleto subscription: no "Trocar cartão" anywhere, e-mail hint, the saved card can still be removed', async () => {
    billing.subscription = { ...business, paymentMethod: 'pix', card: null };
    renderPage();
    await settle();

    const next = screen.getByTestId('next-charge');
    expect(within(next).getByText('PIX')).toBeInTheDocument();
    expect(within(next).getByText('O PIX também chega por e-mail.')).toBeInTheDocument();
    expect(within(next).queryByRole('link', { name: 'Trocar cartão' })).not.toBeInTheDocument();
    expect(within(next).queryByRole('button', { name: 'Trocar cartão' })).not.toBeInTheDocument();
    const card = screen.getByTestId('saved-card');
    expect(within(card).queryByRole('link', { name: /^Trocar/ })).not.toBeInTheDocument();
    expect(within(card).getByRole('button', { name: 'Remover' })).toBeInTheDocument();
    expect(within(screen.getByTestId('plan-timeline')).getByText('A cobrança chega por e-mail antes do vencimento.')).toBeInTheDocument();
  });

  it('overdue: danger alert with "Pagar agora", open charge in the card and the timeline deadline', async () => {
    billing.subscription = { ...business, status: 'overdue', overdue: true, pendingOrderId: 30, nextDueDate: '2027-01-08' };
    renderPage();
    await settle();

    const alert = screen.getByRole('alert');
    expect(within(alert).getByText('Pagamento em atraso.')).toBeInTheDocument();
    expect(within(alert).getByRole('link', { name: 'Pagar agora' })).toHaveAttribute('href', '/account/plan/checkout?order=30');
    const next = screen.getByTestId('next-charge');
    expect(within(next).getByRole('heading', { name: 'Cobrança em aberto' })).toBeInTheDocument();
    expect(within(next).getByText('Venceu em 08/01/2027')).toBeInTheDocument();
    expect(next).toHaveTextContent('Pague até 08/01/2027');
    expect(within(screen.getByTestId('plan-timeline')).getByText('Pague até 08/01/2027')).toBeInTheDocument();
  });

  // Feature 019: the renewal the provider generates right after a PIX subscription is the next charge.
  it('only an upcoming renewal: no pending alert, next charge with "Pagar adiantado", history "Vence em {data}"', async () => {
    billing.subscription = {
      ...business, paymentMethod: 'pix', card: null, pendingOrderId: null, nextChargeOrderId: 31, nextDueDate: '2027-01-08',
    };
    billing.listOrders = vi.fn(async () => ok({
      items: [
        order(31, {
          kind: 'renewal', status: 'pending', paymentMethod: 'pix', paidAt: null, dueDate: '2099-01-08',
          createdAt: '2026-12-10T09:05:00', upcoming: true, canCancel: false,
        }),
        order(30, { kind: 'subscription', paymentMethod: 'pix', paidAt: '2026-12-10T09:00:00', createdAt: '2026-12-10T09:00:00' }),
      ],
      hasMore: false,
    }));
    renderPage();
    await settle();

    expect(screen.queryByText('Aguardando o pagamento.')).not.toBeInTheDocument();
    expect(screen.queryByText(/Sua mensalidade vence em/)).not.toBeInTheDocument();

    const next = screen.getByTestId('next-charge');
    expect(next).toHaveTextContent('08/01/2027');
    expect(within(next).getByRole('link', { name: 'Pagar adiantado' })).toHaveAttribute('href', '/account/plan/checkout?order=31');

    const history = await screen.findByTestId('order-list');
    expect(within(history).getByText('Vence em 08/01/2099')).toBeInTheDocument();
    expect(within(history).queryByText('Aguardando pagamento')).not.toBeInTheDocument();
    expect(within(history).getByRole('link', { name: 'Pagar adiantado' })).toHaveAttribute('href', '/account/plan/checkout?order=31');
    expect(within(history).getByText(/^08\/01\/2099/)).toBeInTheDocument();
  });

  it('renewal inside the notice window: info alert "Sua mensalidade vence em {data}" with the payment link', async () => {
    billing.subscription = {
      ...business, paymentMethod: 'pix', card: null, pendingOrderId: 31, nextChargeOrderId: 31, nextDueDate: '2027-01-08',
    };
    renderPage();
    await settle();

    expect(screen.getByText('Sua mensalidade vence em 08/01/2027.')).toBeInTheDocument();
    expect(screen.queryByText('Aguardando o pagamento.')).not.toBeInTheDocument();
    expect(screen.queryByText('Pagamento em atraso.')).not.toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Pagar agora' })).toHaveAttribute('href', '/account/plan/checkout?order=31');
  });

  it('pending first payment keeps the "Aguardando o pagamento." alert', async () => {
    billing.subscription = { ...business, status: 'pending', paymentMethod: 'pix', card: null, pendingOrderId: 30 };
    renderPage();
    await settle();
    expect(screen.getByText('Aguardando o pagamento.')).toBeInTheDocument();
    expect(screen.queryByText(/Sua mensalidade vence em/)).not.toBeInTheDocument();
  });

  it('while loading: a skeleton with the same grid of the final layout', () => {
    billing.subscription = null;
    billing.subscriptionState = 'loading';
    const { container } = renderPage();
    const group = container.querySelector('[aria-busy="true"]');
    expect(group).not.toBeNull();
    expect(group).toHaveClass('lg:grid-cols-12');
    expect(group?.querySelectorAll('.lg\\:col-span-7')).toHaveLength(2);
    expect(group?.querySelectorAll('.lg\\:col-span-5')).toHaveLength(2);
    expect(group?.querySelectorAll('.lg\\:col-span-12')).toHaveLength(1);
  });

  it('removing the card asks for confirmation and calls removeSavedCard only after confirming', async () => {
    renderPage();
    await settle();
    const card = screen.getByTestId('saved-card');

    // Inline confirmation in the card itself (feature 018: no confirm dialog).
    fireEvent.click(within(card).getByRole('button', { name: 'Remover' }));
    expect(within(card).getByText('Remover o cartão salvo?')).toBeInTheDocument();
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    fireEvent.click(within(card).getByRole('button', { name: 'Manter cartão' }));
    expect(within(card).queryByText('Remover o cartão salvo?')).not.toBeInTheDocument();
    expect(billing.removeSavedCard).not.toHaveBeenCalled();

    fireEvent.click(within(card).getByRole('button', { name: 'Remover' }));
    await act(async () => {
      fireEvent.click(within(card).getByRole('button', { name: 'Remover cartão' }));
    });
    await waitFor(() => expect(billing.removeSavedCard).toHaveBeenCalledTimes(1));
  });
});

describe('AccountPlanPage — change plan', () => {
  it('"Trocar de plano" goes to the plan change page', async () => {
    renderPage();
    await settle();
    fireEvent.click(screen.getByRole('link', { name: 'Trocar de plano' }));
    await expectRoute('/account/plan/change');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('legacy ?change=basic and ?plan=basic redirect to /account/plan/change?plan=basic', async () => {
    renderPage('/account/plan?change=basic');
    await expectRoute('/account/plan/change?plan=basic');
  });

  it('legacy ?plan=enterprise redirects too', async () => {
    renderPage('/account/plan?plan=enterprise');
    await expectRoute('/account/plan/change?plan=enterprise');
  });
});

describe('AccountPlanPage — Free plan', () => {
  const free: SubscriptionInfo = {
    planKey: 'free', planRenewsAt: null, status: 'none', billingCycle: null, nextDueDate: null, nextChargeAmount: null,
    paymentMethod: null, card: null, scheduledPlanKey: null, cancelAtPeriodEnd: false, overdue: false, pendingOrderId: null,
    nextChargeOrderId: null,
    usage: { campaigns: 1, brands: 1, members: 0 },
    limits: FALLBACK_PLANS[0].limits,
  };

  beforeEach(() => {
    billing.subscription = { ...free };
    billing.getSavedCard = vi.fn(async () => ok({ card: null }));
    billing.getProfile = vi.fn(async () => ok({ profile: null }));
    billing.listOrders = vi.fn(async () => ok({ items: [], hasMore: false }));
  });

  it('shows the plan features instead of a timeline, the upgrade card and no cancel section', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });

    expect(screen.queryByTestId('plan-timeline')).not.toBeInTheDocument();
    expect(screen.getByRole('list', { name: 'Incluído no Gratuito' })).toBeInTheDocument();
    expect(screen.queryByTestId('next-charge')).not.toBeInTheDocument();
    const upgrade = screen.getByTestId('upgrade-card');
    expect(within(upgrade).getByRole('heading', { name: 'Precisa de mais espaço?' })).toBeInTheDocument();
    expect(within(upgrade).getByText(/No Basic, por R\$ 49,90\/mês:/)).toBeInTheDocument();
    expect(within(upgrade).getByText('Time ilimitado')).toBeInTheDocument();
    expect(within(upgrade).getByRole('link', { name: 'Assinar o Basic' })).toHaveAttribute('href', '/account/plan/checkout?plan=basic');
    expect(screen.queryByRole('button', { name: 'Cancelar assinatura' })).not.toBeInTheDocument();
    expect(within(screen.getByTestId('saved-card')).getByText('Nenhum cartão. Você pode salvar um ao assinar.')).toBeInTheDocument();
  });

  it('"Fazer upgrade" links to the plan change page', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });
    expect(screen.getByRole('link', { name: 'Fazer upgrade' })).toHaveAttribute('href', '/account/plan/change');
  });

  it('a "not included" tile goes to the plan change page with the plan that includes it', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });

    const members = screen.getByTestId('usage-members');
    expect(members).toHaveAttribute('data-state', 'not-included');
    expect(within(members).getByText('—')).toBeInTheDocument();
    fireEvent.click(within(members).getByRole('button', { name: 'Disponível a partir do Basic' }));
    await expectRoute('/account/plan/change?plan=basic');
  });

  it('empty history: title and explanation in the table and in the phone list', async () => {
    renderPage();
    await screen.findByRole('heading', { name: 'Seu plano: Gratuito' });
    await waitFor(() => expect(billing.listOrders).toHaveBeenCalled());

    expect((await screen.findAllByText('Nenhum pagamento ainda')).length).toBeGreaterThan(0);
    expect(screen.getAllByText(/cada cobrança aparece aqui/).length).toBeGreaterThan(0);
    expect(screen.queryByTestId('order-list')).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Carregar mais' })).not.toBeInTheDocument();
  });
});

describe('AccountPlanPage — cancel and status alerts', () => {
  it('"Cancelar assinatura" goes to the cancel page without canceling anything', async () => {
    renderPage();
    await settle();

    fireEvent.click(screen.getByRole('link', { name: 'Cancelar assinatura' }));
    await expectRoute('/account/plan/cancel');
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    expect(billing.cancelSubscription).not.toHaveBeenCalled();
  });

  it('cancelAtPeriodEnd: the timeline says it, no next charge, "Manter assinatura" sends the current plan', async () => {
    billing.subscription = { ...business, cancelAtPeriodEnd: true };
    renderPage();
    await settle();

    const timeline = screen.getByTestId('plan-timeline');
    expect(within(timeline).getByText('Volta ao Gratuito em 08/01/2027')).toBeInTheDocument();
    expect(within(timeline).getByText(/Nada é apagado/)).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
    const next = screen.getByTestId('next-charge');
    expect(within(next).getByText('Nenhuma')).toBeInTheDocument();
    expect(within(next).getByText('O Business vale até 08/01/2027. Não há mais cobranças.')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Cancelar assinatura' })).not.toBeInTheDocument();
    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Manter assinatura' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('business');
  });

  it('scheduledPlanKey: the timeline says it, "Desfazer troca" sends the current plan', async () => {
    billing.subscription = { ...business, scheduledPlanKey: 'basic', nextChargeAmount: 49.9 };
    renderPage();
    await settle();

    const timeline = screen.getByTestId('plan-timeline');
    expect(within(timeline).getByText('Muda para o Basic em 08/01/2027.')).toBeInTheDocument();
    expect(within(timeline).getByText('Até lá você continua no Business, com tudo liberado.')).toBeInTheDocument();
    expect(within(screen.getByTestId('next-charge')).getByText('Primeira cobrança do Basic.')).toBeInTheDocument();
    await act(async () => {
      fireEvent.click(within(timeline).getByRole('button', { name: 'Desfazer troca' }));
    });
    expect(billing.changePlan).toHaveBeenCalledWith('business');
  });
});

describe('AccountPlanPage — billing contract', () => {
  // Plan change (PUT plan / 402) and card change moved to their pages: billingNoModals.test.tsx.
  it('429 on "Manter assinatura" shows the friendly message', async () => {
    billing.subscription = { ...business, cancelAtPeriodEnd: true };
    billing.changePlan = vi.fn(async () => { throw new ApiError(429, ''); });
    renderPage();
    await settle();

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Manter assinatura' }));
    });
    expect(toast.error).toHaveBeenCalledWith('Aguarde um minuto e tente de novo.');
  });

});

describe('AccountPlanPage — payment history', () => {
  it('renders the rows, loads more with skip = loaded count and opens a pending PIX', async () => {
    renderPage();
    await settle();

    expect(billing.listOrders).toHaveBeenCalledWith(0, 10);
    expect(screen.getAllByText('Renovação do Business').length).toBeGreaterThanOrEqual(9);
    expect(screen.getAllByText('Aguardando pagamento').length).toBeGreaterThan(0);

    await act(async () => {
      fireEvent.click(screen.getByRole('button', { name: 'Carregar mais' }));
    });
    expect(billing.listOrders).toHaveBeenLastCalledWith(10, 10);
    await waitFor(() => expect(screen.getAllByText('Renovação do Business').length).toBeGreaterThanOrEqual(11));
    expect(screen.queryByRole('button', { name: 'Carregar mais' })).not.toBeInTheDocument();

    // Table (md+) and list (phone) are both in the DOM; CSS shows only one. One pending PIX each.
    const list = screen.getByTestId('order-list');
    expect(within(list).getAllByRole('listitem')).toHaveLength(12);
    const table = screen.getByRole('table');
    expect(within(table).getAllByRole('link', { name: 'Ver pagamento' })).toHaveLength(1);
    const viewLinks = within(list).getAllByRole('link', { name: 'Ver pagamento' });
    expect(viewLinks).toHaveLength(1);
    fireEvent.click(viewLinks[0]);
    // The pending PIX opens in the payment step of the wizard, never in a dialog.
    await expectRoute('/account/plan/checkout?order=30');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('phone list: description × amount, "{data} · {forma}" and the status badge per item', async () => {
    renderPage();
    await settle();

    const items = within(screen.getByTestId('order-list')).getAllByRole('listitem');
    const pending = items[0];
    expect(within(pending).getByText('Contratação do Business')).toBeInTheDocument();
    expect(within(pending).getByText('R$ 99,90')).toBeInTheDocument();
    expect(within(pending).getByText('10/12/2026 · PIX')).toBeInTheDocument();
    expect(within(pending).getByText('Aguardando pagamento')).toBeInTheDocument();
    expect(within(pending).getByRole('link', { name: 'Ver pagamento' })).toHaveClass('w-full');
    expect(within(items[1]).queryByRole('link', { name: 'Ver pagamento' })).not.toBeInTheDocument();
  });
});
